# يبني مجسمات ملعب النار (البركان) في Blender ويصدّرها FBX للعبة:
#   FireCliffs: حلقة جروف صخرية حول الملعب، فيها شلالات حمم.
#   FireVolcano: البركان ورا الملعب: فوهة مولعة وأنهار حمم نازلة على جنبه.
#   FireSpire: عمود صخري للمشاعل (فوقه مسطح للنار).
# لون الصخر في ألوان الرؤوس (rgb)، ومكان الحمم/الشقوق في ألفا الرؤوس: شيدر Game/Rock يلمّعها.
# كل شي يتولد بالكود من ضجيج (بدون أصول خارجية)، فهو ملكنا بالكامل.
# الاستخدام: python build_fire_arena.py -- <out_dir> [preview.png]
# المحاور: Blender (x, y, z) يصير في Unity (-x, z, y)، يعني +Y هنا = بعيد عن الكاميرا (+Z في اللعبة).
import bpy, bmesh, sys, os, math, random
from mathutils import Vector, noise

args = sys.argv[sys.argv.index('--') + 1:]
out_dir = args[0]
preview = args[1] if len(args) > 1 else None
os.makedirs(out_dir, exist_ok=True)
random.seed(7)

bpy.ops.wm.read_factory_settings(use_empty=True)

def fbm(p, octaves=4):
    s, a, f = 0.0, 0.5, 1.0
    for _ in range(octaves):
        s += noise.noise(p * f) * a
        a *= 0.5; f *= 2.03
    return s

def ridged(p):
    return 1.0 - abs(noise.noise(p))

def rock_color(p, base=0.11):
    v = base + 0.05 * fbm(p * 0.15) + 0.03 * noise.noise(p * 0.9)
    # صخر بازلت غامق مايل للبني والبنفسجي شوي
    return (v * 1.05, v * 0.92, v * 0.95)

def make_object(name, bm):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me); bm.free()
    obj = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(obj)
    return obj

def colorize(obj, glow_fn):
    """يعبّي ألوان الرؤوس: rgb صخر، a = وين الحمم (0..1)."""
    me = obj.data
    attr = me.color_attributes.new(name='Col', type='FLOAT_COLOR', domain='POINT')
    for v in me.vertices:
        p = v.co
        r, g, b = rock_color(p)
        a = max(0.0, min(1.0, glow_fn(p, v.normal)))
        # الصخر حول الحمم يسخن ويحمر شوي
        attr.data[v.index].color = (r + a * 0.12, g + a * 0.03, b, a)
    me.color_attributes.active_color = attr

def ring_grid(segments, rings, point_fn):
    """شبكة قطبية: point_fn(i_seg, j_ring) -> Vector. مغلقة حول الدائرة."""
    bm = bmesh.new()
    grid = [[bm.verts.new(point_fn(i, j)) for j in range(rings)] for i in range(segments)]
    for i in range(segments):
        i2 = (i + 1) % segments
        for j in range(rings - 1):
            bm.faces.new((grid[i][j], grid[i2][j], grid[i2][j + 1], grid[i][j + 1]))
    bm.normal_update()
    return bm

# ---------- الجروف ----------
SEG, RINGS = 180, 12
def cliff_point(i, j):
    a = i / SEG * math.tau
    t = j / (RINGS - 1)
    # من حافة داخلية (بيضاوية حول المدرجات) لبرا
    rx = 64 + t * 46; ry = 52 + t * 46
    d = Vector((math.cos(a), math.sin(a), 0))
    jag = fbm(Vector((math.cos(a) * 3, math.sin(a) * 3, t * 2)) , 5)
    r_off = jag * 6 * t
    x, y = d.x * (rx + r_off), d.y * (ry + r_off)
    # ارتفاع: جدار حاد قريب، وقمم مسننة بعيد. الجهة البعيدة عن الكاميرا (+y) أعلى
    side = 0.65 + 0.35 * max(0.0, math.sin(a))
    h = (math.pow(t, 0.55) * 26 + ridged(Vector((x * 0.04, y * 0.04, 1.7))) * 12 * t) * side
    if j == 0: h = -2
    elif j == 1: h = min(h, 1.2)   # حافة واطية: بركة الحمم تحت الجرف ما تطلع فوق
    return Vector((x, y, h))
bm = ring_grid(SEG, RINGS, cliff_point)
cliffs = make_object('FireCliffs', bm)
FALLS = [0.18, 0.31, 0.62, 0.74, 0.9]   # أماكن شلالات الحمم (نسبة من الدائرة)
def cliff_glow(p, n):
    a = (math.atan2(p.y / 52.0, p.x / 64.0) / math.tau) % 1.0
    fall = max(math.exp(-((min(abs(a - f), 1 - abs(a - f))) * 140) ** 2) for f in FALLS)
    low = max(0.0, 1 - p.z / 22)                 # الشلال يكبر قرب الأرض
    veins = max(0.0, (ridged(p * 0.09) - 0.965) * 25)   # عروق شقوق رفيعة متفرقة
    base = 1.0 if p.z < -1.0 else 0.0           # بركة حمم عند قاعدة الجرف
    return fall * (0.6 + 0.4 * low) + veins * 0.7 + base
colorize(cliffs, cliff_glow)

# ---------- البركان ----------
SEG_V, RINGS_V = 140, 26
def volcano_point(i, j):
    a = i / SEG_V * math.tau
    t = j / (RINGS_V - 1)          # 0 = القاعدة، 1 = حافة الفوهة، بعدها داخل الفوهة
    d = Vector((math.cos(a), math.sin(a), 0))
    crater_r = 16
    if t <= 0.85:
        u = t / 0.85
        r = 85 * (1 - u) + crater_r * u
        h = 82 * math.pow(u, 1.35)
        n = fbm(Vector((d.x * 2.5, d.y * 2.5, u * 3)), 5)
        r += n * 9 * (1 - u * 0.5)
        h += ridged(Vector((d.x * 4, d.y * 4, u * 5))) * 5 * u
    else:
        u = (t - 0.85) / 0.15     # داخل الفوهة نازل
        r = crater_r * (1 - u * 0.75)
        h = 82 - u * 14
    return Vector((d.x * r, d.y * r, h))
bm = ring_grid(SEG_V, RINGS_V, volcano_point)
# غطاء قاع الفوهة
last = [v for v in bm.verts][RINGS_V - 1::RINGS_V]
bm.faces.new(last)
bm.normal_update()
volcano = make_object('FireVolcano', bm)
RIVERS = [0.70, 0.78, 0.86]    # أنهار الحمم على الجهة اللي تطالع الملعب (-y = نحو الكاميرا من بعيد)
def volcano_glow(p, n):
    rr = math.hypot(p.x, p.y)
    if p.z > 74: return 1.0                         # الفوهة
    a = (math.atan2(p.y, p.x) / math.tau) % 1.0
    wig = noise.noise(Vector((p.z * 0.06, 0, 0))) * 0.03   # الأنهار تتعرج
    river = max(math.exp(-((min(abs(a - f + wig), 1 - abs(a - f + wig))) * 90) ** 2) for f in RIVERS)
    veins = max(0.0, (ridged(p * 0.07) - 0.965) * 25)
    return river * min(1.0, p.z / 30 + 0.3) + veins * 0.5
colorize(volcano, volcano_glow)

# ---------- العمود ----------
SEG_S, RINGS_S = 18, 14
def spire_point(i, j):
    a = i / SEG_S * math.tau
    t = j / (RINGS_S - 1)
    r = 1.9 - t * 0.7 + fbm(Vector((math.cos(a) * 1.5, math.sin(a) * 1.5, t * 4)), 3) * 0.5
    if j == RINGS_S - 1: r = 1.25
    return Vector((math.cos(a) * r, math.sin(a) * r, t * 6.5 - 0.3))
bm = ring_grid(SEG_S, RINGS_S, spire_point)
top = [v for v in bm.verts][RINGS_S - 1::RINGS_S]
bm.faces.new(top)
bm.normal_update()
spire = make_object('FireSpire', bm)
colorize(spire, lambda p, n: max(0.0, (ridged(p * 0.6) - 0.94) * 14) + (0.6 if p.z > 6.0 else 0.0))

# تنعيم الظل (flat shading يناسب الصخر المسنن: نخليه مسطح)
for o in (cliffs, volcano, spire):
    for poly in o.data.polygons: poly.use_smooth = False

def export(obj, name):
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    path = os.path.join(out_dir, name + '.fbx')
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'},
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
                             axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE',
                             colors_type='LINEAR', use_mesh_modifiers=True, bake_space_transform=True)
    print('EXPORTED', path, len(obj.data.vertices), 'verts', len(obj.data.polygons), 'faces')

export(cliffs, 'FireCliffs')
export(volcano, 'FireVolcano')
export(spire, 'FireSpire')

if preview:
    # معاينة سريعة (Cycles على المعالج): البركان ورا، الجروف، والعمود قدام. الحمم من ألفا الرؤوس كضوء
    volcano.location = (0, 160, -2)
    spire.location = (0, -20, 0)
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'; sc.cycles.samples = 12; sc.cycles.device = 'CPU'
    sc.render.resolution_x, sc.render.resolution_y = 960, 540
    mat = bpy.data.materials.new('RockPreview'); mat.use_nodes = True
    nt = mat.node_tree; bsdf = nt.nodes['Principled BSDF']
    attr = nt.nodes.new('ShaderNodeVertexColor'); attr.layer_name = 'Col'
    nt.links.new(attr.outputs['Color'], bsdf.inputs['Base Color'])
    ramp = nt.nodes.new('ShaderNodeMath'); ramp.operation = 'MULTIPLY'; ramp.inputs[1].default_value = 6
    nt.links.new(attr.outputs['Alpha'], ramp.inputs[0])
    bsdf.inputs['Emission Color'].default_value = (1, 0.35, 0.05, 1)
    nt.links.new(ramp.outputs[0], bsdf.inputs['Emission Strength'])
    for o in (cliffs, volcano, spire): o.data.materials.append(mat)
    world = bpy.data.worlds.new('W'); sc.world = world; world.use_nodes = True
    world.node_tree.nodes['Background'].inputs[0].default_value = (0.12, 0.03, 0.02, 1)
    cam_data = bpy.data.cameras.new('Cam'); cam = bpy.data.objects.new('Cam', cam_data)
    sc.collection.objects.link(cam); sc.camera = cam
    cam.location = (0, -95, 30); cam.rotation_euler = (math.radians(78), 0, 0); cam_data.lens = 22
    sc.render.filepath = preview
    bpy.ops.render.render(write_still=True)
    print('PREVIEW', preview)
