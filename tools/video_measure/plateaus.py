import numpy as np, sys
for fn in sys.argv[1:]:
    d = np.loadtxt(fn); t = d[:, 0]; dt = np.diff(t, prepend=t[0] - 1/30); dt[dt <= 0] = 1/30
    v = d[:, 1:3] / dt[:, None]; sp = np.linalg.norm(v, axis=1); ok = sp < 1.5
    k = 15
    vs = np.array([np.mean(v[max(0, i-k//2):i+k//2+1][ok[max(0, i-k//2):i+k//2+1]], axis=0) if ok[max(0, i-k//2):i+k//2+1].any() else [0, 0] for i in range(len(v))])
    s = np.linalg.norm(vs, axis=1)
    print(fn, 'pct50/90/95/99:', np.percentile(s, [50, 90, 95, 99]).round(3))
    i = 0
    while i < len(s):
        j = i
        while j + 1 < len(s) and abs(s[j+1] - s[i]) < 0.12 * max(s[i], 1e-3) and t[j+1] - t[j] < 0.1: j += 1
        if t[j] - t[i] >= 0.7 and s[i] > 0.12: print(f'   {t[i]:6.2f}-{t[j]:6.2f}  {s[i:j+1].mean():.3f} W/s')
        i = j + 1
