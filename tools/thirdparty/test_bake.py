# تجربة محلية لنقل الحركات بدون الحزمة (الحزمة ما تنزل إلا في CI):
# يصنع مصادر بديلة بأسماء عظام Rokoko من شخصياتنا نفسها، ويشغل bake_mocap.py عليها، ويقيس الخطأ.
#  - لاعبنا نفسه (Footballer) بأسماء Rokoko: النقل لازم يرجع نفس الحركة (الخطأ بالسنتيمترات).
#  - HeroP1 (هيكل Mixamo بوضعية A): يجرب تعديل الراحة للذراعين.
# الاستخدام (bpy من pip):  python tools/thirdparty/test_bake.py <work_dir>
import bpy, sys, os, math, subprocess, json
from mathutils import Vector, Quaternion

HERE = os.path.dirname(os.path.abspath(__file__))
CHAR = os.path.join(HERE, '..', '..', 'unity', 'Assets', 'Game', 'Presentation', 'Resources', 'Characters')
work = sys.argv[-1]
os.makedirs(work, exist_ok=True)

SELF = {'Body': 'Hips', 'Hips': 'Spine1', 'Abdomen': 'Spine2', 'Torso': 'Spine3', 'Chest': 'Spine4', 'Neck': 'Neck', 'Head': 'Head'}
HERO = {'Hips': 'Hips', 'Spine': 'Spine1', 'Spine1': 'Spine2', 'Spine2': 'Spine3', 'Neck': 'Neck', 'Head': 'Head'}
for t, s in (('L', 'Left'), ('R', 'Right')):
    SELF.update({f'Shoulder.{t}': s + 'Shoulder', f'UpperArm.{t}': s + 'Arm', f'LowerArm.{t}': s + 'ForeArm', f'Wrist.{t}': s + 'Hand',
                 f'Middle1.{t}': s + 'Finger3Proximal', f'UpperLeg.{t}': s + 'Thigh', f'LowerLeg.{t}': s + 'Shin', f'Foot.{t}': s + 'Foot'})
    HERO.update({s + 'Shoulder': s + 'Shoulder', s + 'Arm': s + 'Arm', s + 'ForeArm': s + 'ForeArm', s + 'Hand': s + 'Hand',
                 s + 'UpLeg': s + 'Thigh', s + 'Leg': s + 'Shin', s + 'Foot': s + 'Foot', s + 'ToeBase': s + 'Toe'})


def stand_in(src, ren, action, out):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=src, automatic_bone_orientation=False)
    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    for o in meshes[1:]: bpy.data.objects.remove(o)          # مجسم واحد يكفي عشان وضعية الربط تنكتب
    keep = next(a for a in bpy.data.actions if a.name.endswith('|' + action))
    for a in list(bpy.data.actions):
        if a is not keep: bpy.data.actions.remove(a)
    arm.animation_data.action = keep
    for b in arm.data.bones:
        if b.name in ren: b.name = 'tmp_' + b.name
    for b in arm.data.bones:
        if b.name.startswith('tmp_'): b.name = ren[b.name[4:]]
    scn = bpy.context.scene
    scn.frame_start, scn.frame_end = int(keep.frame_range[0]), int(keep.frame_range[1])
    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True); meshes[0].select_set(True); bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False,
                             bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False,
                             axis_forward='-Z', axis_up='Y')


footballer = os.path.join(CHAR, 'Footballer.fbx')
src = {
    '08': (footballer, SELF, 'Kick_Right'), '13': (footballer, SELF, 'Wave'),
    '09': (os.path.join(CHAR, 'HeroP1.fbx'), HERO, 'Kick_Right'), '15': (os.path.join(CHAR, 'HeroP1.fbx'), HERO, 'Dive'),
}
files = {}
for key, (path, ren, action) in src.items():
    files[key] = os.path.join(work, f'standin_{key}.fbx')
    stand_in(path, ren, action, files[key])
out, timings = os.path.join(work, 'FootballerMocap.fbx'), os.path.join(work, 'timings.json')
subprocess.run([sys.executable, os.path.join(HERE, 'bake_mocap.py'), '--files', ','.join(f'{k}={v}' for k, v in files.items()),
                '--target', footballer, '--out', out, '--timings', timings], check=True)

# الخطأ في النقل الذاتي: مقطع التمريرة (من ركلة لاعبنا) مقابل المصدر، بعد لف الاتجاه
bpy.ops.wm.read_factory_settings(use_empty=True)
def load(path):
    before, ba = set(bpy.data.objects), set(bpy.data.actions)
    bpy.ops.import_scene.fbx(filepath=path, automatic_bone_orientation=False)
    arm = next(o for o in bpy.data.objects if o not in before and o.type == 'ARMATURE')
    return arm, [a for a in bpy.data.actions if a not in ba]
a0, _ = load(files['08'])
a1, acts = load(out)
a1.animation_data.action = next(a for a in acts if a.name.endswith('Mocap_Pass'))
T = json.load(open(timings))
start = 0.0
pairs = {'Body': 'Hips', 'Foot.R': 'RightFoot', 'Foot.L': 'LeftFoot', 'Wrist.L': 'LeftHand', 'Head': 'Head',
         'LowerLeg.R': 'RightShin', 'UpperLeg.L': 'LeftThigh', 'UpperLeg.R': 'RightThigh'}
f0 = a0.animation_data.action.frame_range[0]
scn = bpy.context.scene
worst = 0.0
for i in range(0, 50, 10):
    scn.frame_set(int(f0 + i * 24 / 60))
    p0 = {t: a0.matrix_world @ a0.pose.bones[s].head for t, s in pairs.items()}
    scn.frame_set(i + 1)
    p1 = {t: a1.matrix_world @ a1.pose.bones[t].head for t in pairs}
    l0 = p0['UpperLeg.L'] - p0['UpperLeg.R']; l1 = p1['UpperLeg.L'] - p1['UpperLeg.R']; l0.z = l1.z = 0
    q = Quaternion((0, 0, 1), math.atan2(l0.normalized().cross(l1.normalized()).z, l0.normalized().dot(l1.normalized())))
    rel = lambda p, b: p[b] - Vector((p['Body'].x, p['Body'].y, 0))
    worst = max(worst, max((rel(p1, b) - q @ rel(p0, b)).length for b in pairs if b != 'Body'))
print(f'self-retarget worst joint error: {worst * 100:.1f} cm (clips: {[c["name"] for c in T["clips"]]})')
sys.exit(0 if worst < 0.05 else 1)
