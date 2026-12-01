# سرعة الكاميرا فوق الأرض (بوحدة W/ث) لكل إطار: تتبع حامل الكرة = سرعته.
import cv2, numpy as np, sys
vid, Hf, t0, t1, out = sys.argv[1], sys.argv[2], float(sys.argv[3]), float(sys.argv[4]), sys.argv[5]
Hw = np.load(Hf)
cap = cv2.VideoCapture(vid); cap.set(cv2.CAP_PROP_POS_MSEC, t0 * 1000)
orb = cv2.SIFT_create(1500)
mask = np.zeros((360, 640), np.uint8); mask[55:295, :] = 255
bf = cv2.BFMatcher()
def W(p): q = Hw @ [p[0], p[1], 1]; return q[:2] / q[2]
prev = None; rows = []
while True:
    t = cap.get(cv2.CAP_PROP_POS_MSEC) / 1000
    ok, f = cap.read()
    if not ok or t > t1: break
    g = cv2.cvtColor(cv2.resize(f, (640, 360)), cv2.COLOR_BGR2GRAY)
    k, d = orb.detectAndCompute(g, mask)
    if prev is not None and d is not None and prev[1] is not None and len(k) > 20:
        m = [a for a, b in bf.knnMatch(d, prev[1], k=2) if a.distance < 0.7 * b.distance]
        if len(m) >= 15:
            src = np.float32([k[a.queryIdx].pt for a in m]) * 2; dst = np.float32([prev[0][a.trainIdx].pt for a in m]) * 2
            H, inl = cv2.findHomography(dst, src, cv2.RANSAC, 2.0)   # سابق -> حالي
            if H is not None and inl.sum() >= 15:
                c = np.float64([640, 300]); c2 = H @ [*c, 1]; c2 = c2[:2] / c2[2]
                dw = W(c) - W(c2)   # الأرض تحركت عكس الكاميرا
                rows.append((t, *dw, int(inl.sum())))
    prev = (k, d)
np.savetxt(out, np.array(rows), fmt='%.4f')
print(len(rows), 'frames')
