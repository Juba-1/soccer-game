# يركب هيكل لاعبينا (Quaternius، 18 حركة) على مجسم ثابت من Tripo3D، ويصدّره FBX بنفس أسماء الحركات.
# الخطوات: هيكل مضبوط على جسم المجسم بوضعية A (ذراعين نازلة) -> أوزان تلقائية -> نرفع الذراعين لوضعية T
# ونثبتها كوضعية راحة (عشان حركاتنا مصممة على T) -> IK للرجول عشان القدم تلحق الساق مهما اختلف طولها.
# الاستخدام: python rig_tripo.py -- <fitted.blend من tripo_front.py> <Footballer.blend> <out.fbx> <landmarks.json>
import bpy, sys, json, math, mathutils
from mathutils import Vector

args = sys.argv[sys.argv.index('--') + 1:]
fitted, rig_src, out_fbx, lm_path = args
lm = json.load(open(lm_path))

bpy.ops.wm.open_mainfile(filepath=fitted)
mesh = next(o for o in bpy.context.scene.objects if o.type == 'MESH')
mesh.name = 'Body'

# الهيكل والحركات من ملف لاعبنا
with bpy.data.libraries.load(rig_src) as (src, dst):
    dst.objects = [n for n in src.objects if n == 'Footballer']
    dst.actions = list(src.actions)
rig = dst.objects[0]
bpy.context.scene.collection.objects.link(rig)
for a in bpy.data.actions: a.use_fake_user = True
rig.animation_data_clear()

def V(p): return Vector(p)
P = {k: V(v) for k, v in lm.items()}           # نقاط من الصورة الأمامية (متر)

bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode='EDIT')
eb = rig.data.edit_bones
for b in eb: b.use_connect = False
# اتجاهات العظام الأصلية (مع اللفة roll): الحركات مخزنة بالنسبة لها، فلازم نرجعها بعد التحويل لـT
src_rest = {b.name: b.matrix.to_3x3().copy() for b in eb}
def place(name, head, tail):
    b = eb[name]; b.head = head; b.tail = tail
y = -0.02
for s, sx in (('L', 1), ('R', -1)):
    m = lambda p: Vector((p.x * sx, y, p.z))
    place(f'Shoulder.{s}', m(P['clav']), m(P['shoulder']))
    place(f'UpperArm.{s}', m(P['shoulder']), m(P['elbow']))
    place(f'LowerArm.{s}', m(P['elbow']), m(P['wrist']))
    place(f'Wrist.{s}', m(P['wrist']), m(P['wrist'] + (P['wrist'] - P['elbow']).normalized() * 0.06))
    place(f'UpperLeg.{s}', m(P['hip']), m(P['knee']) + Vector((0, -0.03, 0)))
    place(f'LowerLeg.{s}', m(P['knee']) + Vector((0, -0.03, 0)), m(P['ankle']))
    place(f'Foot.{s}', m(P['ankle']), m(P['ankle']) + Vector((0, -0.14, -0.08)))
    pt = eb[f'PT.{s}']; pt.head = m(P['knee']) + Vector((0, -0.7, 0)); pt.tail = pt.head + Vector((0, 0, 0.12))
    # الأصابع: نزيحها مع الرسغ (نفس الإزاحة)
z = lambda k: P[k].z
place('Body', Vector((0, y, z('pelvis'))), Vector((0, y, z('pelvis') + 0.05)))
place('Hips', Vector((0, y, z('pelvis'))), Vector((0, y, z('waist'))))
place('Abdomen', Vector((0, y, z('waist'))), Vector((0, y, z('belly'))))
place('Torso', Vector((0, y, z('belly'))), Vector((0, y, z('chest'))))
place('Chest', Vector((0, y, z('chest'))), Vector((0, y, z('neck'))))
place('Neck', Vector((0, y, z('neck'))), Vector((0, y, z('head'))))
place('Head', Vector((0, y, z('head'))), Vector((0, y, z('head') + 0.18)))
# الأصابع: تتبع الرسغ (نفس الاتجاه النسبي، مصغرة)
for b in eb:
    if any(k in b.name for k in ('Index', 'Middle', 'Ring', 'Pinky', 'Thumb')):
        side = 'L' if b.name.endswith('L') else 'R'
        w = eb[f'Wrist.{side}']
        d = (w.tail - w.head).normalized()
        b.head = w.tail; b.tail = w.tail + d * 0.04
bpy.ops.object.mode_set(mode='OBJECT')

# أوزان تلقائية على وضعية A
bpy.ops.object.select_all(action='DESELECT')
mesh.select_set(True); rig.select_set(True); bpy.context.view_layer.objects.active = rig
# العظام اللي ما تشوه (أهداف IK) تنستثنى
for n in ('PT.L', 'PT.R', 'Root'): rig.data.bones[n].use_deform = False
# مجسمات Tripo مقسومة عند حدود الخامة: ندمج الرؤوس المتطابقة عشان الأوزان الحرارية تشتغل
bpy.context.view_layer.objects.active = mesh
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.mesh.remove_doubles(threshold=0.0005); bpy.ops.object.mode_set(mode='OBJECT')
print('VERTS AFTER MERGE', len(mesh.data.vertices))
bpy.ops.object.select_all(action='DESELECT'); mesh.select_set(True); rig.select_set(True); bpy.context.view_layer.objects.active = rig
bpy.ops.object.parent_set(type='ARMATURE_AUTO')

def distance_weights():
    # احتياط: وزن كل رأس من قربه لأقرب عظمتين/ثلاث (1/d^6)، بدون تسرب بين الذراع والجذع
    bones = [b for b in rig.data.bones if b.use_deform and not any(k in b.name for k in ('Index', 'Middle', 'Ring', 'Pinky', 'Thumb'))]
    segs = [(b.name, rig.matrix_world @ b.head_local, rig.matrix_world @ b.tail_local) for b in bones]
    for g in list(mesh.vertex_groups): mesh.vertex_groups.remove(g)
    vg = {n: mesh.vertex_groups.new(name=n) for n, _, _ in segs}
    def dist(p, a, b):
        ab = b - a; t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.dot(ab), 1e-9))); return (p - (a + ab * t)).length
    for v in mesh.data.vertices:
        p = mesh.matrix_world @ v.co
        ds = sorted(((dist(p, a, b), n) for n, a, b in segs))[:3]
        ws = [(1.0 / max(d, 0.01) ** 6, n) for d, n in ds]
        tot = sum(w for w, _ in ws)
        for w, n in ws:
            if w / tot > 0.02: vg[n].add([v.index], w / tot, 'REPLACE')
groups = {g.name for g in mesh.vertex_groups}
used = set()
for v in mesh.data.vertices:
    for x in v.groups:
        if x.weight > 0.01: used.add(x.group)
unweighted = sum(1 for v in mesh.data.vertices if not any(x.weight > 0.01 for x in v.groups))
empty = [g.name for g in mesh.vertex_groups if g.index not in used]
print('UNWEIGHTED VERTS', unweighted, 'of', len(mesh.data.vertices))
if unweighted > len(mesh.data.vertices) * 0.02:
    print('HEAT WEIGHTS FAILED -> distance weights')
    distance_weights()
else:
    # الرؤوس القليلة اللي ما أخذت وزن: لأقرب عظمة (وإلا تبقى ثابتة مكانها والجسم يتحرك)
    segs = [(b.name, rig.matrix_world @ b.head_local, rig.matrix_world @ b.tail_local) for b in rig.data.bones if b.use_deform]
    def dist(p, a, b):
        ab = b - a; t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.dot(ab), 1e-9))); return (p - (a + ab * t)).length
    fixed = 0
    for v in mesh.data.vertices:
        if any(x.weight > 0.01 for x in v.groups): continue
        p = mesh.matrix_world @ v.co
        n = min(segs, key=lambda s3: dist(p, s3[1], s3[2]))[0]
        g = mesh.vertex_groups.get(n) or mesh.vertex_groups.new(name=n)
        g.add([v.index], 1.0, 'REPLACE'); fixed += 1
    print('FIXED UNWEIGHTED', fixed)

# قواعد: الذراع ما تسحب التنورة ولا جنب الجذع (كانت لاصقة فيهم بوضعية A)، والشعر كله للرأس
ARM = ('UpperArm', 'LowerArm', 'Wrist', 'Index', 'Middle', 'Ring', 'Pinky', 'Thumb')
arm_groups = {g.index for g in mesh.vertex_groups if g.name.startswith(ARM)}
head_g = mesh.vertex_groups['Head']
hips_g = mesh.vertex_groups['Hips']
changed = 0
for v in mesh.data.vertices:
    p = mesh.matrix_world @ v.co
    ax = abs(p.x)
    strip = (p.z < 1.0 and ax < 0.31) or (p.z < 1.40 and ax < 0.23)
    # اليد نفسها (القبضة جنب التنورة) ما تنشال من الذراع
    hand = Vector((P['wrist'].x, 0.0, P['wrist'].z - 0.07))
    if (Vector((ax, p.y, p.z)) - hand).length < 0.13: strip = False
    if p.z > 1.58:
        for x in list(v.groups):
            if x.group != head_g.index: mesh.vertex_groups[x.group].remove([v.index])
        head_g.add([v.index], 1.0, 'REPLACE'); changed += 1
        continue
    if not strip: continue
    ws = [(x.group, x.weight) for x in v.groups]
    if not any(g in arm_groups and w > 0.0 for g, w in ws): continue
    keep = [(g, w) for g, w in ws if g not in arm_groups and w > 0.0]
    for g, w in ws:
        if g in arm_groups: mesh.vertex_groups[g].remove([v.index])
    tot = sum(w for _, w in keep)
    if tot <= 1e-6: hips_g.add([v.index], 1.0, 'REPLACE')
    else:
        for g, w in keep: mesh.vertex_groups[g].add([v.index], w / tot, 'REPLACE')
    changed += 1
print('RULE FIXES', changed)
print('WEIGHT GROUPS', len(groups), 'possibly empty', empty[:12])

# نرفع الذراعين لوضعية T (أفقية، نفس اتجاه هيكل Quaternius) ونثبت الشكل
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode='POSE')
for s, sx in (('L', 1), ('R', -1)):
    for bn in (f'UpperArm.{s}',):
        pb = rig.pose.bones[bn]
        cur = (pb.tail - pb.head).normalized()
        target = Vector((sx, 0, 0))
        q = cur.rotation_difference(target)
        pb.rotation_mode = 'QUATERNION'
        pb.rotation_quaternion = (pb.bone.matrix_local.to_3x3().inverted() @ q.to_matrix() @ pb.bone.matrix_local.to_3x3()).to_quaternion()
    bpy.context.view_layer.update()
    pb = rig.pose.bones[f'LowerArm.{s}']
    cur = (pb.tail - pb.head).normalized()
    q = cur.rotation_difference(Vector((sx, 0, 0)))
    pb.rotation_mode = 'QUATERNION'
    # دوران في فضاء العالم -> فضاء العظمة (بعد دوران الأب)
    parent = pb.parent.matrix.to_3x3()
    rest = pb.bone.matrix_local.to_3x3(); prest = pb.parent.bone.matrix_local.to_3x3()
    local = (parent @ prest.inverted() @ rest).inverted() @ q.to_matrix() @ (parent @ prest.inverted() @ rest)
    pb.rotation_quaternion = local.to_quaternion()
    bpy.context.view_layer.update()
bpy.ops.object.mode_set(mode='OBJECT')
# نطبق التشويه على المجسم، ونخلي الوضعية الحالية هي الراحة
bpy.context.view_layer.objects.active = mesh
mod = next(m for m in mesh.modifiers if m.type == 'ARMATURE')
bpy.ops.object.modifier_apply(modifier=mod.name)
# وجوه كانت جسر بين اليد والتنورة (ملتصقة في وضعية A): بعد رفع الذراع صارت خيوط طويلة. نحذفها.
import bmesh
bm = bmesh.new(); bm.from_mesh(mesh.data)
bad = [f for f in bm.faces if max(e.calc_length() for e in f.edges) > 0.12]
bmesh.ops.delete(bm, geom=bad, context='FACES')
loose = [v for v in bm.verts if not v.link_faces]
bmesh.ops.delete(bm, geom=loose, context='VERTS')
bm.to_mesh(mesh.data); bm.free()
print('BRIDGE FACES REMOVED', len(bad))
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode='POSE')
bpy.ops.pose.armature_apply(selected=False)
bpy.ops.object.mode_set(mode='EDIT')
LEGS = ('UpperLeg', 'LowerLeg', 'Foot', 'PT', 'Root')
for b in rig.data.edit_bones:
    if b.name.startswith(LEGS) or b.name not in src_rest: continue
    head, length = b.head.copy(), b.length
    m = src_rest[b.name].to_4x4(); m.translation = head
    b.matrix = m; b.length = length
bpy.ops.object.mode_set(mode='OBJECT')
mod = mesh.modifiers.new('Armature', 'ARMATURE'); mod.object = rig

# IK للرجول: الساق توصل للقدم (القدم عظمة مستقلة تحت Root في حركات Quaternius)
for s in ('L', 'R'):
    c = rig.pose.bones[f'LowerLeg.{s}'].constraints.new('IK')
    c.target = rig; c.subtarget = f'Foot.{s}'; c.use_tail = True
    c.pole_target = rig; c.pole_subtarget = f'PT.{s}'; c.pole_angle = math.radians(-90); c.chain_count = 2

# فحص سريع: كم تبعد نهاية الساق عن القدم في حركة الجري (لازم قريب من صفر)
rig.animation_data_create(); rig.animation_data.action = bpy.data.actions['Run']
gaps = []
for f in range(1, 20, 3):
    bpy.context.scene.frame_set(f)
    t = rig.matrix_world @ rig.pose.bones['LowerLeg.L'].tail; h = rig.matrix_world @ rig.pose.bones['Foot.L'].head
    gaps.append(round((t - h).length, 3))
print('LEG-FOOT GAP (run)', gaps)
rig.animation_data.action = bpy.data.actions['Idle']; bpy.context.scene.frame_set(1)

# التصدير: نفس إعدادات لاعبنا، والخامة مضمنة
rig.name = 'Footballer'
bpy.ops.object.select_all(action='DESELECT')
rig.select_set(True); mesh.select_set(True); bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(filepath=out_fbx, use_selection=True, object_types={'ARMATURE', 'MESH'},
                         add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True,
                         bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
                         apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
                         axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', use_armature_deform_only=False,
                         path_mode='STRIP', embed_textures=False)
# الخامة الملونة بس (اللعبة تظلل بشيدرها)، مصغرة 1024 عشان حجم نسخة الويب
mat = mesh.data.materials[0]
img = next(n.image for n in mat.node_tree.nodes if n.type == 'TEX_IMAGE' and n.image and 'Color' in n.image.name)
img.scale(1024, 1024)
img.filepath_raw = out_fbx.replace('.fbx', '_Color.png'); img.file_format = 'PNG'; img.save()
print('TEXTURE', img.filepath_raw)
bpy.ops.wm.save_as_mainfile(filepath=out_fbx.replace('.fbx', '.blend'))
hb = rig.matrix_world @ rig.data.bones['Head'].head_local
print('HEAD BONE Z', round(hb.z, 3), 'TOP', round(max((mesh.matrix_world @ v.co).z for v in mesh.data.vertices), 3))
print('DONE')
