"""
video_scout.py — أداة فهرسة فيديوهات الدراسة.

تطلع لكل فيديو:
  - sheets/sheet_XX.jpg : لوحات مصغرة (شبكة لقطات مع التوقيت) لفهم الفيديو بسرعة
  - cuts.csv            : أماكن القطع/تغيّر المشهد (تغيّر كبير بين إطارين)
  - motion.csv          : حركة الكاميرا لكل إطار (إزاحة أفقية/رأسية بالبكسل، ومقياس التقريب)
  - summary.json        : ملخص رقمي

الاستخدام:
  python3 video_scout.py VIDEO OUT_DIR [--every 4] [--cols 6] [--rows 4]
"""
import argparse, csv, json, os
import cv2
import numpy as np


def fmt(t):
    m, s = divmod(t, 60)
    return f"{int(m):02d}:{s:05.2f}"


def contact_sheets(cap, fps, n_frames, out_dir, every, cols, rows, thumb_w=320):
    os.makedirs(os.path.join(out_dir, "sheets"), exist_ok=True)
    step = max(1, int(round(every * fps)))
    idxs = list(range(0, n_frames, step))
    per = cols * rows
    sheets = []
    for s in range(0, len(idxs), per):
        tiles = []
        for i in idxs[s:s + per]:
            cap.set(cv2.CAP_PROP_POS_FRAMES, i)
            ok, fr = cap.read()
            if not ok:
                continue
            h = int(fr.shape[0] * thumb_w / fr.shape[1])
            th = cv2.resize(fr, (thumb_w, h), interpolation=cv2.INTER_AREA)
            cv2.rectangle(th, (0, 0), (118, 22), (0, 0, 0), -1)
            cv2.putText(th, fmt(i / fps), (4, 16), cv2.FONT_HERSHEY_SIMPLEX, 0.5, (255, 255, 255), 1, cv2.LINE_AA)
            tiles.append(th)
        if not tiles:
            continue
        th_h, th_w = tiles[0].shape[:2]
        while len(tiles) < per:
            tiles.append(np.zeros((th_h, th_w, 3), np.uint8))
        grid = np.vstack([np.hstack(tiles[r * cols:(r + 1) * cols]) for r in range(rows)])
        p = os.path.join(out_dir, "sheets", f"sheet_{len(sheets):02d}.jpg")
        cv2.imwrite(p, grid, [cv2.IMWRITE_JPEG_QUALITY, 80])
        sheets.append({"file": p, "start": fmt(idxs[s] / fps), "end": fmt(idxs[min(s + per, len(idxs)) - 1] / fps)})
    return sheets


def motion_and_cuts(cap, fps, out_dir, cut_thresh=0.45):
    """حركة الكاميرا عن طريق تتبع نقاط بين كل إطارين وتقدير تحويل تشابهي (إزاحة + تقريب)."""
    cap.set(cv2.CAP_PROP_POS_FRAMES, 0)
    prev, prev_hist = None, None
    rows, cuts = [], []
    i = 0
    W = 480
    while True:
        ok, fr = cap.read()
        if not ok:
            break
        scale = W / fr.shape[1]
        g = cv2.cvtColor(cv2.resize(fr, (W, int(fr.shape[0] * scale))), cv2.COLOR_BGR2GRAY)
        hist = cv2.calcHist([g], [0], None, [32], [0, 256]); cv2.normalize(hist, hist)
        dx = dy = 0.0; zoom = 1.0; cut = 0
        if prev is not None:
            hd = cv2.compareHist(prev_hist, hist, cv2.HISTCMP_BHATTACHARYYA)
            if hd > cut_thresh:
                cut = 1; cuts.append({"frame": i, "time": fmt(i / fps), "score": round(hd, 3)})
            else:
                pts = cv2.goodFeaturesToTrack(prev, 300, 0.01, 8)
                if pts is not None and len(pts) > 20:
                    nxt, st, _ = cv2.calcOpticalFlowPyrLK(prev, g, pts, None)
                    good = st.ravel() == 1
                    if good.sum() > 20:
                        M, _ = cv2.estimateAffinePartial2D(pts[good], nxt[good], method=cv2.RANSAC)
                        if M is not None:
                            zoom = float(np.hypot(M[0, 0], M[1, 0]))
                            # الإزاحة بوحدة بكسل الفيديو الأصلي، وعكس الإشارة = اتجاه حركة الكاميرا
                            dx = -float(M[0, 2]) / scale; dy = -float(M[1, 2]) / scale
        rows.append((i, round(i / fps, 3), round(dx, 2), round(dy, 2), round(zoom, 4), cut))
        prev, prev_hist = g, hist
        i += 1
    with open(os.path.join(out_dir, "motion.csv"), "w", newline="") as f:
        w = csv.writer(f); w.writerow(["frame", "t", "cam_dx", "cam_dy", "zoom", "cut"]); w.writerows(rows)
    with open(os.path.join(out_dir, "cuts.csv"), "w", newline="") as f:
        w = csv.DictWriter(f, ["frame", "time", "score"]); w.writeheader(); w.writerows(cuts)
    return rows, cuts


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("video"); ap.add_argument("out")
    ap.add_argument("--every", type=float, default=4.0)
    ap.add_argument("--cols", type=int, default=6); ap.add_argument("--rows", type=int, default=4)
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)
    cap = cv2.VideoCapture(a.video)
    fps = cap.get(cv2.CAP_PROP_FPS); n = int(cap.get(cv2.CAP_PROP_FRAME_COUNT))
    sheets = contact_sheets(cap, fps, n, a.out, a.every, a.cols, a.rows)
    rows, cuts = motion_and_cuts(cap, fps, a.out)
    dx = np.array([r[2] for r in rows]); dy = np.array([r[3] for r in rows])
    summary = {"video": a.video, "fps": fps, "frames": n, "duration": fmt(n / fps),
               "sheets": sheets, "cuts": len(cuts),
               "cam_speed_px_per_frame": {"mean": round(float(np.hypot(dx, dy).mean()), 2),
                                          "p95": round(float(np.percentile(np.hypot(dx, dy), 95)), 2)}}
    json.dump(summary, open(os.path.join(a.out, "summary.json"), "w"), ensure_ascii=False, indent=1)
    print(json.dumps({k: summary[k] for k in ("duration", "cuts", "cam_speed_px_per_frame")}, ensure_ascii=False), len(sheets), "sheets")


if __name__ == "__main__":
    main()
