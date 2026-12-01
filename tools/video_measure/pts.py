# يحول نقاط صورة (موقع القدم) في أوقات معينة لموقع أرضي بوحدة عرض الملعب، بعد إلغاء حركة الكاميرا.
# الاستخدام: pts.py video ref_time H.npy "t:x,y" ...
import cv2, numpy as np, sys
vid, tref, Hw = sys.argv[1], float(sys.argv[2]), np.load(sys.argv[3])
cap = cv2.VideoCapture(vid)
def frame_at(t):
    cap.set(cv2.CAP_PROP_POS_MSEC, t * 1000); return cap.read()[1]
sift = cv2.SIFT_create(4000)
mask = np.zeros((720, 1280), np.uint8); mask[105:590, :] = 255
g = lambda f: cv2.cvtColor(f, cv2.COLOR_BGR2GRAY)
ref = frame_at(tref); kr, dr = sift.detectAndCompute(g(ref), mask)
bf = cv2.BFMatcher()
out = []
for arg in sys.argv[4:]:
    t, xy = arg.split(':'); t = float(t); x, y = map(float, xy.split(','))
    f = frame_at(t); k, d = sift.detectAndCompute(g(f), mask)
    m = [a for a, b in bf.knnMatch(d, dr, k=2) if a.distance < 0.7 * b.distance]
    src = np.float32([k[a.queryIdx].pt for a in m]); dst = np.float32([kr[a.trainIdx].pt for a in m])
    H, inl = cv2.findHomography(src, dst, cv2.RANSAC, 2.0)
    q = Hw @ H @ [x, y, 1]; q = q[:2] / q[2]
    out.append((t, q)); print(f't={t:.3f} img=({x:.0f},{y:.0f}) inliers={int(inl.sum())} world={q.round(4)}')
for (t0, a), (t1, b) in zip(out, out[1:]):
    print(f'  {t0:.2f}->{t1:.2f}: speed = {np.linalg.norm(b - a) / (t1 - t0):.3f} W/s')
(ta, a), (tb, b) = out[0], out[-1]
print(f'TOTAL: {np.linalg.norm(b - a):.3f} W in {tb - ta:.2f}s = {np.linalg.norm(b - a) / (tb - ta):.3f} W/s  (x36 = {36 * np.linalg.norm(b - a) / (tb - ta):.2f} m/s on our pitch)')
