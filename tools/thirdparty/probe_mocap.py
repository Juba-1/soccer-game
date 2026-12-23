# يقرأ ملفات FBX في الحزمة ويكتب وصفها (أسماء العظام، الطول، عدد الإطارات) بدون أي بيانات حركة.
# يشتغل على CI بـ bpy:  python probe_mocap.py <folder> <out.txt>
import sys, os, bpy
root, out = sys.argv[1], sys.argv[2]
lines = []
fbxs = sorted(os.path.join(d, f) for d, _, fs in os.walk(root) for f in fs if f.lower().endswith('.fbx'))
lines.append(f"{len(fbxs)} fbx files")
seen_rigs = set()
for path in fbxs:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    try:
        bpy.ops.import_scene.fbx(filepath=path, automatic_bone_orientation=False)
    except Exception as e:
        lines.append(f"{os.path.relpath(path, root)}: IMPORT FAILED {e}"); continue
    arms = [o for o in bpy.data.objects if o.type == 'ARMATURE']
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    acts = list(bpy.data.actions)
    rng = [tuple(a.frame_range) for a in acts]
    rel = os.path.relpath(path, root)
    lines.append(f"{rel}: armatures={len(arms)} meshes={len(meshes)} actions={len(acts)} ranges={rng} fps={bpy.context.scene.render.fps}")
    for a in arms:
        names = [b.name for b in a.data.bones]
        key = (len(names), names[0] if names else '')
        if key not in seen_rigs:
            seen_rigs.add(key)
            lines.append(f"  RIG {a.name} bones={len(names)}: " + ", ".join(names))
            hips = a.data.bones[0] if names else None
            if hips: lines.append(f"  root head={tuple(round(v,3) for v in hips.head_local)} scale={tuple(round(v,3) for v in a.scale)}")
open(out, 'w').write("\n".join(lines) + "\n")
print("\n".join(lines[:5]))
