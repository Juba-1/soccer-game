# يبني شخصيات علي الست (رسوماته، 24 ديسمبر 2026) على هيكل لاعبنا نفسه (Footballer.fbx)، فكل الحركات
# (القديمة والموشن كابتشر، D-077) تشتغل عليهم بدون أي نقل. كل شخصية = رأس خاص Head_<Id> + قطع Acc_<id>_<part>
# مربوطة بنفس العظام. القطع مبنية بالكود (أشكال بسيطة مشطوفة، بدون أي أصل خارجي غير Footballer.fbx، CC0).
# المواد: أسماء الطقم القديمة (Skin, Shirt, Shorts...) تتلون بألوان الفريق وقت التشغيل، والألوان الثابتة Fx*
# (KitPalette.cs) تاخذ لونها من الرسومات. D-081.
#
# الاستخدام: python build_roster.py -- <Footballer.fbx> <FootballerKit.fbx> [report.json] [preview.blend]
# الناتج نفس الهيكل ونفس الحركات + كل المجسمات الجديدة (والقديمة كما هي، للحارس والفرق الثانية).
import bpy, bmesh, sys, os, json, math
from mathutils import Vector, Matrix, Quaternion, Euler
from mathutils.bvhtree import BVHTree

args = sys.argv[sys.argv.index('--') + 1:]
src_fbx, out_fbx = args[0], args[1]
report_path = args[2] if len(args) > 2 else None
blend_path = args[3] if len(args) > 3 else None   # برا مجلد Unity (Unity يحاول يستورد .blend)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src_fbx, automatic_bone_orientation=False)
rig = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
assert rig.name == 'Footballer', rig.name
rig.data.pose_position = 'REST'
STOCK = {o.name: o for o in bpy.data.objects if o.type == 'MESH'}
SCN = bpy.context.scene
# أسماء الحركات ترجع مثل الأصل (Footballer|Idle بعد التصدير)
for a in bpy.data.actions:
    a.name = a.name.split('|')[-1]
    a.use_fake_user = True

# ───────────────────────── المواد ─────────────────────────
# ألوان المعاينة فقط (Blender). اللعبة تاخذ ألوان Fx* من KitPalette.cs والباقي من الطقم.
PALETTE = {
    'FxGold': 0xE0A92E, 'FxLeather': 0x6E3D20, 'FxLeatherDark': 0x3A2416, 'FxMetal': 0xB4BCC6,
    'FxRed': 0xC9202B, 'FxRedDark': 0x7E141C, 'FxBlack': 0x1E1B22, 'FxNavy': 0x1F2D4C,
    'FxWhite': 0xEEF3F8, 'FxGrey': 0x9FADBB, 'FxBlue': 0x52AEE6, 'FxCream': 0xEDE3D2,
    'FxFur': 0xD6CBB6, 'FxMaskRed': 0xD02A2A, 'FxGlowFlame': 0xFF7A1A, 'FxGlowEmber': 0xFFC23A,
    'FxGlowIce': 0xA8E8FF, 'FxIce': 0xDDF3FF, 'FxGlass': 0x7FD4FF, 'FxRope': 0xB81E2A, 'FxGoldDark': 0xA8741C,
}
KIT_PREVIEW = {'Skin': 0xD3A27C, 'Shirt': 0xFA343D, 'ShirtTrim': 0xFFC858, 'Shorts': 0x24182D, 'ShortsTrim': 0xFFC858,
               'Socks': 0xDF243E, 'Boots': 0xFFF0CB, 'BootsTrim': 0xFFC858, 'Hair': 0x3A2416, 'Eyebrows': 0x2A1A10,
               'Eye': 0x101010, 'Detail': 0xD9BF4D}

def hexcol(h):
    c = (((h >> s) & 255) / 255.0 for s in (16, 8, 0))
    return tuple(v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in c)   # sRGB -> خطي (Blender)

def material(name):
    m = bpy.data.materials.get(name)
    if m is None:
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        c = hexcol(PALETTE.get(name, KIT_PREVIEW.get(name, 0xFF00FF)))
        m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (*c, 1)
        m.diffuse_color = (*c, 1)
    return m

def slot(o, name):
    me = o.data
    for i, m in enumerate(me.materials):
        if m.name == name: return i
    me.materials.append(material(name))
    return len(me.materials) - 1

# ───────────────────────── أدوات المجسمات ─────────────────────────
def copy_part(src, name):
    o = STOCK[src].copy()
    o.data = STOCK[src].data.copy()
    o.name = name; o.data.name = name
    SCN.collection.objects.link(o)
    return o

def recolor(o, fn):
    """fn(center, normal, material_name) -> اسم مادة جديدة أو None."""
    me = o.data
    names = [m.name for m in me.materials]
    plan = []
    for p in me.polygons:
        new = fn(p.center.copy(), p.normal.copy(), names[p.material_index])
        plan.append(new)
    for p, new in zip(me.polygons, plan):
        if new: p.material_index = slot(o, new)
    prune_materials(o)

def prune_materials(o):
    me = o.data
    used = sorted({p.material_index for p in me.polygons})
    if len(used) == len(me.materials): return
    names = [me.materials[i].name for i in used]
    idx = [used.index(p.material_index) for p in me.polygons]
    me.materials.clear()
    for n in names: me.materials.append(material(n))
    for p, i in zip(me.polygons, idx): p.material_index = i

def cut(o, planes):
    """يقص المجسم بمستويات (نقطة، اتجاه) عشان حدود الألوان تطلع خط نظيف بدل حواف الوجوه المسننة.
    النقاط الجديدة تاخذ أوزان العظام بالتوسيط (bmesh يقسم الحواف مع بياناتها)."""
    bm = bmesh.new(); bm.from_mesh(o.data)
    for co, no in planes:
        geom = list(bm.verts) + list(bm.edges) + list(bm.faces)
        bmesh.ops.bisect_plane(bm, geom=geom, plane_co=Vector(co), plane_no=Vector(no), dist=1e-5)
    # القص يطلع وجوه بأضلاع كثيرة، والنفخ بعده يخليها مو مستوية: Unity كان يرميها (فتحات في الجسم)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bm.to_mesh(o.data); bm.free()

def xcut(x): return [((x, 0, 0), (1, 0, 0)), ((-x, 0, 0), (1, 0, 0))]
def zcut(z): return [((0, 0, z), (0, 0, 1))]

def delete_faces(o, fn):
    bm = bmesh.new(); bm.from_mesh(o.data)
    names = [m.name for m in o.data.materials]
    dead = [f for f in bm.faces if fn(f.calc_center_median(), f.normal, names[f.material_index])]
    bmesh.ops.delete(bm, geom=dead, context='FACES')
    loose = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=loose, context='VERTS')
    bm.to_mesh(o.data); bm.free()
    prune_materials(o)

def displace(o, fn, mats=None):
    """يحرك كل نقطة (نفس المكان = نفس الحركة، فما تنفتح فواصل). fn(co, normal) -> Vector إزاحة.
    mats: بس النقاط اللي على وجوه بهذي المواد."""
    me = o.data
    allow = None
    if mats:
        allow = {vi for p in me.polygons if me.materials[p.material_index].name in mats for vi in p.vertices}
    groups = {}
    for v in me.vertices:
        groups.setdefault((round(v.co.x, 4), round(v.co.y, 4), round(v.co.z, 4)), []).append(v)
    if allow is not None:
        groups = {k: vs for k, vs in groups.items() if any(v.index in allow for v in vs)}
    for vs in groups.values():
        n = Vector((0, 0, 0))
        for v in vs: n += v.normal
        n = n.normalized() if n.length > 1e-6 else Vector((0, 0, 1))
        d = fn(vs[0].co.copy(), n)
        for v in vs: v.co += d
    me.update()

def smoothstep(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a))) if b != a else (1.0 if x >= a else 0.0)
    return t * t * (3 - 2 * t)

def section(o, z, side=None, axis=2, tol=0.012, mats=None):
    """حدود المقطع: النقاط القريبة من z (على المحور axis). side: +1 يسار، -1 يمين (حسب x)."""
    me = o.data
    pts = []
    vmats = {}
    if mats:
        for p in me.polygons:
            if me.materials[p.material_index].name in mats:
                for vi in p.vertices: vmats[vi] = True
    for v in me.vertices:
        c = v.co
        if abs(c[axis] - z) > tol: continue
        if side and c.x * side <= 0.01: continue
        if mats and v.index not in vmats: continue
        pts.append(c.copy())
    if not pts: return None
    lo = Vector([min(p[i] for p in pts) for i in range(3)])
    hi = Vector([max(p[i] for p in pts) for i in range(3)])
    return lo, hi

# ── بناء أشكال جديدة في bmesh واحد لكل قطعة ──
class Builder:
    def __init__(self):
        self.bm = bmesh.new()
        self.bm.verts.layers.int.new('bone')   # قبل أي نقطة: إضافة طبقة بعدين تبطل مراجع النقاط
        self.mats = []
        self.rigid = {}       # vert index -> bone (للقطع الثابتة)

    def mat(self, name):
        if name not in self.mats: self.mats.append(name)
        return self.mats.index(name)

    def _faces(self, faces, m, smooth=True, bone=None):
        mi = self.mat(m)
        for f in faces:
            f.material_index = mi
            f.smooth = smooth
        if bone:
            for f in faces:
                for v in f.verts: v[self.bone_layer()] = self.bone_id(bone)

    def bone_layer(self):
        return self.bm.verts.layers.int.get('bone')

    _bones = []
    def bone_id(self, name):
        if name not in Builder._bones: Builder._bones.append(name)
        return Builder._bones.index(name) + 1

    def sweep(self, pts, radii, m, sides=6, up=Vector((0, 0, 1)), flat=1.0, cap=True, mats=None, bone=None,
              smooth=True, twist=0.0):
        """أنبوب على خط نقاط بنصف قطر لكل نقطة (ضفيرة، شنب، حبل). mats: مادة لكل مقطع بدل m."""
        bm = self.bm
        rings = []
        n = len(pts)
        for i, p in enumerate(pts):
            t = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized()
            u = up - t * up.dot(t)
            if u.length < 1e-4: u = Vector((1, 0, 0)) - t * t.x
            u.normalize(); w = t.cross(u)
            r = radii[i]
            ring = []
            for k in range(sides):
                a = 2 * math.pi * k / sides + twist * i
                ring.append(bm.verts.new(p + (u * math.cos(a) * flat + w * math.sin(a)) * r))
            rings.append(ring)
        faces = []
        seg_faces = []
        for i in range(n - 1):
            fs = []
            for k in range(sides):
                a, b = rings[i][k], rings[i][(k + 1) % sides]
                c, d = rings[i + 1][(k + 1) % sides], rings[i + 1][k]
                if radii[i + 1] <= 1e-5:
                    fs.append(bm.faces.new((a, b, d)))
                else:
                    fs.append(bm.faces.new((a, b, c, d)))
            seg_faces.append(fs); faces += fs
        if cap:
            if radii[0] > 1e-5: faces.append(bm.faces.new(list(reversed(rings[0])))); seg_faces[0].append(faces[-1])
            if radii[-1] > 1e-5: faces.append(bm.faces.new(rings[-1])); seg_faces[-1].append(faces[-1])
        if mats:
            for fs, mm in zip(seg_faces, mats): self._faces(fs, mm, smooth, bone)
        else:
            self._faces(faces, m, smooth, bone)
        return faces

    def box(self, center, size, m, rot=None, bevel=0.3, bone=None, smooth=False, segments=1):
        bm = self.bm
        geom = bmesh.ops.create_cube(bm, size=1.0)['verts']
        mat = Matrix.Translation(center) @ (rot.to_matrix().to_4x4() if rot else Matrix()) @ Matrix.Diagonal((*size, 1))
        bmesh.ops.transform(bm, matrix=mat, verts=geom)
        faces = list({f for v in geom for f in v.link_faces})
        if bevel > 0:
            edges = list({e for f in faces for e in f.edges})
            res = bmesh.ops.bevel(bm, geom=edges, offset=bevel * min(size) * 0.5, segments=segments, profile=0.5,
                                  affect='EDGES')
            faces = list({f for v in geom if v.is_valid for f in v.link_faces} | set(res['faces']))
            faces = [f for f in faces if f.is_valid]
        self._faces(faces, m, smooth, bone)
        return faces

    def ellipsoid(self, center, radii, m, segs=10, rings=6, bone=None, zmin=-1.0, rot=None, smooth=True):
        """كرة مضغوطة (قبة لو zmin=0)."""
        bm = self.bm
        verts_r = []
        top = bm.verts.new(Vector((0, 0, 1)))
        lats = [math.pi / 2 - (math.pi * (i + 1) / rings) for i in range(rings - 1)]
        lats = [a for a in lats if math.sin(a) >= zmin - 1e-6]
        for a in lats:
            ring = [bm.verts.new(Vector((math.cos(a) * math.cos(2 * math.pi * k / segs),
                                         math.cos(a) * math.sin(2 * math.pi * k / segs), math.sin(a)))) for k in range(segs)]
            verts_r.append(ring)
        faces = []
        for k in range(segs):
            faces.append(bm.faces.new((top, verts_r[0][k], verts_r[0][(k + 1) % segs])))
        for i in range(len(verts_r) - 1):
            for k in range(segs):
                a, b = verts_r[i][k], verts_r[i][(k + 1) % segs]
                faces.append(bm.faces.new((a, verts_r[i + 1][k], verts_r[i + 1][(k + 1) % segs], b)))
        if zmin <= -1.0 + 1e-6:
            bot = bm.verts.new(Vector((0, 0, -1)))
            for k in range(segs):
                faces.append(bm.faces.new((bot, verts_r[-1][(k + 1) % segs], verts_r[-1][k])))
        else:
            faces.append(bm.faces.new(list(reversed(verts_r[-1]))))
        allv = {v for f in faces for v in f.verts}
        mat = Matrix.Translation(center) @ (rot.to_matrix().to_4x4() if rot else Matrix()) @ Matrix.Diagonal((*radii, 1))
        bmesh.ops.transform(bm, matrix=mat, verts=list(allv))
        self._faces(faces, m, smooth, bone)
        return faces

    def shard(self, base, tip, r, m, sides=5, bone=None, back=0.18, mid=0.32, twist=0.0):
        """بلورة جليد مدببة بأوجه مسطحة (مثل شعر سليت)."""
        axis = tip - base
        L = axis.length; t = axis.normalized()
        u = Vector((0, 0, 1)) - t * t.z
        if u.length < 1e-3: u = Vector((1, 0, 0)) - t * t.x
        u.normalize(); w = t.cross(u)
        bm = self.bm
        p0 = bm.verts.new(base - t * L * back)
        ring = []
        for k in range(sides):
            a = 2 * math.pi * k / sides + twist
            rr = r * (1.0 if k % 2 == 0 else 0.72)
            ring.append(bm.verts.new(base + t * L * mid + (u * math.cos(a) + w * math.sin(a)) * rr))
        p1 = bm.verts.new(tip)
        faces = []
        for k in range(sides):
            a, b = ring[k], ring[(k + 1) % sides]
            faces.append(bm.faces.new((p0, b, a)))
            faces.append(bm.faces.new((a, b, p1)))
        self._faces(faces, m, False, bone)
        return faces

    def ring(self, center, rx, ry, tube, m, segs=14, sides=5, axis='z', bone=None, height=None, smooth=True,
             tilt=None):
        """حلقة/حزام حول الخصر أو الرأس. height: لو موجود = شريط بارتفاع (مقطع مستطيل) بدل أنبوب."""
        bm = self.bm
        rot = tilt.to_matrix() if tilt else Matrix.Identity(3)
        rings = []
        prof = []
        if height:
            prof = [(-tube * 0.5, -height * 0.5), (tube * 0.5, -height * 0.5), (tube * 0.5, height * 0.5), (-tube * 0.5, height * 0.5)]
        else:
            prof = [(math.cos(2 * math.pi * k / sides) * tube, math.sin(2 * math.pi * k / sides) * tube) for k in range(sides)]
        for i in range(segs):
            a = 2 * math.pi * i / segs
            radial = Vector((math.cos(a), math.sin(a), 0))
            base = Vector((math.cos(a) * rx, math.sin(a) * ry, 0))
            ring = []
            for (dr, dz) in prof:
                p = base + radial * dr + Vector((0, 0, dz))
                if axis == 'x': p = Vector((p.z, p.x, p.y))
                ring.append(bm.verts.new(center + rot @ p))
            rings.append(ring)
        faces = []
        k = len(prof)
        for i in range(segs):
            r0, r1 = rings[i], rings[(i + 1) % segs]
            for j in range(k):
                faces.append(bm.faces.new((r0[j], r0[(j + 1) % k], r1[(j + 1) % k], r1[j])))
        self._faces(faces, m, smooth, bone)
        return faces

    def build(self, name, skin=None, bones=None):
        """يحول الـbmesh لقطعة مربوطة بالهيكل. skin: 'rigid' (من طبقة bone)، 'transfer' (من الجسم)، أو دالة."""
        me = bpy.data.meshes.new(name)
        bmesh.ops.recalc_face_normals(self.bm, faces=list(self.bm.faces))
        lay = self.bm.verts.layers.int.get('bone')
        vb = [v[lay] if lay is not None else 0 for v in self.bm.verts]
        self.bm.to_mesh(me); self.bm.free()
        o = bpy.data.objects.new(name, me)
        SCN.collection.objects.link(o)
        for n in self.mats: me.materials.append(material(n))
        o.parent = rig
        mod = o.modifiers.new('Armature', 'ARMATURE'); mod.object = rig
        if callable(skin):
            set_weights(o, skin)
        elif skin == 'transfer':
            transfer_weights(o, allow=bones)
        else:
            for i, b in enumerate(vb):
                bone = Builder._bones[b - 1] if b > 0 else (skin if isinstance(skin, str) else 'Chest')
                g = o.vertex_groups.get(bone) or o.vertex_groups.new(name=bone)
                g.add([i], 1.0, 'REPLACE')
        sharpen(o)
        return o

def sharpen(o, angle=48):
    """حواف حادة للزوايا الكبيرة (الشكل منخفض المضلعات يبان مقصود ونظيف)."""
    bm = bmesh.new(); bm.from_mesh(o.data)
    lim = math.radians(angle)
    for e in bm.edges:
        if len(e.link_faces) == 2 and e.calc_face_angle(0) > lim: e.smooth = False
    bm.to_mesh(o.data); bm.free()

# ── أوزان من الجسم: أقرب سطح في مصدر الأوزان (القميص + الشورت + الحذاء + الرأس) ──
_WS = None
def weight_source():
    global _WS
    if _WS: return _WS
    verts, polys, weights = [], [], []
    for name in ('Shirt', 'Shorts', 'Boots', 'Head_Casual'):
        o = STOCK[name]; me = o.data
        names = {g.index: g.name for g in o.vertex_groups}
        off = len(verts)
        for v in me.vertices:
            verts.append(v.co.copy())
            weights.append({names[g.group]: g.weight for g in v.groups if g.weight > 1e-4})
        for p in me.polygons: polys.append([off + i for i in p.vertices])
    _WS = (BVHTree.FromPolygons(verts, polys), verts, polys, weights)
    return _WS

FINGERS = ('Index', 'Middle', 'Ring', 'Pinky', 'Thumb')

def transfer_weights(o, allow=None, deny_fingers=True):
    tree, verts, polys, weights = weight_source()
    me = o.data
    for v in me.vertices:
        loc, nrm, fi, dist = tree.find_nearest(v.co)
        acc = {}
        if fi is None: continue
        tot = 0
        for vi in polys[fi]:
            d = (verts[vi] - loc).length + 1e-4
            k = 1.0 / d; tot += k
            for b, w in weights[vi].items():
                if deny_fingers and b.startswith(FINGERS): b = 'Wrist.' + b[-1]
                if allow and b not in allow: continue
                acc[b] = acc.get(b, 0) + w * k
        top = sorted(acc.items(), key=lambda x: -x[1])[:4]
        s = sum(w for _, w in top)
        if s <= 0: continue
        for b, w in top:
            g = o.vertex_groups.get(b) or o.vertex_groups.new(name=b)
            g.add([v.index], w / s, 'REPLACE')

def arm_weights(co):
    """أوزان ثابتة للقطع على الذراع (كفوف، لفايف، أساور، كفة الكم) والياقة: عظمة وحدة حسب المكان، وخلط قصير عند الرسغ.
    (الأوزان المنقولة من القميص كانت تجيب عظمة الزند للكف وتلويه.)"""
    ax = abs(co.x); s = 'L' if co.x > 0 else 'R'
    if ax < 0.13: return {'Chest': 1.0}
    if ax < 0.334: return {'UpperArm.' + s: 1.0}
    k = smoothstep(0.56, 0.6, ax)
    return {'LowerArm.' + s: 1.0 - k + 1e-4, 'Wrist.' + s: k + 1e-4}

def shin_weights(co):
    """البوت الطويل وواقي الساق: مع الساق، وتحت يميل شوي مع القدم. حركات Quaternius تلف عظمة الساق على نفسها
    (الركلة: الساق ملفوفة 75° والقدم قدام)، فالواقي كان يطلع على جنب الساق؛ نص وزن القدم تحت يرجعه للقدام."""
    s = 'L' if co.x > 0 else 'R'
    k = 0.45 * (1 - smoothstep(0.15, 0.45, co.z))
    return {'LowerLeg.' + s: 1 - k, 'Foot.' + s: k + 1e-4}

def knee_weights(co):
    """واقي الركبة على المفصل: نفس خلط الفخذ والساق اللي في جلد الركبة، فيلصق فيها وهي منثنية."""
    s = 'L' if co.x > 0 else 'R'
    return {'UpperLeg.' + s: 0.28, 'LowerLeg.' + s: 0.72}   # نفس أوزان جلد الركبة تحته

def set_weights(o, fn):
    """fn(co) -> {bone: weight}"""
    for g in list(o.vertex_groups): o.vertex_groups.remove(g)
    for v in o.data.vertices:
        ws = fn(v.co)
        s = sum(ws.values())
        for b, w in ws.items():
            g = o.vertex_groups.get(b) or o.vertex_groups.new(name=b)
            g.add([v.index], w / s, 'REPLACE')

# ── الرأس: نفس تشكيل CharacterModelImport.ShapeHead للرؤوس الأصلية (وجه أعرض شوي)، مطبوخ هنا ──
def shape_head(o, style):
    def f(co, n):
        z = co.z
        if z <= 1.54: return Vector()
        face = smoothstep(1.54, 1.65, z)
        crown = smoothstep(1.735, 1.88, z)
        width = 0.17 - 0.07 * crown if style == 'Head_Beard' else 0.085 if style == 'Head_Mohawk' else 0.11
        q = -co.y
        nx = co.x * (1 + width * face)
        q2 = q + (q - 0.047) * 0.075 * face
        nz = z + (z - 1.54) * 0.065 * face
        if style == 'Head_Casual': q2 -= 0.031 * crown
        if style == 'Head_Mohawk': q2 -= 0.046 * crown
        return Vector((nx, -q2, nz)) - co
    displace(o, f)

HEAD_GROW = 1.1   # رسومات علي رؤوسها أكبر شوي من لاعبنا: الرأس الخاص أكبر 10% من فوق الرقبة
HEAD_PIVOT = Vector((0, -0.045, 1.56))

def head(char_id, base, drop=None):
    """رأس خاص من رأس أصلي: نفس التشكيل + أكبر شوي. drop(center, normal, mat) يشيل وجوه (لحية، شعر)."""
    o = copy_part(base, 'Head_' + char_id.capitalize())
    if drop: delete_faces(o, drop)
    shape_head(o, base)
    def grow(co, n):
        k = smoothstep(1.50, 1.57, co.z)
        return (co - HEAD_PIVOT) * (HEAD_GROW - 1) * k
    displace(o, grow)
    return o

def head_box(o, zmin=1.6):
    pts = [v.co for v in o.data.vertices if v.co.z > zmin]
    return Vector([min(p[i] for p in pts) for i in range(3)]), Vector([max(p[i] for p in pts) for i in range(3)])

def head_ring(o, z, tol=0.01):
    """مقطع الرأس عند ارتفاع z: (المركز، نص العرض، نص العمق)."""
    lo, hi = section(o, z, tol=tol)
    return Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, z)), (hi.x - lo.x) / 2, (hi.y - lo.y) / 2

HEAD_TOP = 1.86

# ───────────────────────── قياسات الجسم ─────────────────────────
SHIRT, SHORTS, BOOTS = STOCK['Shirt'], STOCK['Shorts'], STOCK['Boots']

KNEE, ANKLE, HIP = 0.533, 0.101, 0.964

def leg_axis(z, side):
    """مركز الساق على خط العظام (الورك ← الركبة ← الكاحل) عند ارتفاع z."""
    if z >= KNEE:
        t = (z - KNEE) / (HIP - KNEE); y = -0.087 + (-0.045 + 0.087) * t
    else:
        t = (z - ANKLE) / (KNEE - ANKLE); y = -0.066 + (-0.087 + 0.066) * t
    return Vector((0.121 * side, y, z))

def leg_section(z, side, mats=None):
    """(المركز، نص العرض، نص العمق) للساق عند z: المركز من العظام، والحجم من نقاط الشورت/الحذاء القريبة من الخط
    (أصابع الحذاء والساق الثانية برا الحساب، كانت تلوي الأنابيب)."""
    c = leg_axis(z, side)
    rx, ylo, yhi = 0.0, 1.0, -1.0
    for tol in (0.015, 0.03, 0.05):
        for o in (SHORTS, BOOTS):
            for v in o.data.vertices:
                p = v.co
                if abs(p.z - z) > tol: continue
                d = p - c
                if abs(d.x) > 0.11 or abs(d.y) > 0.11: continue
                rx = max(rx, abs(d.x)); ylo = min(ylo, p.y); yhi = max(yhi, p.y)
        if rx > 0: break
    if rx <= 0: return c, 0.05, 0.05
    # x من العظم، والعمق من الجلد نفسه (الساق مو في نص العظم من قدام لورا)
    return Vector((c.x, (ylo + yhi) / 2, z)), max(rx, 0.03), max((yhi - ylo) / 2, 0.03)

def arm_section(x, side):
    for tol in (0.012, 0.025, 0.05):
        r = section(SHIRT, abs(x) * side, None, axis=0, tol=tol)
        if r: break
    lo, hi = r
    c = (lo + hi) * 0.5
    return Vector((abs(x) * side, c.y, c.z)), (hi.y - lo.y) * 0.5, (hi.z - lo.z) * 0.5

def limb_tube(b, kind, a, bb, side, m, pad=0.012, sides=10, bone=None, scale_end=1.0, flat=1.0):
    """أنبوب حول الذراع (kind='arm'، من x=a لـ bb) أو الساق (kind='leg'، من z=a لـ bb)."""
    pts, radii_u, radii_w = [], [], []
    steps = 3
    for i in range(steps + 1):
        t = i / steps
        v = a + (bb - a) * t
        if kind == 'arm':
            c, ry, rz = arm_section(v, side)
            pts.append(c); radii_u.append(rz + pad); radii_w.append(ry + pad)
        else:
            c, rx, ry = leg_section(v, side)
            pts.append(c); radii_u.append(ry + pad); radii_w.append(rx + pad)
    # الأنبوب البيضاوي: نص قطر "up" و"w" مختلفين → نقرب بنص قطر واحد ونسبة flat
    rs = [(u + w) * 0.5 * (1 + (scale_end - 1) * i / steps) for i, (u, w) in enumerate(zip(radii_u, radii_w))]
    up = Vector((0, 0, 1)) if kind == 'arm' else Vector((0, -1, 0))
    fl = sum(u / max(1e-4, w) for u, w in zip(radii_u, radii_w)) / len(rs) * flat
    return b.sweep(pts, rs, m, sides=sides, up=up, flat=fl, bone=bone)

# ───────────────────────── قطع مشتركة ─────────────────────────
STRAP = 0.132   # عرض كتف التانك توب (من الوسط)

def body_copy(cid, sleeves='short', bulk=0.0, chest=0.0, slim=0.0, recol=None, hands=True, puff=None, cuts=()):
    """نسخة القميص (الجذع + الذراعين + الكفين). sleeves: 'none' (بدون أكمام)، 'short'، 'long' (مادة الأكمام في recol)."""
    o = copy_part('Shirt', f'Acc_{cid}_Shirt')
    planes = list(cuts)
    if sleeves == 'none': planes += xcut(STRAP) + zcut(1.33)
    if planes: cut(o, planes)
    def rc(c, n, m):
        ax = abs(c.x)
        if sleeves == 'none' and m == 'Shirt' and (ax > 0.172 or (ax > STRAP and c.z > 1.33)): return 'Skin'
        if recol: return recol(c, n, m)
        return None
    recolor(o, rc)
    if not hands:
        delete_faces(o, lambda c, n, m: abs(c.x) > 0.6)
    if puff:
        mats, fn = puff
        displace(o, lambda co, n: n * fn(co), mats=mats)
    if bulk or chest or slim:
        def f(co, n):
            ax = abs(co.x)
            arm = smoothstep(0.14, 0.24, ax) * (1 - smoothstep(0.52, 0.6, ax))
            torso = 1 - smoothstep(0.12, 0.2, ax)
            sh = smoothstep(0.08, 0.2, ax) * (1 - smoothstep(0.26, 0.34, ax)) * smoothstep(1.3, 1.42, co.z)
            pec = torso * smoothstep(1.2, 1.32, co.z) * (1 - smoothstep(1.46, 1.52, co.z)) * smoothstep(0.0, 0.05, -co.y + 0.02)
            # عضلة الذراع: أنفخ في النص (عضلة) أكثر من المفاصل
            bicep = arm * (0.6 + 0.4 * math.sin(math.pi * max(0, min(1, (ax - 0.17) / 0.17)))) if ax < 0.34 else arm * (0.75 + 0.25 * math.sin(math.pi * max(0, min(1, (ax - 0.34) / 0.22))))
            amt = bulk * (bicep + 0.55 * sh + 0.45 * torso * smoothstep(1.1, 1.3, co.z)) + chest * pec - slim * (arm * 0.6 + torso * 0.5 * (1 - smoothstep(1.25, 1.4, co.z)))
            return n * amt
        displace(o, f)
    return o

LEG_STRIPE = 0.168   # الخط الجانبي على البنطلون: الوجوه أبعد من كذا عن الوسط (الساق برا)

def legs_copy(cid, recol=None, baggy=0.0, bulk=0.0, knee_cuff=None, cuts=()):
    o = copy_part('Shorts', f'Acc_{cid}_Shorts')
    if cuts: cut(o, cuts)
    if recol: recolor(o, recol)
    if baggy or bulk:
        def f(co, n):
            z = co.z
            amt = bulk * (smoothstep(0.2, 0.5, z) * 0.6 + 0.4)
            if baggy:
                # البنطلون الواسع: منفوخ من الورك للركبة، ومجموع تحت الركبة عند الحافة
                top = smoothstep(0.95, 0.85, z) if z > 0.85 else 1.0
                bag = baggy * top * (smoothstep(knee_cuff - 0.02, knee_cuff + 0.06, z) if knee_cuff else 1.0)
                bag *= 1.0 + 0.35 * math.exp(-((z - (knee_cuff or 0.4) - 0.14) / 0.07) ** 2)
                amt += bag
            return Vector((n.x, n.y, n.z * 0.3)) * amt
        displace(o, f)
    return o

def boots_copy(cid, base, trim):
    o = copy_part('Boots', f'Acc_{cid}_Boots')
    recolor(o, lambda c, n, m: base if m == 'Boots' else trim)
    return o

# ───────────────────────── الشخصيات ─────────────────────────
BUILT = {}

def finish(cid, parts):
    BUILT[cid] = [p.name for p in parts]

LEG_BONE = {1: 'LowerLeg.L', -1: 'LowerLeg.R'}
THIGH_BONE = {1: 'UpperLeg.L', -1: 'UpperLeg.R'}
WRIST_BONE = {1: 'Wrist.L', -1: 'Wrist.R'}

def shin_guards(b, m, strap=None, z0=0.20, z1=0.45, depth=0.03):
    for side in (1, -1):
        c, rx, ry = leg_section((z0 + z1) / 2, side)
        front = c.y - ry
        b.box(Vector((c.x, front - depth * 0.15, (z0 + z1) / 2)), (rx * 2 + 0.01, depth + 0.02, z1 - z0), m,
              bevel=0.6, bone=LEG_BONE[side], segments=2, smooth=True)
        if strap:   # حافة غامقة فوق الواقي (الحلقات حول الساق كانت تطلع مثل الأطواق)
            b.box(Vector((c.x, front - depth * 0.15 - 0.004, z1 - 0.012)), (rx * 2 + 0.016, depth + 0.026, 0.026), strap,
                  bevel=0.5, bone=LEG_BONE[side], smooth=True)

def knee_pads(b, m, size=(0.11, 0.05, 0.1)):
    for side in (1, -1):
        c, rx, ry = leg_section(0.535, side)
        b.box(Vector((c.x, c.y - ry - 0.012, 0.53)), size, m, bevel=0.7, bone=LEG_BONE[side], segments=2, smooth=True)

def boot_shaft(b, m, z1=0.40, pad=0.018, cuff=None):
    for side in (1, -1):
        limb_tube(b, 'leg', 0.13, z1, side, m, pad=pad, sides=10, scale_end=1.08)
        if cuff:
            c, rx, ry = leg_section(z1, side)
            b.ring(c, rx + pad + 0.012, ry + pad + 0.012, 0.018, cuff, segs=12, height=0.04)

def hockey_gloves(b, glove, cuff, cuff_dark=None):
    for side in (1, -1):
        c, ry, rz = arm_section(0.66, side)
        bone = WRIST_BONE[side]
        b.box(c + Vector((0.015 * side, -0.004, 0.0)), (0.18, 0.14, 0.15), glove, bevel=0.55, bone=bone, segments=2, smooth=True)
        # الإبهام والأصابع المحشوة
        b.box(c + Vector((-0.01 * side, -0.08, -0.01)), (0.08, 0.055, 0.07), glove, bevel=0.6, bone=bone, segments=1, smooth=True)
        for k in range(3):
            b.box(c + Vector((0.09 * side, -0.004, 0.045 - 0.045 * k)), (0.03, 0.145, 0.04), cuff_dark or cuff, bevel=0.6,
                  bone=bone, segments=1, smooth=True)
        cc, ry2, rz2 = arm_section(0.565, side)
        b.box(cc + Vector((0.005 * side, 0, 0)), (0.09, ry2 * 2 + 0.085, rz2 * 2 + 0.085), cuff, bevel=0.5, bone=bone, segments=2, smooth=True)

def kindle():
    cid = 'kindle'
    h = head(cid, 'Head_Casual')
    lo, hi = head_box(h, 1.62)
    center = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2 + 0.01, hi.z - 0.075))
    rx, ry, rz = (hi.x - lo.x) / 2, (hi.y - lo.y) / 2, 0.08
    import random
    rnd = random.Random(7)
    b = Builder()
    locks = []
    for ring_i, (elev, count, length) in enumerate(((62, 4, 0.15), (32, 7, 0.19), (4, 7, 0.2), (-24, 5, 0.18))):
        for k in range(count):
            az = 2 * math.pi * (k + 0.5 * (ring_i % 2)) / count + rnd.uniform(-0.12, 0.12) + 0.4
            d = Vector((math.cos(az) * math.cos(math.radians(elev)), math.sin(az) * math.cos(math.radians(elev)), math.sin(math.radians(elev))))
            if -d.y > 0.5 and elev < 55: continue   # الوجه مكشوف
            locks.append((d, length * rnd.uniform(0.88, 1.12)))
    for d, L in locks:
        root = center + Vector((d.x * rx * 0.85, d.y * ry * 0.85, d.z * rz))
        out = Vector((d.x, d.y, 0)).normalized()
        # تطلع لبرا، تنزل شوي بثقلها، والطرف الناري يلتف لفوق (مثل الرسمة)
        p1 = root + d * L * 0.35 + Vector((0, 0, 0.012))
        b0 = root + d * L * 0.55 + out * 0.012
        b1 = root + d * L * 0.62 + out * 0.018 - Vector((0, 0, 0.006))
        p3 = root + d * L * 0.8 + out * 0.045 - Vector((0, 0, 0.045 * (1 - max(0, d.z))))
        tip = p3 + out * 0.04 + Vector((0, 0, 0.06))
        b.sweep([root, p1, b0, b1, p3, tip], [0.027, 0.026, 0.029, 0.029, 0.023, 0.0], 'Hair', sides=6,
                mats=['Hair', 'Hair', 'FxGold', 'Hair', 'FxGlowFlame'], bone='Head')
    # ربطة حمرا لذيل الشعر من ورا
    b.ring(center + Vector((0, ry * 0.75, 0.02)), 0.035, 0.03, 0.012, 'FxRed', segs=8, sides=4, bone='Head',
           tilt=Euler((math.radians(70), 0, 0)).to_quaternion())
    dreads = b.build('Acc_kindle_Dreads', skin='Head')
    body = body_copy(cid, sleeves='none', cuts=zcut(1.2), recol=lambda c, n, m: ('Shorts' if m == 'Shirt' and c.z < 1.2 else None))
    knee = 0.40
    def pants(c, n, m):
        if c.z > knee:
            if c.z < 0.96 and abs(c.x) > LEG_STRIPE: return 'FxRed'
            return 'Shorts'
        return 'FxWhite' if c.z < 0.215 else 'Skin'
    legs = legs_copy(cid, baggy=0.035, knee_cuff=knee, recol=pants, cuts=xcut(LEG_STRIPE) + zcut(knee) + zcut(0.215) + zcut(0.96))
    b = Builder()
    for side in (1, -1):
        c, rx, ry = leg_section(knee + 0.01, side)
        b.ring(c, rx + 0.032, ry + 0.032, 0.022, 'Shorts', segs=12, height=0.04, bone=LEG_BONE[side])
    cuffs = b.build('Acc_kindle_Cuffs', skin='rigid')
    b = Builder()
    lo, hi = section(SHORTS, 1.0, tol=0.02)
    cy = (lo.y + hi.y) / 2
    for zz in (1.0, 0.972):
        b.ring(Vector((0, cy, zz)), (hi.x - lo.x) / 2 + 0.014, (hi.y - lo.y) / 2 + 0.016, 0.015, 'FxRope', segs=16, sides=5, bone='Hips')
    x0, y0 = 0.11, lo.y - 0.006
    pts = [Vector((x0, y0, 0.975)), Vector((x0 + 0.02, y0 - 0.012, 0.88)), Vector((x0 + 0.03, y0 - 0.008, 0.78)), Vector((x0 + 0.035, y0, 0.70))]
    b.sweep(pts, [0.013, 0.012, 0.012, 0.014], 'FxRope', sides=5, bone='Hips')
    b.ellipsoid(pts[-1] + Vector((0, 0, -0.03)), (0.022, 0.022, 0.04), 'FxRope', segs=6, rings=4, bone='Hips')
    rope = b.build('Acc_kindle_Rope', skin='rigid')
    b = Builder()
    for side in (1, -1):
        limb_tube(b, 'arm', 0.50, 0.585, side, 'FxCream', pad=0.009, sides=8)
    wraps = b.build('Acc_kindle_Wraps', skin=arm_weights)
    b = Builder()
    for side in (1, -1):
        c, ry, rz = arm_section(0.64, side)
        b.box(c, (0.075, ry * 2 + 0.02, rz * 2 + 0.018), 'FxCream', bevel=0.5, bone=WRIST_BONE[side], segments=2, smooth=True)
    hand = b.build('Acc_kindle_HandWraps', skin='rigid')
    boots = boots_copy(cid, 'FxRed', 'FxGold')
    finish(cid, [h, dreads, body, legs, cuffs, rope, wraps, hand, boots])

def flint():
    cid = 'flint'
    h = head(cid, 'Head_Casual')
    lo, hi = head_box(h, 1.62)
    center = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2 + 0.015, hi.z - 0.06))
    rx, ry = (hi.x - lo.x) / 2, (hi.y - lo.y) / 2
    b = Builder()
    import random
    rnd = random.Random(10)
    spikes = []
    for elev, count in ((80, 3), (50, 7), (20, 8), (-10, 5)):
        for k in range(count):
            az = 2 * math.pi * k / count + rnd.uniform(-0.2, 0.2)
            d = Vector((math.cos(az) * math.cos(math.radians(elev)), math.sin(az) * math.cos(math.radians(elev)), math.sin(math.radians(elev))))
            if -d.y > 0.45 and elev < 45: continue
            spikes.append(d)
    for d in spikes:
        root = center + Vector((d.x * rx * 0.8, d.y * ry * 0.8, d.z * 0.06))
        aim = (d + Vector((0, 0.35, 0.55))).normalized()   # الشعر منكوش لفوق ولورا
        L = rnd.uniform(0.1, 0.15)
        tip = root + aim * L
        mid = root + aim * L * 0.6 + Vector((0, 0, 0.01))
        b.sweep([root, mid, tip], [0.034, 0.022, 0.0], 'Hair', sides=5, mats=['Hair', 'FxGlowFlame'] if rnd.random() < 0.45 else None, bone='Head', smooth=False)
    hair = b.build('Acc_flint_Spikes', skin='Head')
    # عصابة حمرا على الجبهة، عقدة وطرفين ورا
    b = Builder()
    zb = 1.775
    c, hx, hy = head_ring(h, zb)
    b.ring(c, hx + 0.008, hy + 0.008, 0.016, 'FxRed', segs=16, height=0.038, bone='Head',
           tilt=Euler((math.radians(-8), 0, 0)).to_quaternion())
    knot = c + Vector((0, hy + 0.02, -0.006))
    b.box(knot, (0.04, 0.03, 0.035), 'FxRed', bevel=0.6, bone='Head', smooth=True)
    for s in (1, -1):
        b.sweep([knot, knot + Vector((0.025 * s, 0.05, -0.05)), knot + Vector((0.045 * s, 0.08, -0.12))], [0.016, 0.014, 0.01], 'FxRed', sides=4,
                flat=0.35, up=Vector((1, 0, 0)), bone='Head')
    band = b.build('Acc_flint_Headband', skin='Head')
    body = body_copy(cid, sleeves='none')
    b = Builder()
    for side in (1, -1):
        limb_tube(b, 'arm', 0.505, 0.555, side, 'FxBlack', pad=0.012, sides=10)
        limb_tube(b, 'arm', 0.522, 0.538, side, 'FxRed', pad=0.016, sides=10)
    bands = b.build('Acc_flint_Wristbands', skin=arm_weights)
    b = Builder()
    shin_guards(b, 'FxRed', strap='FxBlack', z0=0.22, z1=0.46)
    guards = b.build('Acc_flint_ShinGuards', skin=shin_weights)
    boots = boots_copy(cid, 'FxRed', 'FxGold')
    finish(cid, [h, hair, band, body, bands, guards, boots])

def magmo():
    cid = 'magmo'
    h = head(cid, 'Head_Hoodie')
    eyes = [p.center.copy() for p in h.data.polygons if h.data.materials[p.material_index].name == 'Eye']
    def mask(c, n, m):
        if m == 'Eye': return None
        if m == 'Eyebrows': return 'FxBlack'
        if m == 'Skin' and c.z < 1.675 and c.y < -0.06: return None          # الفم والذقن مكشوفة
        if m == 'Skin' and c.z < 1.6: return None                           # الرقبة
        near_eye = min((c - e).length for e in eyes)
        if near_eye < 0.034 and c.y < -0.08: return 'FxGold'
        if abs(c.x) < 0.022 and c.z > 1.74: return 'FxBlack'                 # خط وسط الماسك
        return 'FxMaskRed'
    recolor(h, mask)
    # ماسك أكبر شوي من الرأس (يغطي الشعر) - نفخ خفيف للمواد الحمرا
    displace(h, lambda co, n: n * 0.006, mats={'FxMaskRed', 'FxBlack'})
    body = body_copy(cid, sleeves='none', bulk=0.028, chest=0.025, cuts=xcut(0.085) + xcut(0.06) + zcut(1.27),
                     recol=lambda c, n, m: ('Skin' if m == 'Shirt' and c.z > 1.27 and abs(c.x) > 0.085 else
                                            'Shorts' if m == 'Shirt' and abs(c.x) > 0.06 and c.z <= 1.27 else None))
    def tights(c, n, m):
        if c.z < 0.16: return None
        return 'Shorts' if abs(c.x) > LEG_STRIPE - 0.008 or c.z > 0.97 else 'Shirt'
    legs = legs_copy(cid, bulk=0.014, recol=tights, cuts=xcut(LEG_STRIPE - 0.008) + zcut(0.97))
    # حزام البطولة: جلد عريض + لوح ذهب كبير قدام فيه كورة
    b = Builder()
    lo, hi = section(SHORTS, 1.02, tol=0.02)
    cy = (lo.y + hi.y) / 2
    rxw, ryw = (hi.x - lo.x) / 2 + 0.03, (hi.y - lo.y) / 2 + 0.03
    b.ring(Vector((0, cy, 1.05)), rxw, ryw, 0.03, 'FxLeather', segs=16, height=0.085, bone='Hips')
    front = cy - ryw - 0.012
    b.box(Vector((0, front, 1.05)), (0.17, 0.035, 0.12), 'FxGold', bevel=0.5, bone='Hips', segments=2)
    b.ellipsoid(Vector((0, front - 0.022, 1.05)), (0.038, 0.014, 0.038), 'FxWhite', segs=8, rings=5, bone='Hips')
    b.ring(Vector((0, front - 0.02, 1.05)), 0.045, 0.045, 0.008, 'FxGoldDark', segs=10, sides=4, bone='Hips', axis='x',
           tilt=Euler((0, 0, math.radians(90))).to_quaternion())
    for s in (1, -1):
        b.box(Vector((0.13 * s, front + 0.03, 1.05)), (0.05, 0.03, 0.07), 'FxGold', bevel=0.5, bone='Hips',
              rot=Euler((0, 0, math.radians(-28 * s))).to_quaternion())
    belt = b.build('Acc_magmo_Belt', skin='rigid')
    # الكاب: لوح سميك ورا الظهر من الكتوف لنص الساق، يتسع تحت. الوزن من الصدر للورك
    bm_b = Builder()
    bm = bm_b.bm
    cols, rows = 8, 7
    grid = []
    for r in range(rows):
        t = r / (rows - 1)
        z = 1.47 - t * 1.08
        half = 0.19 + t * 0.17
        row = []
        for k in range(cols):
            u = k / (cols - 1) * 2 - 1
            x = u * half
            y = 0.075 + t * 0.15 - (1 - u * u) * (0.035 + 0.03 * t) + 0.02 * math.sin(u * 7 + t * 3) * t
            row.append(bm.verts.new(Vector((x, y, z))))
        grid.append(row)
    faces = []
    for r in range(rows - 1):
        for k in range(cols - 1):
            faces.append(bm.faces.new((grid[r][k], grid[r + 1][k], grid[r + 1][k + 1], grid[r][k + 1])))
    res = bmesh.ops.solidify(bm, geom=faces, thickness=0.014)
    for f in bm.faces: f.material_index = bm_b.mat('FxRed'); f.smooth = True
    cape = bm_b.build('Acc_magmo_Cape', skin='Chest')
    set_weights(cape, lambda co: {'Chest': 0.35 + 0.65 * smoothstep(0.6, 1.4, co.z), 'Hips': 0.65 * (1 - smoothstep(0.6, 1.4, co.z)) + 1e-3})
    # ياقة الكاب + مشبك ذهب
    b = Builder()
    b.ring(Vector((0, -0.03, 1.47)), 0.15, 0.115, 0.03, 'FxRed', segs=14, sides=5, bone='Chest')
    b.box(Vector((0, -0.155, 1.45)), (0.06, 0.025, 0.05), 'FxGold', bevel=0.5, bone='Chest')
    collar = b.build('Acc_magmo_Collar', skin='rigid')
    # كفوف جلد بمسامير
    b = Builder()
    for side in (1, -1):
        limb_tube(b, 'arm', 0.47, 0.6, side, 'FxLeather', pad=0.032, sides=10, scale_end=1.12)
        for xx in (0.5, 0.575):
            c, ry, rz = arm_section(xx, side)
            for a in range(0, 360, 60):
                ar = math.radians(a)
                off = Vector((0, math.cos(ar) * (ry + 0.04), math.sin(ar) * (rz + 0.04)))
                b.ellipsoid(c + off, (0.014, 0.014, 0.014), 'FxMetal', segs=5, rings=3, bone='LowerArm.L' if side > 0 else 'LowerArm.R')
    cuffs = b.build('Acc_magmo_Cuffs', skin=arm_weights)
    b = Builder()
    knee_pads(b, 'FxBlack', size=(0.12, 0.055, 0.11))
    pads = b.build('Acc_magmo_KneePads', skin=knee_weights)
    # بوت جلد طويل برباط
    b = Builder()
    boot_shaft(b, 'FxLeather', z1=0.39, pad=0.02, cuff='FxLeatherDark')
    shaft = b.build('Acc_magmo_BootShaft', skin=shin_weights)
    b = Builder()
    for side in (1, -1):
        for zz in (0.18, 0.24, 0.30, 0.35):
            c, rx, ry = leg_section(zz, side)
            for s in (1, -1):
                b.box(Vector((c.x, c.y - ry - 0.022, zz)), (rx * 1.3, 0.008, 0.01), 'FxCream', bevel=0, bone=LEG_BONE[side],
                      rot=Euler((0, math.radians(28 * s), 0)).to_quaternion())
    laces = b.build('Acc_magmo_Laces', skin='rigid')
    boots = boots_copy(cid, 'FxLeather', 'FxLeatherDark')
    finish(cid, [h, body, legs, belt, cape, collar, cuffs, pads, shaft, laces, boots])

def sleet():
    cid = 'sleet'
    h = head(cid, 'Head_Neat')
    lo, hi = head_box(h, 1.62)
    b = Builder()
    for s in (1, -1):
        root = Vector((s * (hi.x - 0.005), (lo.y + hi.y) / 2 + 0.035, hi.z - 0.065))
        # ذيل بلوري كبير على كل جنب: مروحة بلورات لبرا ولفوق، وبعضها نازل (مثل الرسمة)
        fan = ((30, 0.30, 0.05), (55, 0.34, 0.055), (78, 0.28, 0.045), (10, 0.27, 0.048), (-15, 0.24, 0.045),
               (-38, 0.22, 0.04), (42, 0.22, 0.038), (-2, 0.2, 0.036))
        for k, (ang, L, r) in enumerate(fan):
            a = math.radians(ang)
            back = 0.12 + 0.12 * (k % 3)
            d = Vector((s * math.cos(a), back, math.sin(a))).normalized()
            b.shard(root + d * 0.015, root + d * L, r, 'FxGlowIce' if k % 3 == 1 else 'FxIce', sides=5, bone='Head', twist=k * 0.7)
        b.ring(root, 0.032, 0.032, 0.013, 'FxBlue', segs=8, sides=4, bone='Head', axis='x')
    tails = b.build('Acc_sleet_Pigtails', skin='Head')
    # نظارة ثلج على الجبهة
    b = Builder()
    zb = 1.80
    c, hx, hy = head_ring(h, zb)
    b.ring(c, hx + 0.008, hy + 0.008, 0.014, 'FxNavy', segs=16, height=0.03, bone='Head')
    fy = c.y - hy - 0.012
    b.box(Vector((0, fy + 0.006, zb + 0.004)), (0.15, 0.03, 0.058), 'FxWhite', bevel=0.6, bone='Head', segments=2, smooth=True)
    for s in (1, -1):
        b.box(Vector((0.037 * s, fy - 0.01, zb + 0.004)), (0.064, 0.016, 0.044), 'FxGlass', bevel=0.5, bone='Head', segments=2, smooth=True)
    goggles = b.build('Acc_sleet_Goggles', skin='Head')
    def jacket(c, n, m):
        ax = abs(c.x)
        if m == 'Skin' and 0.165 < ax < 0.46: return 'Shirt'           # أكمام لتحت الكوع
        if m == 'Shirt' and c.z < 1.19 and ax < 0.17: return 'FxNavy'   # جاكيت قصير: تحته قميص كحلي
        return None
    body = body_copy(cid, slim=0.014, recol=jacket, puff=({'Shirt'}, lambda co: 0.007), cuts=xcut(0.46) + zcut(1.19))
    b = Builder()
    for side in (1, -1):
        limb_tube(b, 'arm', 0.455, 0.475, side, 'FxBlue', pad=0.018, sides=10)            # كفة الكم
        limb_tube(b, 'arm', 0.535, 0.60, side, 'FxNavy', pad=0.008, sides=10)             # قفاز بدون أصابع
        limb_tube(b, 'arm', 0.515, 0.54, side, 'FxWhite', pad=0.014, sides=10)
    # ياقة عالية
    b.ring(Vector((0, -0.035, 1.505)), 0.085, 0.075, 0.016, 'FxWhite', segs=14, height=0.06, bone='Chest')
    trims = b.build('Acc_sleet_Trims', skin=arm_weights)
    legs = legs_copy(cid, recol=lambda c, n, m: ('FxNavy' if m in ('Skin', 'Socks') else None))
    b = Builder()
    knee_pads(b, 'FxWhite', size=(0.1, 0.045, 0.09))
    pads = b.build('Acc_sleet_KneePads', skin=knee_weights)
    b = Builder()
    boot_shaft(b, 'FxWhite', z1=0.41, pad=0.02, cuff='FxBlue')
    shaft = b.build('Acc_sleet_BootShaft', skin=shin_weights)
    boots = boots_copy(cid, 'FxWhite', 'FxBlue')
    finish(cid, [h, tails, goggles, body, trims, legs, pads, shaft, boots])

def tundra():
    cid = 'tundra'
    # اللحية تنشال (بس شنب كبير)
    h = head(cid, 'Head_Beard', drop=lambda c, n, m: m == 'Hair' and c.z < 1.67 and c.y < 0.0)
    lo, hi = head_box(h, 1.62)
    b = Builder()
    nose = Vector((0, lo.y - 0.004, 1.672))
    for s in (1, -1):
        pts = [nose + Vector((0.004 * s, 0, 0)), nose + Vector((0.04 * s, 0.006, -0.012)), nose + Vector((0.075 * s, 0.02, -0.04)),
               nose + Vector((0.088 * s, 0.03, -0.075))]
        b.sweep(pts, [0.02, 0.024, 0.017, 0.0], 'Hair', sides=6, flat=0.8, bone='Head')
    tash = b.build('Acc_tundra_Moustache', skin='Head')
    # أوشانكا: قبة كحلية + فرو + طرف أمامي مرفوع + أذان متدلية
    b = Builder()
    c, hx, hy = head_ring(h, 1.78)
    top = hi.z
    b.ellipsoid(Vector((c.x, c.y + 0.01, 1.775)), (hx + 0.03, hy + 0.03, top - 1.775 + 0.075), 'FxNavy', segs=12, rings=6, zmin=0.0, bone='Head')
    # حافة فرو عريضة (شريط)، والطرف الأمامي مرفوع فرو فوق الجبهة
    b.ring(Vector((c.x, c.y + 0.01, 1.79)), hx + 0.032, hy + 0.032, 0.04, 'FxFur', segs=16, height=0.065, bone='Head')
    b.ellipsoid(Vector((0, c.y - hy - 0.03, 1.84)), (hx + 0.02, 0.03, 0.05), 'FxFur', segs=10, rings=5, bone='Head',
                rot=Euler((math.radians(-14), 0, 0)).to_quaternion())
    for s in (1, -1):
        # الأذان: فرو من جوا (يبان من قدام) وكحلي من برا، لاصقة بالخد ونازلة لتحت الأذن
        b.box(Vector((s * (hx + 0.016), c.y + 0.012, 1.69)), (0.045, 0.16, 0.2), 'FxFur', bevel=0.7, bone='Head', segments=2, smooth=True)
        b.box(Vector((s * (hx + 0.04), c.y + 0.018, 1.70)), (0.03, 0.15, 0.19), 'FxNavy', bevel=0.7, bone='Head', segments=2, smooth=True)
    hat = b.build('Acc_tundra_Ushanka', skin='Head')
    body = body_copy(cid, sleeves='none', bulk=0.035, chest=0.025, hands=False)
    b = Builder()
    hockey_gloves(b, 'FxWhite', 'FxGrey', 'FxGrey')
    gloves = b.build('Acc_tundra_Gloves', skin='rigid')
    legs = legs_copy(cid, bulk=0.014)
    b = Builder()
    knee_pads(b, 'FxNavy', size=(0.12, 0.055, 0.1))
    pads = b.build('Acc_tundra_KneePads', skin=knee_weights)
    b = Builder()
    shin_guards(b, 'FxGrey', strap='FxNavy', z0=0.2, z1=0.45, depth=0.035)
    guards = b.build('Acc_tundra_ShinGuards', skin=shin_weights)
    boots = boots_copy(cid, 'FxNavy', 'FxWhite')
    finish(cid, [h, tash, hat, body, gloves, legs, pads, guards, boots])

def rime():
    cid = 'rime'
    h = head(cid, 'Head_Casual')
    lo, hi = head_box(h, 1.62)
    b = Builder()
    c, hx, hy = head_ring(h, 1.76)
    b.ellipsoid(Vector((c.x, c.y + 0.005, 1.755)), (hx + 0.02, hy + 0.02, hi.z - 1.755 + 0.06), 'FxNavy', segs=12, rings=6, zmin=0.0, bone='Head')
    b.ring(Vector((c.x, c.y + 0.005, 1.77)), hx + 0.024, hy + 0.024, 0.02, 'FxNavy', segs=14, height=0.05, bone='Head')
    b.ring(Vector((c.x, c.y + 0.005, 1.80)), hx + 0.02, hy + 0.02, 0.012, 'FxBlue', segs=14, height=0.018, bone='Head')
    b.ellipsoid(Vector((c.x, c.y + 0.01, hi.z + 0.075)), (0.05, 0.05, 0.045), 'FxWhite', segs=8, rings=5, bone='Head')
    # خصلات شعر ثلجي طالعة من تحت البيني قدام وجنب
    for k, (x, up, out) in enumerate(((-0.06, 0.03, -0.6), (-0.02, 0.05, -0.2), (0.03, 0.04, 0.3), (0.07, 0.02, 0.7), (-0.09, 0.0, -1.0), (0.095, 0.0, 1.0))):
        root = Vector((x, c.y - hy + 0.02 + abs(out) * 0.04, 1.765))
        tip = root + Vector((out * 0.06, -0.05 + abs(out) * 0.03, up + 0.02))
        b.sweep([root, tip], [0.022, 0.0], 'Hair', sides=4, bone='Head', smooth=False)
    beanie = b.build('Acc_rime_Beanie', skin='Head')
    # سكارف صوف سميك فوق الفم
    b = Builder()
    b.ring(Vector((0, -0.045, 1.615)), 0.105, 0.115, 0.05, 'FxNavy', segs=14, sides=7, bone='Head')
    b.ring(Vector((0, -0.04, 1.535)), 0.13, 0.125, 0.052, 'FxNavy', segs=14, sides=7, bone='Neck')
    scarf = b.build('Acc_rime_Scarf', skin='rigid')
    def sleeves(c, n, m):
        ax = abs(c.x)
        if m == 'Skin' and 0.15 < ax < 0.6: return 'FxNavy'
        if m == 'Shirt' and ax > STRAP + 0.036: return 'FxNavy'
        return None
    body = body_copy(cid, bulk=0.022, recol=sleeves, hands=False, cuts=xcut(STRAP + 0.036),
                     puff=({'Shirt'}, lambda co: 0.02 + 0.007 * math.cos(co.z * 2 * math.pi / 0.085)))
    b = Builder()
    hockey_gloves(b, 'FxWhite', 'FxNavy', 'FxGrey')
    gloves = b.build('Acc_rime_Gloves', skin='rigid')
    legs = legs_copy(cid, bulk=0.01, recol=lambda c, n, m: ('FxNavy' if m == 'Skin' else None))
    b = Builder()
    shin_guards(b, 'FxGrey', strap='FxNavy', z0=0.2, z1=0.45, depth=0.035)
    pads = b.build('Acc_rime_ShinGuards', skin=shin_weights)
    boots = boots_copy(cid, 'FxNavy', 'FxWhite')
    finish(cid, [h, beanie, scarf, body, gloves, legs, pads, boots])

CHARACTERS = [kindle, flint, magmo, sleet, tundra, rime]

for build in CHARACTERS: build()

# ───────────────────────── تقرير وتصدير ─────────────────────────
def tris(o):
    me = o.data; me.calc_loop_triangles(); return len(me.loop_triangles)

report = {'characters': {}, 'stock': {n: tris(o) for n, o in STOCK.items()}}
for cid, parts in BUILT.items():
    objs = [bpy.data.objects[p] for p in parts]
    replaced = {p.split('_')[-1] for p in parts if p.startswith('Acc_')}
    base = sum(tris(STOCK[n]) for n in ('Shirt', 'Shorts', 'Boots') if n not in replaced)
    total = base + sum(tris(o) for o in objs)
    report['characters'][cid] = {'parts': {p: tris(bpy.data.objects[p]) for p in parts}, 'visible_tris': total}
    print(f'[roster] {cid}: {total} tris ({len(parts)} parts)')

rig.data.pose_position = 'POSE'
if report_path: json.dump(report, open(report_path, 'w'), indent=1)
bpy.ops.object.select_all(action='DESELECT')
rig.select_set(True)
for o in bpy.data.objects:
    if o.type == 'MESH': o.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(filepath=out_fbx, use_selection=True, object_types={'ARMATURE', 'MESH'},
                         add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True,
                         bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
                         apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
                         axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', use_armature_deform_only=True)
if blend_path: bpy.ops.wm.save_as_mainfile(filepath=blend_path)
print('[roster] DONE', out_fbx)
