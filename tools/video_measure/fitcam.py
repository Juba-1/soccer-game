# كاميرا فيزيائية (بعد بؤري + دوران + موقع) مع أبعاد المنطقة كمجاهيل، من نقاط علامات الملعب في لقطة لعب.
# الوحدة: عرض الملعب W. المرمى الأيسر u=0، الخط البعيد v=0، المنطقة متمركزة على v=0.5.
# عرض المرمى وعرض المنطقة ما يعتمدون على البعد البؤري؛ العمق (على طول الملعب) يعتمد عليه، فنثبته (--f).
# الاستخدام: python3 -I fitcam.py --f 1600 --out H.npy
# النقاط الافتراضية: V2 @ 0:32.5 (research/notes/04).
import argparse, json
import numpy as np, cv2
from scipy.optimize import least_squares

ap = argparse.ArgumentParser()
ap.add_argument('--f', type=float, default=1600)
ap.add_argument('--out', default='H.npy')
ap.add_argument('--points', help='JSON {name: [x, y]} بنفس الأسماء تحت')
a = ap.parse_args()

obs = {  # P1..P3 زوايا المنطقة الكبيرة، P4..P5 الصغيرة، T خط بعيد، BL خط المنطقة السفلي، G القائمين
    'P1': (235, 185), 'P2': (555, 186), 'P3': (505, 420), 'P4': (310, 222), 'P5': (225, 355),
    'T1': (300, 109), 'T2': (700, 109), 'T3': (1000, 108), 'BL': (0, 430), 'G1': (185, 237), 'G2': (90, 335)}
if a.points: obs.update({k: tuple(v) for k, v in json.load(open(a.points)).items()})
names = list(obs); img = np.float64([obs[n] for n in names])

def world(q):
    D, B, d, b, t1, t2, t3, bl, g1, g2 = q[6:]
    return np.float64([(0, .5 - B, 0), (D, .5 - B, 0), (D, .5 + B, 0), (d, .5 - b, 0), (d, .5 + b, 0),
                       (t1, 0, 0), (t2, 0, 0), (t3, 0, 0), (bl, .5 + B, 0), (0, g1, 0), (0, g2, 0)])

K = np.float64([[a.f, 0, 640], [0, a.f, 360], [0, 0, 1]])
def res(q):
    pr, _ = cv2.projectPoints(world(q), q[0:3], q[3:6], K, None)
    return np.concatenate([(pr.reshape(-1, 2) - img).ravel(), [300 * (q[-2] + q[-1] - 1)]])  # القائمين متماثلين

# بداية: PnP على تخمين أولي للأبعاد
g0 = np.float64([.22, .24, .08, .15, .1, .35, .55, .05, .44, .62])
_, rv, tv = cv2.solvePnP(world(np.concatenate([np.zeros(6), g0])), img, K, None)
r = least_squares(res, np.concatenate([rv.ravel(), tv.ravel(), g0]), x_scale='jac')
q = r.x
err = np.sqrt((res(q)[:-1].reshape(-1, 2) ** 2).sum(1))
R = cv2.Rodrigues(q[0:3])[0]; t = q[3:6]; cam = -R.T @ t
print(f'f={a.f:.0f}  mean reproj err={err.mean():.2f}px  camera(u,v,z)={cam.round(3)}')
print(f'big box depth={q[6]:.3f}W width={2*q[7]:.3f}W | small box depth={q[8]:.3f}W width={2*q[9]:.3f}W | goal width={q[-1]-q[-2]:.3f}W')
Hg = np.linalg.inv(K @ np.column_stack([R[:, 0], R[:, 1], t]))   # صورة -> أرض
np.save(a.out, Hg)
up = np.sign(cam[2])
def proj(X): return cv2.projectPoints(np.float64([X]), q[0:3], t, K, None)[0].ravel()
def ground(p): v = Hg @ [*p, 1]; return v[:2] / v[2]
def height(foot, top_y):
    g = ground(foot); hs = np.linspace(0, .2, 4001)
    ys = np.array([proj((g[0], g[1], up * h))[1] for h in hs]); return hs[np.argmin(np.abs(ys - top_y))]
print('goal height (both posts):', round(height((185, 237), 105), 4), round(height((90, 335), 180), 4), 'W')
for foot, top in [((245, 250), 145), ((600, 340), 205), ((790, 262), 170), ((1150, 262), 165), ((925, 170), 95)]:
    print(f'player at {foot}: height {height(foot, top):.4f} W')
