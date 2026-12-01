import numpy as np, json, sys
def line(p, q):
    return np.cross([*p, 1.0], [*q, 1.0])
def meet(l1, l2):
    v = np.cross(l1, l2); return v[:2] / v[2]
def solve(far, near, left, right, c=(640, 360)):
    """كل خط نقطتين. يرجع البعد البؤري ونقاط الزوايا ونسبة الطول للعرض."""
    Lf, Ln, Ll, Lr = (line(*s) for s in (far, near, left, right))
    v1, v2 = meet(Lf, Ln), meet(Ll, Lr)
    c = np.array(c, float)
    f = np.sqrt(-np.dot(v1 - c, v2 - c))
    K = np.array([[f, 0, c[0]], [0, f, c[1]], [0, 0, 1]])
    Ki = np.linalg.inv(K)
    d1 = Ki @ [*v1, 1]; d2 = Ki @ [*v2, 1]
    n = np.cross(d1, d2); n /= np.linalg.norm(n)
    corners = {k: meet(a, b) for k, (a, b) in {'FL': (Lf, Ll), 'FR': (Lf, Lr), 'NL': (Ln, Ll), 'NR': (Ln, Lr)}.items()}
    def world(p):
        r = Ki @ [*p, 1]; return r / np.dot(n, r)
    W = {k: world(p) for k, p in corners.items()}
    length = (np.linalg.norm(W['FR'] - W['FL']) + np.linalg.norm(W['NR'] - W['NL'])) / 2
    width = (np.linalg.norm(W['NL'] - W['FL']) + np.linalg.norm(W['NR'] - W['FR'])) / 2
    ang = np.degrees(np.arccos(abs(np.dot(d1 / np.linalg.norm(d1), d2 / np.linalg.norm(d2)))))
    return dict(f=f, hfov=2 * np.degrees(np.arctan(c[0] / f)), corners={k: v.round(1).tolist() for k, v in corners.items()},
                aspect=length / width, ortho_check=ang)
if __name__ == '__main__':
    far = ((215, 130), (1085, 248)); near = ((0, 430), (1178, 649))
    left = ((215, 130), (10, 265)); right = ((1085, 248), (1178, 649))
    print(json.dumps(solve(far, near, left, right), indent=1))
    # حساسية: نهز كل نقطة ±3 بكسل
    rng = np.random.default_rng(1); A = []
    for _ in range(2000):
        j = lambda s: tuple(tuple(np.add(p, rng.normal(0, 3, 2))) for p in s)
        try:
            r = solve(j(far), j(near), j(left), j(right))
            if np.isfinite(r['aspect']): A.append((r['aspect'], r['f']))
        except Exception: pass
    A = np.array(A); print('aspect p10/50/90', np.percentile(A[:, 0], [10, 50, 90]).round(3), 'f', np.percentile(A[:, 1], [10, 50, 90]).round(0))
