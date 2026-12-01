# يبني لاعب كرة القدم من قطع Quaternius "Ultimate Modular Men" (CC0):
# هيكل واحد + قميص (تيشيرت) + قميص حارس (أكمام طويلة) + شورت + جوارب + حذاء + 6 رؤوس.
# المواد بأسماء ثابتة، واللعبة تلونها وقت التشغيل (ألوان الفريق، لون البشرة، الشعر).
# الاستخدام: python build_footballer.py -- <umm_dir> <out.fbx> <report.json>
import bpy, sys, os, json, math
import mathutils

args = sys.argv[sys.argv.index('--') + 1:]
src, out_fbx, report_path = args
bpy.ops.wm.read_factory_settings(use_empty=True)

def load(name):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(src, name + '.gltf'))
    new = [o for o in bpy.data.objects if o not in before]
    return next(o for o in new if o.type == 'ARMATURE'), {o.name: o for o in new if o.type == 'MESH'}

# الهيكل والحركات من Casual_2
rig, base = load('Casual_2')
rig.name = 'Footballer'
keep = {}
keep['Shirt'] = base['Casual2_Body']
keep['Boots'] = base['Casual2_Feet']
keep['Head_Casual'] = base['Casual2_Head']
for n, o in base.items():
    if o not in keep.values(): bpy.data.objects.remove(o)

def take(char, part, new_name):
    arm, meshes = load(char)
    m = meshes[part]
    for n, o in meshes.items():
        if o is not m: bpy.data.objects.remove(o)
    m.parent = rig
    for mod in m.modifiers:
        if mod.type == 'ARMATURE': mod.object = rig
    bpy.data.objects.remove(arm)
    keep[new_name] = m

take('Beach', 'Beach_Legs', 'Shorts')
take('Casual_Hoodie', 'Casual_Body', 'KeeperShirt')
take('Beach', 'Beach_Head', 'Head_Beach')
take('Adventurer', 'Adventurer_Head', 'Head_Beard')
take('Casual_Hoodie', 'Casual_Head', 'Head_Hoodie')
take('Punk', 'Punk_Head', 'Head_Mohawk')
take('Suit', 'Suit_Head', 'Head_Neat')

# نشيل أي شي زايد (أيقوسفير المعاينة، المسدسات)
for o in list(bpy.data.objects):
    if o.type == 'MESH' and o not in keep.values(): bpy.data.objects.remove(o)
    elif o.type == 'ARMATURE' and o is not rig: bpy.data.objects.remove(o)
for name, o in keep.items(): o.name = name; o.data.name = name

# المواد الموحدة: اللعبة تلونها بالاسم
palette = {
    'Skin': (0.80, 0.62, 0.48), 'Shirt': (0.15, 0.40, 0.90), 'ShirtTrim': (1, 1, 1),
    'Shorts': (1, 1, 1), 'ShortsTrim': (0.15, 0.40, 0.90), 'Socks': (0.15, 0.40, 0.90),
    'Boots': (0.08, 0.08, 0.09), 'BootsTrim': (1, 1, 1), 'Hair': (0.18, 0.11, 0.07),
    'Eyebrows': (0.12, 0.08, 0.05), 'Eye': (0.05, 0.05, 0.05), 'Detail': (0.85, 0.75, 0.3),
}
# المواد المستوردة تاخذ نفس الأسماء، فنغير أسماءها أول عشان موادنا تطلع بالاسم الصافي
for m in list(bpy.data.materials): m.name = 'src_' + m.name
mats = {}
for n, c in palette.items():
    m = bpy.data.materials.new(n); m.use_nodes = True; assert m.name == n, m.name
    m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (*c, 1)
    m.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value = 0.8
    m.diffuse_color = (*c, 1)
    mats[n] = m

def classify(part, old):
    o = old.lower().removeprefix('src_')
    if o.startswith('skin'): return 'Skin'
    if o.startswith('eyebrows') or o.startswith('moustache'): return 'Eyebrows'
    if o.startswith('eye'): return 'Eye'
    if o.startswith('hair') or (part == 'Head_Mohawk' and o.startswith('red')): return 'Hair'
    if o.startswith('earrings'): return 'Detail'
    if part == 'Shirt': return 'Shirt'
    if part == 'KeeperShirt': return 'Shirt'
    if part == 'Shorts': return 'ShortsTrim' if o.startswith('white') else 'Shorts'
    if part == 'Boots': return 'BootsTrim' if o.startswith('white') else 'Boots'
    return 'Detail'

report = {}
for part, ob in keep.items():
    me = ob.data
    old = [m.name for m in me.materials]
    new_names = [classify(part, n) for n in old]
    order = list(dict.fromkeys(new_names))
    remap = {i: order.index(nm) for i, nm in enumerate(new_names)}
    idx = [remap[p.material_index] for p in me.polygons]
    me.materials.clear()
    for nm in order: me.materials.append(mats[nm])
    for p, i in zip(me.polygons, idx): p.material_index = i   # بعد clear لأنه يصفر الفهارس
    report[part] = dict(old=old, new=order)

# الجوارب: جلد الساق تحت حافة الشورت بمسافة = جوارب (الشورت ينتهي فوق الركبة)
legs = keep['Shorts']; me = legs.data
names = [m.name for m in me.materials]
if 'Socks' not in names: me.materials.append(mats['Socks']); names.append('Socks')

skin_i, socks_i, shorts_i = names.index('Skin'), names.index('Socks'), names.index('Shorts')
wz = lambda v: (legs.matrix_world @ me.vertices[v].co).z
hem = min(wz(v) for p in me.polygons if p.material_index == shorts_i for v in p.vertices)
sock_top = hem - 0.12
n_socks = 0
for p in me.polygons:
    if p.material_index == skin_i and sum(wz(v) for v in p.vertices) / len(p.vertices) < sock_top:
        p.material_index = socks_i; n_socks += 1
report['socks'] = dict(shorts_hem=round(hem, 3), sock_top=round(sock_top, 3), faces=n_socks)

# الحركات: نخلي اللي نحتاجه بأسماء نظيفة، ونربطها كلها بالهيكل الواحد
wanted = ['Idle', 'Idle_Neutral', 'Run', 'Run_Left', 'Run_Right', 'Run_Back', 'Walk', 'Kick_Right', 'Kick_Left',
          'Punch_Right', 'Punch_Left', 'HitRecieve', 'HitRecieve_2', 'Death', 'Roll', 'Wave', 'Interact', 'Idle_Gun']
for a in list(bpy.data.actions):
    base_name = a.name.split('.')[0]
    if base_name not in wanted or '.' in a.name: bpy.data.actions.remove(a)
for a in bpy.data.actions: a.use_fake_user = True
report['actions'] = {a.name: [round(v, 1) for v in a.frame_range] for a in bpy.data.actions}

# قياسات للعرض: سرعة الخطوة في الجري، ولحظة لمس الكرة في الركلة
scn = bpy.context.scene
rig.animation_data_create()
fps = scn.render.fps / scn.render.fps_base
def bone_world(bn): return rig.matrix_world @ rig.pose.bones[bn].head
def sample(action, bone, step=1):
    rig.animation_data.action = action
    f0, f1 = int(action.frame_range[0]), int(action.frame_range[1])
    out = []
    for f in range(f0, f1 + 1, step):
        scn.frame_set(f); out.append((f, bone_world(bone).copy()))
    return out
foot_bones = [b.name for b in rig.pose.bones if b.name.lower().startswith('foot')]
report['foot_bones'] = foot_bones
run = bpy.data.actions['Run']
tr = sample(run, foot_bones[0])
# القدم على الأرض = أدنى ارتفاع؛ سرعتها للخلف وهي على الأرض = سرعة الجسم اللي ما تزحلق فيها
zmin = min(p.z for _, p in tr)
planted = [(f, p) for f, p in tr if p.z < zmin + 0.03]
speeds = []
for (fa, pa), (fb, pb) in zip(planted, planted[1:]):
    if fb - fa == 1: speeds.append(abs((pb - pa).y) * fps)
report['run'] = dict(frames=len(tr), fps=fps, cycle_s=round((run.frame_range[1] - run.frame_range[0]) / fps, 3),
                     planted_foot_speed=round(sum(speeds) / max(1, len(speeds)), 3) if speeds else None,
                     forward_axis_hint=[round(v, 3) for v in (tr[-1][1] - tr[0][1])])
for kick in ('Kick_Right', 'Kick_Left'):
    act = bpy.data.actions[kick]
    side = 'R' if kick.endswith('Right') else 'L'
    fb = next(b for b in foot_bones if b.endswith(side))
    k = sample(act, fb)
    best = max(range(1, len(k)), key=lambda i: (k[i][1] - k[i - 1][1]).length)
    report[kick] = dict(start=k[0][0], end=k[-1][0], contact_frame=k[best][0], contact_s=round((k[best][0] - k[0][0]) / fps, 3),
                        length_s=round((k[-1][0] - k[0][0]) / fps, 3))
death = bpy.data.actions['Death']
hips = next(b.name for b in rig.pose.bones if b.name.lower().startswith('hips'))
d = sample(death, hips)
report['Death'] = dict(length_s=round((d[-1][0] - d[0][0]) / fps, 3), hips_z=[round(p.z, 2) for _, p in d[::4]])
rig.animation_data.action = bpy.data.actions['Idle']; scn.frame_set(1)

json.dump(report, open(report_path, 'w'), indent=1)
bpy.ops.object.select_all(action='DESELECT')
rig.select_set(True)
for o in keep.values(): o.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(filepath=out_fbx, use_selection=True, object_types={'ARMATURE', 'MESH'},
                         add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True,
                         bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
                         apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
                         axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', use_armature_deform_only=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.splitext(out_fbx)[0] + '.blend')
print('DONE', out_fbx)
