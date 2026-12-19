#!/usr/bin/env python3
"""Fail-closed, stdlib-only preflight for the private *derived* CC0 source and fresh artifact."""
import hashlib, json, pathlib, re, subprocess, sys, xml.etree.ElementTree as ET, zipfile

BASE = "a9a657c2d61abed13c8ff86a0e178b2c716f6f49"
TREE = "1733042d9c728120aa6b07817ebba888925a3fc7"
RECEIPT_SHA = "a3e114ace661c733ef3e24be934808ac1a16ea307b45a405c8c7cae664df0ab3"
UNITY = "6000.7.0f1"
NAME = "round3-cc0-offline-trial"
TEST0 = "AllEightActualMatchSlotsHaveVisibleSkinsAndCorrectImportedAssets"
TEST5 = "RealResourcesAreOnMatchSlots_AndTheirLegsAndHipsActuallyMove"
FILTER = TEST0 + ";" + TEST5
ROSTER = {"Volcano01","Volcano02","Volcano03","Falcon02","Falcon03"}
# Reserve a full MiB for GitHub's outer single-file artifact ZIP and metadata.
MAX_UPLOAD_BYTES = 99 * 1024 * 1024
MAX_GIT_BYTES_PER_FILE = 100 * 1024 * 1024
EXTRAS = {".gitignore", "ci/validate_cc0.py", "variant-source-receipt.json"}
WORKFLOW_NAME = ".github/workflows/ci.yml"

def need(ok, error):
    if not ok:
        raise ValueError(error)

def sha(p):
    with p.open("rb") as fh:
        return hashlib.file_digest(fh, "sha256").hexdigest()

def manifest(root):
    p = root / "variant-source-receipt.json"
    need(not p.is_symlink() and sha(p) == RECEIPT_SHA, "Variant receipt differs")
    r = json.loads(p.read_text())
    need(r["base_commit"] == BASE and r["base_tree"] == TREE and r["unity_required"] == UNITY, "Unexpected variant source")
    need(r["original_hero_present"] is False and r["editor_built"] is False, "Bundle should state source-only, not original")
    need(r["assets_checked_count"] == 12 and r["privacy_sanitized"] is True and r["changes"]["sanitized_fbx_count"]==5,"Wrong public-build input")
    for file, h in r["disk_sha256"].items():
        rel=pathlib.PurePosixPath(file)
        need(not rel.is_absolute() and ".." not in rel.parts and file in (rel.as_posix(),), "Invalid source path")
        f = root/file
        need(f.is_file() and not f.is_symlink() and f.resolve().is_relative_to(root.resolve()), "Missing regular input: "+file)
        need(0 < f.stat().st_size <= MAX_GIT_BYTES_PER_FILE and sha(f) == h, "Wrong source bytes: "+file)
        with f.open("rb") as fh:
            need(not fh.read(128).startswith(b"version https://git-lfs.github.com/spec/v1"), "Pointer instead of bytes: "+file)
    for file in r["changes"]["excluded_three_non_asset_lfs_pointers"]:
        need(not (root/file).exists() and not (root/file).is_symlink(), "Original source is not part of this labeled derivative")
    need((root/"unity/ProjectSettings/ProjectVersion.txt").read_text().strip() == "m_EditorVersion: "+UNITY, "Wrong Unity Editor version")
    return r

def git_at(root,*argv):
    return subprocess.check_output(["git","-C",str(root),*argv])


import os, tarfile, tempfile

BRANCH = "lab-public/cc0-offline-a9a657c2"
STUB = "fe8ea21922b3f517cd300807625ccdcb8008fd30"
WORKFLOW_NAME = ".github/workflows/cc0-offline-trial.yml"
CHUNK = 512 * 1024
ALLOW_REMOTE = {".gitignore", WORKFLOW_NAME, "ci/verify_build.py"}
DIRS = ("unity/", "tools/", "licenses/")
MAX_UNPACKED = 64 * 1024 * 1024

def unpack(root, dig, count, nbytes):
    need(re.fullmatch("[a-f0-9]{64}",dig) and 1<=count<=32 and CHUNK*(count-1)<nbytes<=count*CHUNK, "Invalid sealed archive pin")
    before=os.environ.get("EXPECTED_BEFORE", "")
    run_sha=os.environ.get("GITHUB_SHA", "")
    head=git_at(root,"rev-parse","HEAD").decode().strip()
    need(head==run_sha and before==STUB and git_at(root,"show","-s","--format=%P",head).decode().strip()==STUB,"Unexpected parent or first-push SHA")
    parts=[f"ci-source/part-{i:04d}" for i in range(count)]
    tracked=set(git_at(root,"ls-files","-z").decode().strip("\0").split("\0"))
    need(tracked==set(parts)|ALLOW_REMOTE and not git_at(root,"status","--porcelain","--untracked-files=all"),"Remote tree contains an unexpected file or old workflow")
    dest=root/"source-copy"
    need(not dest.exists() and not dest.is_symlink(),"Use fresh output")
    with tempfile.TemporaryFile() as src:
        h=hashlib.sha256()
        for i,p in enumerate(parts):
            f=root/p
            need(f.is_file() and not f.is_symlink(),"Missing regular archive part")
            raw=f.read_bytes()
            need(len(raw)==(CHUNK if i<count-1 else nbytes-CHUNK*(count-1)),"Unexpected part length")
            src.write(raw);h.update(raw)
        need(h.hexdigest()==dig and src.tell()==nbytes,"Sanitized compressed payload digest mismatch")
        src.seek(0)
        with tarfile.open(fileobj=src, mode="r:gz") as z:
            entries={}
            total=0
            for m in z:
                need(m.isreg() and not m.issparse() and not m.pax_headers and m.linkname=="" and
                     0<m.size<=16*1024*1024 and len(entries)<250,"Unsafe archive member")
                p=m.name
                t=pathlib.PurePosixPath(p)
                need(not t.is_absolute() and ".." not in t.parts and t.as_posix()==p and
                     len(p)<=220 and re.fullmatch(r"[A-Za-z0-9_.\-/]+",p) and p not in entries,
                     "Unsafe or duplicate archive path")
                need(p in ("variant-source-receipt.json","ASSETS.md") or (p.startswith(DIRS) and t.name[0]!="."),"Unexpected build source")
                total+=m.size
                need(total<=MAX_UNPACKED,"Decompressed source exceeds bound")
                entries[p]=m
            rname="variant-source-receipt.json"
            need(rname in entries and entries[rname].size<64*1024,"No small pinned manifest")
            rb=z.extractfile(entries[rname]).read()
            need(hashlib.sha256(rb).hexdigest()==RECEIPT_SHA,"Sanitized source manifest digest mismatch")
            mr=json.loads(rb)
            need(mr["privacy_sanitized"] is True and mr["changes"]["sanitized_fbx_count"]==5 and
                 set(entries)==set(mr["disk_sha256"])|{rname},"Archive differs from manifest/asset scope")
            need(all(("unity/Assets/StreamingAssets/ThirdPartyNotices/"+f in entries and "licenses/"+f in entries)
                     for f in ("Quaternius-UltimateModularMen-CC0.txt","RussoOne-OFL.txt")),"Missing distribution notices")
            dest.mkdir(mode=0o700)
            for p,m in entries.items():
                raw=z.extractfile(m).read()
                if p!=rname: need(hashlib.sha256(raw).hexdigest()==mr["disk_sha256"][p],"Asset differs from sealed receipt: "+p)
                out=dest/p
                out.parent.mkdir(parents=True,exist_ok=True)
                with out.open("xb") as hfile:hfile.write(raw)
    manifest(dest)
    print(json.dumps({"variant":NAME,"sourceTarSha256":dig,"sourceReceiptSha256":RECEIPT_SHA,"driver":head,"inputs":len(entries),"filesLfs":0}))

def test_report(path):
    r = ET.parse(path).getroot()
    need(r.tag == "test-run" and r.get("result")=="Passed" and int(r.get("failed","-1"))==0, "Unity EditMode not passed")
    cases = list(r.iter("test-case"))
    need(len(cases)==6 and int(r.get("passed","-1"))==6, "Expected exactly six actual EditMode cases")
    full = [(c.get("fullname") or "",c.get("result")) for c in cases]
    need(all(res=="Passed" and fq.startswith("Game.Tests.Animation.") for fq,res in full), "Failed or skipped case")
    need(sum(x.startswith("Game.Tests.Animation.Cc0OfflineVariantTests."+TEST0) for x,_ in full)==1, "No eight-slot import verification")
    rest = [x for x,_ in full if x.startswith("Game.Tests.Animation.MatchRosterV2Tests."+TEST5)]
    need(len(rest)==5 and all(sum(k in x for x in rest)==1 for k in ROSTER), "No proof for each authored kit")
    return {"testCases":sorted(x for x,_ in full), "editModeReportSha256":sha(path)}

def package(root, out, xml, tar_sha, driver):
    need(not out.exists(), "Never overwrite an old packaged player")
    manifest(root/"source-copy")
    evidence = test_report(xml)
    need(re.fullmatch("[a-f0-9]{64}",tar_sha) and driver==git_at(root,"rev-parse","HEAD").decode().strip(),"Unsealed driver evidence")
    lock=root/"source-copy/unity/Packages/packages-lock.json"
    need(lock.is_file() and not lock.is_symlink() and json.loads(lock.read_text()).get("dependencies"), "No resolved Unity package lock")
    built=root/"build/WebGL"
    indexes=list(built.rglob("index.html"))
    need(len(indexes)==1, "Need exactly one freshly built WebGL root")
    stage=indexes[0].parent
    for notice in ("Quaternius-UltimateModularMen-CC0.txt","RussoOne-OFL.txt"):
        expected=root/"source-copy/licenses"/notice
        actual=stage/"StreamingAssets/ThirdPartyNotices"/notice
        need(actual.is_file() and not actual.is_symlink() and sha(actual)==sha(expected),"Runtime legal notice missing")
    for suffix in (".loader.js",".framework.js",".data",".wasm"):
        a=list((stage/"Build").glob("*"+suffix))
        need(len(a)==1 and a[0].is_file() and not a[0].is_symlink() and a[0].stat().st_size>0, "Unity payload missing: "+suffix)
        if suffix==".wasm":
            with a[0].open("rb") as f: need(f.read(4)==b"\0asm","Invalid wasm header")
    found=list(stage.rglob("*"))
    need(not stage.is_symlink() and not any(p.is_symlink() for p in found), "Unexpected player link")
    paths=sorted(p for p in found if p.is_file())
    size=sum(p.stat().st_size for p in paths)
    need(0<size<=MAX_UPLOAD_BYTES and len(paths)<=300, "Raw player exceeds artifact cap")
    proof={"variant":NAME, "base":BASE, "sourceTarSha256":tar_sha, "sourceReceiptSha256":RECEIPT_SHA, "workflowCommit":driver,
           "editor":UNITY, "unityPackageLockSha256":sha(lock),"requestedMode":"offline-vs-CPU", "built":True,
           "offlineBrowserGameplayIndependentlyVerified": False, "realPhoneTested":False,
           "notAuthenticHero":True, **evidence,
           "files":{p.relative_to(stage).as_posix():sha(p) for p in paths}}
    with zipfile.ZipFile(out,"x", compression=zipfile.ZIP_DEFLATED, compresslevel=5) as z:
        for p in paths: z.write(p,"Unity-WebGL/"+p.relative_to(stage).as_posix())
        z.writestr("BUILD-PROVENANCE.json", json.dumps(proof,sort_keys=True,indent=2))
        z.write(root/"source-copy/licenses/Quaternius-UltimateModularMen-CC0.txt","licenses/Quaternius-UltimateModularMen-CC0.txt")
        z.write(root/"source-copy/licenses/RussoOne-OFL.txt","licenses/RussoOne-OFL.txt")
    need(out.stat().st_size<=MAX_UPLOAD_BYTES, "ZIP exceeds artifact cap: do not upload")
    print(json.dumps({"playerZipSha256":sha(out),"playerZipBytes":out.stat().st_size,"variant":NAME}, sort_keys=True))

if __name__ == "__main__":
    root=pathlib.Path.cwd()
    action,*args=sys.argv[1:]
    if action=="unpack":
        unpack(root,args[0],int(args[1]),int(args[2]))
    elif action=="tests":
        print(json.dumps(test_report(pathlib.Path(args[0])),sort_keys=True))
    elif action=="package":
        package(root,pathlib.Path(args[0]),pathlib.Path(args[1]),*args[2:])
    else:
        raise SystemExit("Expected unpack, tests or package")
