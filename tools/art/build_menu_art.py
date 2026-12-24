# خلفيات القوائم المرسومة (نار / ثلج / المواجهة): مولدة بالكود بالكامل (numpy + Pillow)، بدون أي صورة خارجية.
# الأسلوب: ضربات فرشاة كبيرة وألوان بدرجات واضحة (cel) مثل رسومات الشخصيات، مو ضجيج ناعم.
# التشغيل: python tools/art/build_menu_art.py <مجلد الإخراج>
import sys, os, math
import numpy as np
from PIL import Image, ImageFilter

W, H = 1600, 900
rng = np.random.default_rng(7)

def hexc(h):
    return np.array([int(h[i:i+2], 16) / 255 for i in (1, 3, 5)], dtype=np.float32)

def value_noise(w, h, cells_x, seed):
    r = np.random.default_rng(seed)
    cy = max(2, int(cells_x * h / w) + 2)
    g = r.random((cy + 1, cells_x + 2)).astype(np.float32)
    xs = np.linspace(0, cells_x, w, endpoint=False)
    ys = np.linspace(0, cy - 1, h, endpoint=False)
    x0 = xs.astype(int); y0 = ys.astype(int)
    fx = xs - x0; fy = ys - y0
    fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy)
    a = g[y0][:, x0]; b = g[y0][:, x0 + 1]; c = g[y0 + 1][:, x0]; d = g[y0 + 1][:, x0 + 1]
    top = a + (b - a) * fx[None, :]; bot = c + (d - c) * fx[None, :]
    return top + (bot - top) * fy[:, None]

def fbm(w, h, cells, seed, octaves=4):
    out = np.zeros((h, w), np.float32); amp = 1.0; tot = 0
    for o in range(octaves):
        out += amp * value_noise(w, h, cells * 2 ** o, seed + o * 31); tot += amp; amp *= 0.5
    return out / tot

def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t)

def mix(a, b, t):
    return a * (1 - t[..., None]) + b * t[..., None]

Y, X = np.mgrid[0:H, 0:W].astype(np.float32)
U, V = X / W, Y / H

def brush(seed, angle_deg, strength):
    # خطوط فرشاة: ضجيج ممطوط باتجاه واحد
    a = math.radians(angle_deg)
    n = value_noise(W * 3, H * 3, 260, seed)
    img = Image.fromarray((n * 255).astype(np.uint8)).resize((W * 3, H * 3))
    img = img.filter(ImageFilter.GaussianBlur(0.6)).rotate(angle_deg, resample=Image.BILINEAR)
    img = img.resize((W * 3, max(1, H * 3 // 8))).resize((W * 3, H * 3), Image.BILINEAR)
    arr = np.asarray(img, np.float32) / 255
    cx, cy = arr.shape[1] // 2, arr.shape[0] // 2
    arr = arr[cy - H // 2: cy - H // 2 + H, cx - W // 2: cx - W // 2 + W]
    return 1 + (arr - 0.5) * strength

def bands(t, n, soft=0.08):
    # درجات لون واضحة (رسم كرتوني) بحواف ناعمة شوي
    t = np.clip(t, 0, 1) * n
    f = np.floor(t); r = t - f
    return (f + smooth(1 - soft, 1, r)) / n

def fire_canvas():
    warp = fbm(W, H, 5, 11)
    t = np.clip(1 - V + 0.25 * (warp - 0.5), 0, 1)
    glow = np.exp(-(((U - 0.18) / 0.55) ** 2 + ((V - 1.05) / 0.45) ** 2))
    base = bands(np.clip(0.12 + 0.8 * glow + 0.12 * (1 - t), 0, 1), 6, 0.55)
    pal = [hexc('#0E080B'), hexc('#2A0B0E'), hexc('#5C1110'), hexc('#9A1E12'), hexc('#D6401A'), hexc('#FF8A2A'), hexc('#FFC94A')]
    idx = base * (len(pal) - 1)
    i0 = np.clip(np.floor(idx).astype(int), 0, len(pal) - 2); fr = idx - i0
    P = np.stack(pal)
    img = P[i0] * (1 - fr[..., None]) + P[i0 + 1] * fr[..., None]
    # ألسنة لهب بطبقات (من الغامق للأصفر)، كل طبقة أقصر من اللي قبلها
    cols = ['#6E130E', '#B8280F', '#F0561A', '#FF9A2E', '#FFD860']
    for k, c in enumerate(cols):
        n = fbm(W, H, 9 + 3 * k, 100 + k, 3)
        tongues = (0.5 + 0.5 * np.sin(U * (14 + 5 * k) * math.pi + n * 6 + k)) ** 3
        height = (0.62 - 0.11 * k) * (0.35 + 0.65 * tongues) * (0.55 + 0.9 * np.exp(-((U - 0.2) / 0.5) ** 2))
        lift = 1 - V - 0.05 * (n - 0.5) * 4
        m = smooth(-0.004, 0.004, height - lift) * (0.88 if k < 4 else 0.95)
        img = mix(img, hexc(c), m)
    # صخور بازلت في المقدمة بحافة حمراء ساخنة
    ridge = 0.12 + 0.07 * fbm(W, 1, 7, 300, 4)[0] + 0.05 * np.abs(np.sin(U[0] * 9))
    ridge = ridge[None, :]
    lift = 1 - V
    rock = smooth(-0.003, 0.003, ridge - lift)
    rim = smooth(0.012, 0.0, np.abs(ridge - lift)) * (lift < ridge + 0.01)
    rocktex = 0.85 + 0.3 * fbm(W, H, 30, 301, 3)
    img = mix(img, hexc('#140C0E') * rocktex[..., None], rock)
    img = mix(img, hexc('#FF6A22'), rim * 0.9)
    # شقوق حمم في الصخر
    cr = fbm(W, H, 18, 320, 3)
    crack = smooth(0.018, 0.0, np.abs(cr - 0.5)) * rock * smooth(0.0, 0.06, ridge - lift)
    img = mix(img, hexc('#FF8B2C'), crack * 0.85)
    # جمر طاير
    img = embers(img, 260, ['#FFD15C', '#FF8A2A', '#FFF1B0'], 0.95)
    img *= brush(41, 72, 0.12)[..., None]
    vign = 1 - 0.55 * smooth(0.45, 1.25, np.hypot(U - 0.3, (V - 0.7) * 1.2))
    return np.clip(img * vign[..., None], 0, 1)

def embers(img, n, cols, maxv):
    out = img.copy()
    for _ in range(n):
        x, y = rng.random() * W, rng.random() * H * 0.95
        r = 0.9 + rng.random() ** 4 * 3.5
        x0, x1 = int(max(0, x - r * 4)), int(min(W, x + r * 4 + 1))
        y0, y1 = int(max(0, y - r * 4)), int(min(H, y + r * 4 + 1))
        if x1 <= x0 or y1 <= y0: continue
        d = np.hypot(X[y0:y1, x0:x1] - x, Y[y0:y1, x0:x1] - y)
        a = np.clip(1.2 - d / r, 0, 1) ** 1.5 * maxv * (0.4 + 0.6 * rng.random())
        c = hexc(cols[rng.integers(len(cols))])
        out[y0:y1, x0:x1] = out[y0:y1, x0:x1] * (1 - a[..., None]) + c * a[..., None]
    return out

def poly_mask(pts):
    # مضلع محدب/عادي: اختبار نصف المستوى بالرسم عبر Pillow (أسرع)
    from PIL import ImageDraw
    m = Image.new('L', (W * 2, H * 2), 0)
    ImageDraw.Draw(m).polygon([(px * 2, py * 2) for px, py in pts], fill=255)
    return np.asarray(m.resize((W, H), Image.LANCZOS), np.float32) / 255

def ice_canvas():
    warp = fbm(W, H, 4, 51)
    glow = np.exp(-(((U - 0.82) / 0.55) ** 2 + ((V - 1.0) / 0.5) ** 2))
    t = bands(np.clip(0.06 + 0.62 * glow + 0.1 * (V) + 0.1 * (warp - 0.5), 0, 1), 6, 0.6)
    pal = [hexc('#050C1E'), hexc('#0B1B3A'), hexc('#143061'), hexc('#1F4F8E'), hexc('#3D86C6'), hexc('#8ED4F5'), hexc('#E2F6FF')]
    idx = t * (len(pal) - 1)
    i0 = np.clip(np.floor(idx).astype(int), 0, len(pal) - 2); fr = idx - i0
    P = np.stack(pal)
    img = P[i0] * (1 - fr[..., None]) + P[i0 + 1] * fr[..., None]
    # بلورات جليد: ثلاث طبقات، البعيدة أغمق وأزرق، القريبة أفتح بحافة بيضاء
    layers = [(14, 0.55, 0.85, '#16366B', '#0E2550', '#4F8FD0', 0.75),
              (11, 0.42, 1.0, '#2F6FB2', '#1A4885', '#BFE9FF', 0.9),
              (8, 0.30, 1.0, '#9AD8F7', '#3F8CCB', '#FFFFFF', 1.0)]
    for li, (count, hmax, alpha, light, dark, rimc, ra) in enumerate(layers):
        for _ in range(count):
            cx = rng.random() * W
            if li == 2 and 0.25 < cx / W < 0.7 and rng.random() < 0.7: cx = W * (0.7 + 0.3 * rng.random()) if rng.random() < 0.6 else W * 0.25 * rng.random()
            h = H * hmax * (0.45 + 0.55 * rng.random())
            w = h * (0.34 + 0.22 * rng.random())
            lean = (rng.random() - 0.5) * w * 0.9
            base = H + 10
            tip = (cx + lean, base - h)
            left = (cx - w / 2, base); right = (cx + w / 2, base)
            m1 = (cx - w * 0.12 + lean * 0.2, base); m2 = (cx + w * 0.2 + lean * 0.2, base)
            shoulder = (cx - w * 0.42 + lean * 0.25, base - h * (0.35 + 0.2 * rng.random()))
            faces = [([tip, shoulder, left, m1], hexc(light) * (0.95 + 0.1 * rng.random())),
                     ([tip, m1, m2], np.clip(hexc(light) * 0.8 + hexc(dark) * 0.2, 0, 1)),
                     ([tip, m2, right], hexc(dark))]
            grad = (1 - smooth(base - h, base, Y))[..., None] * 0.16
            for pts, col in faces:
                img = mix(img, np.clip(col + grad, 0, 1), poly_mask(pts) * alpha)
            left = shoulder
            # حافة مضيئة على الضلع اليسار
            from PIL import ImageDraw
            e = Image.new('L', (W * 2, H * 2), 0)
            ImageDraw.Draw(e).line([(tip[0] * 2, tip[1] * 2), (left[0] * 2, left[1] * 2)], fill=255, width=4 if li < 2 else 6)
            em = np.asarray(e.resize((W, H), Image.LANCZOS), np.float32) / 255
            img = mix(img, hexc(rimc), em * ra * (1 - smooth(base - h * 0.2, base, Y)))
    # ضباب بارد تحت
    fog = smooth(0.7, 1.0, V) * (0.35 + 0.3 * fbm(W, H, 6, 77, 3))
    img = mix(img, hexc('#CDEFFF'), fog * 0.35)
    img = embers(img, 220, ['#FFFFFF', '#CFF1FF', '#8ED4F5'], 0.9)
    img *= brush(43, 108, 0.10)[..., None]
    vign = 1 - 0.55 * smooth(0.45, 1.25, np.hypot(U - 0.7, (V - 0.7) * 1.2))
    return np.clip(img * vign[..., None], 0, 1)

def clash(fire, ice):
    # خط المواجهة: قطري متكسر، قلبه أبيض حار، ذهبي من جهة النار وسماوي من جهة الثلج
    r = np.random.default_rng(3)
    ys = np.linspace(-0.05, 1.05, 12)
    xs = 0.56 - 0.12 * ys + (r.random(12) - 0.5) * 0.045
    seam = np.interp(V[:, 0], ys, xs)[:, None]
    d = (U - seam) * W   # بكسل
    m = smooth(-1.2, 1.2, d)
    img = mix(fire, ice, m)
    core = np.exp(-(d / 2.2) ** 2)
    warm = np.exp(-(np.minimum(d, 0) / 16) ** 2) * (d < 0)
    cold = np.exp(-(np.maximum(d, 0) / 16) ** 2) * (d >= 0)
    img = img + hexc('#FFB13A') * warm[..., None] * 0.55 + hexc('#6FD6FF') * cold[..., None] * 0.55
    img = mix(img, hexc('#FFFDF2'), core)
    return np.clip(img, 0, 1)

def save(arr, path, q=86):
    Image.fromarray((np.clip(arr, 0, 1) * 255).astype(np.uint8)).save(path, quality=q, optimize=True, progressive=True)
    print(path, os.path.getsize(path))

if __name__ == '__main__':
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    f = fire_canvas(); i = ice_canvas()
    save(f, os.path.join(out, 'fire.jpg'))
    save(i, os.path.join(out, 'ice.jpg'))
    save(clash(f, i), os.path.join(out, 'clash.jpg'))
