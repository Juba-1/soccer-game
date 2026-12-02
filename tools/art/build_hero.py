# يجهز شخصية Tripo3D جاية بهيكلها وحركاتها (هيكل Mixamo، 23 عظمة) للعبة:
# 1) يلف الشخصية تواجه -Y (نفس لاعبنا) ويشيل بادئة "mixamorig:" من أسماء العظام (اللعبة تدور على "Head").
# 2) حركاته اللي تناسب أفعال اللعبة تنحفظ بأسماء اللعبة، والورك يثبت مكانه أفقياً (المحاكاة هي اللي تحرك الجسم).
# 3) الحركات اللي ما عنده (ضربة باليد، سقوط، تحية، ...) تنقل من لاعبنا (Quaternius) لهيكله:
#    كل عظمة تاخذ نفس دوران عظمة لاعبنا المقابلة في العالم، بعد معايرة وضعية الراحة (A عنده، T عندنا).
# 4) يصدّر FBX + خامة اللون، ويطبع المقاسات اللي تحتاجها اللعبة (HeroMoves في PlayerAvatar).
# الاستخدام: python build_hero.py -- <hero_library.blend> <Footballer.blend> <out.fbx> <report.json>
import bpy, sys, json, math
from mathutils import Matrix, Vector, Quaternion

args = sys.argv[sys.argv.index('--') + 1:]
hero_path, src_path, out_fbx, report_path = args
FPS = 24

# حركاته: اسم اللعبة <- اسم الحركة عنده
OWN = {'Idle': 'fire', 'Run': 'run', 'Kick_Right': 'front_kick_01', 'Dive': 'dive', 'Flip': 'flip'}
# حركات لاعبنا اللي تنقل لهيكله
BORROW = ['Punch_Right', 'Death', 'Wave', 'Idle_Neutral', 'Run_Right']
# عظامه <- عظام لاعبنا (أصابع القدم تتبع القدم)
MAP = {'Hips': 'Hips', 'Spine': 'Abdomen', 'Spine1': 'Torso', 'Spine2': 'Chest', 'Neck': 'Neck', 'Head': 'Head',
       'LeftShoulder': 'Shoulder.L', 'LeftArm': 'UpperArm.L', 'LeftForeArm': 'LowerArm.L', 'LeftHand': 'Wrist.L',
       'RightShoulder': 'Shoulder.R', 'RightArm': 'UpperArm.R', 'RightForeArm': 'LowerArm.R', 'RightHand': 'Wrist.R',
       'LeftUpLeg': 'UpperLeg.L', 'LeftLeg': 'LowerLeg.L', 'LeftFoot': 'Foot.L', 'LeftToeBase': 'Foot.L',
       'RightUpLeg': 'UpperLeg.R', 'RightLeg': 'LowerLeg.R', 'RightFoot': 'Foot.R', 'RightToeBase': 'Foot.R'}

bpy.ops.wm.open_mainfile(filepath=hero_path)
sc = bpy.context.scene
for o in list(bpy.data.objects):
    if o.name.startswith('Icosphere'): bpy.data.objects.remove(o)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
mesh = next(o for o in bpy.data.objects if o.type == 'MESH' and o.parent == arm)
arm.animation_data_clear()

# 1) يواجه -Y: عظام القدم عنده تشير +X
bpy.ops.object.select_all(action='DESELECT')
arm.rotation_mode = 'XYZ'                                  # ملفات glTF تجي بوضع Quaternion
arm.rotation_euler = (0, 0, math.radians(-90))
arm.select_set(True); mesh.select_set(True); bpy.context.view_layer.objects.active = arm
bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
foot = arm.data.bones['mixamorig:RightFoot']; d = foot.tail_local - foot.head_local
assert d.y < -abs(d.x), 'الشخصية لازم تواجه -Y بعد اللف'
assert arm.data.bones['mixamorig:LeftUpLeg'].head_local.x > 0, 'اليسار لازم يكون +X'

def short(n): return n.replace('mixamorig:', '')
order = [b.name for b in arm.data.bones]                    # الأب قبل الابن دائماً
rest = {short(b.name): b.matrix_local.copy() for b in arm.data.bones}
parent = {short(b.name): short(b.parent.name) if b.parent else None for b in arm.data.bones}
names = [short(n) for n in order]
hips_rest = rest['Hips'].translation.copy()

def play(obj, action):
    obj.animation_data_create(); obj.animation_data.action = action
    if action.slots: obj.animation_data.action_slot = action.slots[0]

# 2) حركاته: نقرأ وضع كل عظمة (فضاء الهيكل) إطار بإطار
samples = {}
for game_name, own in OWN.items():
    a = bpy.data.actions[own]; play(arm, a)
    s, e = (int(x) for x in a.frame_range)
    frames = []
    for f in range(s, e + 1):
        sc.frame_set(f)
        m = {short(pb.name): pb.matrix.copy() for pb in arm.pose.bones}
        hp = m['Hips'].translation
        m['Hips'].translation = Vector((hips_rest.x, hips_rest.y, hp.z))   # في مكانه
        frames.append(m)
    samples[game_name] = frames
arm.animation_data_clear()

# 3) نقل حركات لاعبنا
with bpy.data.libraries.load(src_path) as (src, dst):
    dst.objects = [n for n in src.objects if n == 'Footballer']
src_rig = dst.objects[0]; sc.collection.objects.link(src_rig)
src_rig.animation_data_clear()
src_fps = 24  # ملفات Quaternius (glTF) 24 إطار
sm = src_rig.matrix_world
src_rest = {b.name: sm @ b.matrix_local for b in src_rig.data.bones}
scale = hips_rest.z / src_rest['Hips'].translation.z

# معايرة: كل عظمة عنده تتوجه باتجاه عظمة لاعبنا وهو بوضعية الراحة (T)
calib = {}
for t, sname in MAP.items():
    rt = rest[t].to_3x3()
    d_t = rt.col[1].normalized(); d_s = src_rest[sname].to_3x3().col[1].normalized()
    calib[t] = d_t.rotation_difference(d_s).to_matrix() @ rt
inv_src_rest = {k: v.to_3x3().inverted() for k, v in src_rest.items()}

for game_name in BORROW:
    a = bpy.data.actions[game_name]; play(src_rig, a)
    s, e = (int(x) for x in a.frame_range)
    frames = []
    for f in range(s, e + 1):
        sc.frame_set(f)
        w = {pb.name: sm @ pb.matrix for pb in src_rig.pose.bones}
        m = {}
        for t, sname in MAP.items():
            rot = (w[sname].to_3x3() @ inv_src_rest[sname]) @ calib[t]
            m[t] = rot.to_4x4()
        dh = (w['Hips'].translation - src_rest['Hips'].translation) * scale
        m['Hips'].translation = hips_rest + dh
        frames.append(m)
    samples[game_name] = frames
src_rig.animation_data_clear()
bpy.data.objects.remove(src_rig)

# أسماء بدون البادئة، وحذف كل الحركات القديمة
for b in arm.data.bones: b.name = short(b.name)
for a in list(bpy.data.actions): bpy.data.actions.remove(a)

# 4) نكتب الحركات: من الوضع المطلوب في فضاء الهيكل لقيمة كل عظمة بالنسبة لأبوها
def write(game_name, frames):
    act = bpy.data.actions.new(game_name); act.use_fake_user = True
    play(arm, act)
    prev = {}
    for i, m in enumerate(frames):
        pose = {}
        for n in names:
            p = parent[n]
            base = (pose[p] @ rest[p].inverted() @ rest[n]) if p else rest[n]
            if n in m:
                want = m[n] if n == 'Hips' or p is None else Matrix.LocRotScale(base.translation, m[n].to_3x3(), None)
            else:
                want = base                                     # Root: بدون حركة
            basis = base.inverted() @ want
            pose[n] = base @ basis
            pb = arm.pose.bones[n]; pb.rotation_mode = 'QUATERNION'
            q = basis.to_quaternion()
            if n in prev and prev[n].dot(q) < 0: q.negate()
            prev[n] = q
            pb.rotation_quaternion = q; pb.keyframe_insert('rotation_quaternion', frame=i)
            if n == 'Hips':
                pb.location = basis.translation; pb.keyframe_insert('location', frame=i)
            else:
                pb.location = (0, 0, 0)
    return act

for game_name, frames in samples.items(): write(game_name, frames)
sc.render.fps = FPS

# المقاسات
report = {}
def at(name, f):
    play(arm, bpy.data.actions[name]); sc.frame_set(f)
    return {pb.name: (arm.matrix_world @ pb.head, arm.matrix_world @ pb.tail) for pb in arm.pose.bones}
def length(name): return len(samples[name])
# سرعة القدم المزروعة في الجري: الورك ثابت، فالقدم على الأرض ترجع لورا (+Y) بسرعة الجري
speeds = []
for f in range(length('Run') - 1):
    a0, a1 = at('Run', f), at('Run', f + 1)
    side = min(('Left', 'Right'), key=lambda s: a0[s + 'Foot'][0].z)    # القدم المزروعة = الأوطى
    speeds.append((a1[side + 'Foot'][0].y - a0[side + 'Foot'][0].y) * FPS)
speeds.sort()
report['run_foot_speed'] = round(speeds[len(speeds) // 2], 3)
report['run_cycle'] = round((length('Run') - 1) / FPS, 3)
report['idle_cycle'] = round((length('Idle') - 1) / FPS, 3)
# الركلة: لحظة ما تكون القدم اليمين أبعد شي قدام الورك (قبل ما ترتفع للرأس)
fw = []
for f in range(0, 29):
    p = at('Kick_Right', f); fw.append(p['Hips'][0].y - p['RightToeBase'][1].y)
report['kick_contact'] = round(fw.index(max(fw)) / FPS, 3)
report['kick_length'] = round((length('Kick_Right') - 1) / FPS, 3)
for n in samples: report['len_' + n] = round((length(n) - 1) / FPS, 3)
# نسبة الرأس: عظمة الرأس ÷ أعلى نقطة، بوضعية Idle أول إطار (نفس اللي تقيسه اللعبة)
p = at('Idle', 0)
dg = bpy.context.evaluated_depsgraph_get(); me = mesh.evaluated_get(dg)
top = max((mesh.matrix_world @ v.co).z for v in me.data.vertices)
report['head_bone_z'] = round(p['Head'][0].z, 4); report['top_z'] = round(top, 4)
report['head_ratio'] = round(p['Head'][0].z / top, 4)
# فحص: القدم تحت الورك وما تطلع تحت الأرض في الحركات المنقولة
for n in BORROW + ['Run', 'Idle']:
    zs = [at(n, f)[s + 'ToeBase'][1].z for f in range(0, length(n), 3) for s in ('Left', 'Right')]
    report['minToeZ_' + n] = round(min(zs), 3)
json.dump(report, open(report_path, 'w'), indent=1)
print('REPORT', json.dumps(report))

play(arm, bpy.data.actions['Idle']); sc.frame_set(0)
arm.name = 'Hero'; mesh.name = 'Body'
bpy.ops.object.select_all(action='DESELECT')
arm.select_set(True); mesh.select_set(True); bpy.context.view_layer.objects.active = arm
bpy.ops.export_scene.fbx(filepath=out_fbx, use_selection=True, object_types={'ARMATURE', 'MESH'},
                         add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True,
                         bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
                         apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
                         axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', use_armature_deform_only=False,
                         path_mode='STRIP', embed_textures=False)
img = next(n.image for n in mesh.data.materials[0].node_tree.nodes
           if n.type == 'TEX_IMAGE' and n.image and n.image.name.startswith('Color'))
img.filepath_raw = out_fbx.replace('.fbx', '_Color.png'); img.file_format = 'PNG'; img.save()
bpy.ops.wm.save_as_mainfile(filepath=out_fbx.replace('.fbx', '.blend'))
print('DONE')
