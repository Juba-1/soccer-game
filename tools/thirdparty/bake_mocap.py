# يحوّل حركات حزمة الكورة (Anderson Rohr, Free mocap pack 05: Soccer, هيكل Rokoko) لهيكل لاعبنا (Footballer)
# ويكتبها في FootballerMocap.fbx (هيكل بدون مجسمات) + ملف توقيتات JSON تقراه اللعبة.
#
# يشتغل في CI فقط بعد تنزيل الحزمة (tools/thirdparty/fetch_mocap.sh). الناتج ممنوع يدخل git: المستودع عام،
# والرخصة تمنع نشر الحزمة أو حركات مشتقة منها لحالها. داخل نسخة اللعبة المبنية مسموح.
# السجل يطبع أسماء وأرقام بس (توقيتات، أطوال)، بدون أي بيانات حركة.
#
# الطريقة (retarget):
#  - كل عظمة في لاعبنا تتبع عظمة في هيكل Rokoko: الدوران في العالم = (دوران المصدر الحين × عكس دورانه في الراحة) × دوران عظمتنا في الراحة.
#    للذراعين والرجلين نعدل الراحة أول (نوجه عظمتنا لنفس اتجاه عظمة المصدر في راحته)، فاختلاف T/A ما يأثر.
#  - الورك: ارتفاعه بنسبة طول الرجل، والحركة الأفقية تنشال (المحاكاة هي اللي تحرك اللاعب) مع إبقاء الميلان الصغير.
#  - القدم عندنا ابن Root (هيكل Quaternius)، فمكانها يتحسب من نهاية الساق.
#  - الأرض: القدم المزروعة على ارتفاعها في الراحة، وما تنزل تحت الأرض.
#  - الوجه: الحركة تنلف عشان اللاعب يواجه قدام (-Y) في لحظتها المهمة (لمس الكرة، بداية الغطسة، ...).
#  - كل مقطع ينقص لنافذة الفعل، ولحظاته تنقاس من الحركة نفسها (أسرع سرعة لمقدمة القدم = لمس الكرة، ...).
#
# الاستخدام:
#   python bake_mocap.py --pack <dir> --target <Footballer.fbx> --out <FootballerMocap.fbx> --timings <json>
#   python bake_mocap.py --pack <dir> --analyze <out.txt>      (وصف رقمي لكل مقطع، للتجربة)
#   --files 08=<fbx>,...: مصادر بديلة بدل الحزمة للتجربة المحلية (tools/thirdparty/test_bake.py يصنعها من شخصياتنا)
import bpy, sys, os, re, json, math, argparse
from mathutils import Vector, Quaternion, Matrix

argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]
ap = argparse.ArgumentParser()
ap.add_argument('--pack')
ap.add_argument('--target')
ap.add_argument('--out')
ap.add_argument('--timings')
ap.add_argument('--analyze')
ap.add_argument('--files', help='بديل للحزمة: رقم=ملف,... (للتجربة المحلية)')
ap.add_argument('--fps', type=int, default=60)
A = ap.parse_args(argv)

UP = Vector((0, 0, 1))
FWD = Vector((0, -1, 0))          # لاعبنا يواجه -Y في Blender، ويساره +X
SRC_CHILD = {
    'Hips': 'Spine1', 'Spine1': 'Spine2', 'Spine2': 'Spine3', 'Spine3': 'Spine4', 'Spine4': 'Neck', 'Neck': 'Head',
}
for s in ('Left', 'Right'):
    SRC_CHILD.update({s + 'Shoulder': s + 'Arm', s + 'Arm': s + 'ForeArm', s + 'ForeArm': s + 'Hand',
                      s + 'Hand': s + 'Finger3Proximal', s + 'Thigh': s + 'Shin', s + 'Shin': s + 'Foot', s + 'Foot': s + 'Toe'})
SRC_BONES = ['Hips', 'Spine1', 'Spine2', 'Spine3', 'Spine4', 'Neck', 'Head'] + [
    s + p for s in ('Left', 'Right') for p in ('Shoulder', 'Arm', 'ForeArm', 'Hand', 'Finger3Proximal', 'Thigh', 'Shin', 'Foot', 'Toe')]

# عظمتنا <- عظمة المصدر، والطريقة: delta = نفس تغير الدوران، swing = نعدل اتجاه الراحة أول
MAP = {'Body': ('Hips', 'delta'), 'Hips': ('Spine1', 'delta'), 'Abdomen': ('Spine2', 'delta'), 'Torso': ('Spine3', 'delta'),
       'Chest': ('Spine4', 'delta'), 'Neck': ('Neck', 'delta'), 'Head': ('Head', 'delta')}
for t, s in (('L', 'Left'), ('R', 'Right')):
    MAP.update({f'Shoulder.{t}': (s + 'Shoulder', 'delta'), f'UpperArm.{t}': (s + 'Arm', 'swing'),
                f'LowerArm.{t}': (s + 'ForeArm', 'swing'), f'Wrist.{t}': (s + 'Hand', 'swing'),
                f'UpperLeg.{t}': (s + 'Thigh', 'swing'), f'LowerLeg.{t}': (s + 'Shin', 'swing'), f'Foot.{t}': (s + 'Foot', 'delta')})


def log(*a):
    print('[mocap]', *a, flush=True)


def find_files():
    """رقم المقطع -> ملف FBX بهيكل Rokoko."""
    out = {}
    if A.files:
        for kv in A.files.split(','):
            k, v = kv.split('=', 1); out[k] = v
        return out
    for d, _, fs in os.walk(A.pack):
        if 'Rokoko' not in d: continue
        for f in fs:
            m = re.match(r'(\d\d)_.*\.fbx$', f, re.I)
            if m: out[m.group(1)] = os.path.join(d, f)
    return out


def import_source(path):
    before = set(bpy.data.objects)
    before_actions = set(bpy.data.actions)
    bpy.ops.import_scene.fbx(filepath=path, automatic_bone_orientation=False)
    new = [o for o in bpy.data.objects if o not in before]
    arm = next(o for o in new if o.type == 'ARMATURE')
    for o in new:
        # المجسمات تبطئ التقييم. الفراغات (Empty) نخليها: ممكن تكون أب الهيكل وفيها تحويل الوحدات والمحاور
        if o.type == 'MESH': bpy.data.objects.remove(o, do_unlink=True)
    bpy.context.view_layer.update()
    act = arm.animation_data.action if arm.animation_data else None
    if act is None:
        raise RuntimeError('source armature has no action')
    # ملفات Rokoko فيها حركات ثانية (للمجسمات وغيرها): نشيلها كلها إلا حركة الهيكل،
    # عشان ما تنصدّر مع حركاتنا (كل الحركات اللي في الملف تنصدّر) ولا يبقى منها شي
    for a in list(bpy.data.actions):
        if a not in before_actions and a is not act: bpy.data.actions.remove(a)
    return arm, act


def drop(arm):
    acts = [arm.animation_data.action] if arm.animation_data and arm.animation_data.action else []
    for a in acts: a.use_fake_user = False
    data = arm.data
    top = arm
    while top.parent: top = top.parent
    family = [top] + list(top.children_recursive)
    for o in family:
        if o is not arm: bpy.data.objects.remove(o, do_unlink=True)
    bpy.data.objects.remove(arm, do_unlink=True)
    bpy.data.armatures.remove(data)
    for a in acts:
        if a.name in bpy.data.actions: bpy.data.actions.remove(a)


class Clip:
    """عينات المصدر في العالم (متر): لكل عظمة دوران ومكان لكل إطار، والراحة، واتجاه العظمة في محاورها."""

    def __init__(self, arm, act, fps):
        scn = bpy.context.scene
        src_fps = scn.render.fps / scn.render.fps_base      # المستورد يضبطه على سرعة الملف
        f0, f1 = act.frame_range
        self.f0 = f0
        self.n = int(math.floor((f1 - f0) / src_fps * fps + 1e-6)) + 1
        self.fps = fps
        mw = arm.matrix_world
        names = [b for b in SRC_BONES if b in arm.pose.bones]
        missing = [b for b in SRC_BONES if b not in arm.pose.bones]
        if missing: log('source missing bones:', ','.join(missing))
        self.names = names
        self.rest_rot, self.rest_pos, self.dloc = {}, {}, {}
        for b in names:
            loc, rot, _ = (mw @ arm.data.bones[b].matrix_local).decompose()
            self.rest_rot[b] = rot; self.rest_pos[b] = loc
        for b in names:
            c = SRC_CHILD.get(b)
            if c in self.rest_pos and (self.rest_pos[c] - self.rest_pos[b]).length > 1e-4:
                d = (self.rest_pos[c] - self.rest_pos[b]).normalized()
                self.dloc[b] = self.rest_rot[b].inverted() @ d
            else:
                self.dloc[b] = Vector((0, 1, 0))
        self.rot = {b: [] for b in names}
        self.pos = {b: [] for b in names}
        for i in range(self.n):
            fr = self.f0 + i * src_fps / fps
            scn.frame_set(int(math.floor(fr)), subframe=fr - math.floor(fr))
            mw = arm.matrix_world.copy()
            for b in names:
                loc, rot, _ = (mw @ arm.pose.bones[b].matrix).decompose()
                self.rot[b].append(rot); self.pos[b].append(loc)
        # أول إطار في ملفات Rokoko وضعية ربط (T) بمكان ثاني: نشيل أي إطار في البداية يقفز منه الورك
        drop_n = 0
        def local(b, p, i, rest=False):
            if rest: return self.rest_rot[p].inverted() @ self.rest_rot[b]
            return self.rot[p][i].inverted() @ self.rot[b][i]
        pairs = [(b, p) for b, p in (('LeftArm', 'LeftShoulder'), ('RightArm', 'RightShoulder'), ('LeftForeArm', 'LeftArm'),
                                     ('RightForeArm', 'RightArm')) if b in self.rot and p in self.rot]
        def tpose(i):    # الذراعين بنفس وضعية الربط (T) نسبة لأكتافها (الاتجاه في العالم ممكن يختلف)
            return bool(pairs) and all(local(b, p, i).rotation_difference(local(b, p, 0, True)).angle < math.radians(10) for b, p in pairs)
        def jump(i):     # الورك أو مقدمة القدم ينقز بين إطارين (أسرع من 5 م/ث للورك)
            return (self.pos['Hips'][i + 1] - self.pos['Hips'][i]).length > 5.0 / fps or any(
                (self.pos[t][i + 1] - self.pos[t][i]).length > 25.0 / fps for t in ('LeftToe', 'RightToe') if t in self.pos)
        while self.n - drop_n > 3 and drop_n < int(0.5 * fps) and (jump(drop_n) or tpose(drop_n)):
            drop_n += 1
        if drop_n:
            for b in names:
                self.rot[b] = self.rot[b][drop_n:]; self.pos[b] = self.pos[b][drop_n:]
            self.n -= drop_n
            self.f0 += drop_n * src_fps / fps
        self.dropped = drop_n
        chain, o = [], arm
        while o.parent: o = o.parent; chain.append(o.type)
        log(f'source rig: parents={chain} world_scale={arm.matrix_world.to_scale().x:.4f} dropped_start_frames={drop_n} '
            f'samples={self.n} rest_hips={self.rest_pos["Hips"].z:.3f}')
        # الأرض: أدنى نقطة للقدم (5% الأقل) وفي الراحة
        lows = sorted(min(self.pos[self.toe(s)][i].z for s in ('Left', 'Right')) for i in range(self.n))
        self.ground = lows[max(0, int(0.05 * self.n) - 1)]
        self.rest_ground = min(self.rest_pos[s + k].z for s in ('Left', 'Right') for k in ('Foot', 'Toe') if s + k in self.rest_pos)

    def t(self, i):
        return i / self.fps

    def dir(self, b, i):
        return self.rot[b][i] @ self.dloc[b]

    def facing(self, i):
        """اتجاه الوجه الأفقي من الفخذين (يسار × فوق)."""
        if 'LeftThigh' in self.pos and 'RightThigh' in self.pos:
            left = self.pos['LeftThigh'][i] - self.pos['RightThigh'][i]
        else:
            left = self.rot['Hips'][i] @ Vector((1, 0, 0))
        left.z = 0
        f = left.cross(UP)
        f.z = 0
        return f.normalized() if f.length > 1e-6 else Vector((0, -1, 0))

    def rest_facing(self):
        left = self.rest_pos['LeftThigh'] - self.rest_pos['RightThigh']
        left.z = 0
        f = left.cross(UP); f.z = 0
        return f.normalized()

    def speed(self, b, i):
        j0, j1 = max(0, i - 1), min(self.n - 1, i + 1)
        return (self.pos[b][j1] - self.pos[b][j0]).length / max(1e-6, (j1 - j0) / self.fps)

    def toe(self, s):
        return s + 'Toe' if s + 'Toe' in self.pos else s + 'Foot'

    def leg_length(self, s):
        return (self.rest_pos[s + 'Shin'] - self.rest_pos[s + 'Thigh']).length + (self.rest_pos[s + 'Foot'] - self.rest_pos[s + 'Shin']).length


def heading(v):
    return math.degrees(math.atan2(v.x, -v.y))   # 0 = يواجه -Y


def peaks(values, fps, min_gap=0.3, top=3):
    idx = [i for i in range(1, len(values) - 1) if values[i] >= values[i - 1] and values[i] >= values[i + 1]]
    idx.sort(key=lambda i: -values[i])
    out = []
    for i in idx:
        if all(abs(i - j) / fps >= min_gap for j in out): out.append(i)
        if len(out) >= top: break
    return out


# ---------------------------------------------------------------- وصف رقمي (للتجربة، بدون بيانات حركة)
def analyze(key, clip, lines):
    n, fps = clip.n, clip.fps
    hz = [clip.pos['Hips'][i].z - clip.ground for i in range(n)]
    f_start = clip.facing(0)
    lat0 = UP.cross(f_start).normalized()        # يسار الممثل في البداية
    disp = clip.pos['Hips'][-1] - clip.pos['Hips'][0]
    path = sum((clip.pos['Hips'][i] - clip.pos['Hips'][i - 1]).length for i in range(1, n))
    travel = Vector((disp.x, disp.y, 0))
    lines.append(f"{key}: frames={n} dur={n / fps:.2f}s rest_hips={clip.rest_pos['Hips'].z - clip.rest_ground:.3f} ground={clip.ground:.3f} "
                 f"leg={clip.leg_length('Left'):.3f} hips_z[min={min(hz):.2f}@{hz.index(min(hz)) / fps:.2f} max={max(hz):.2f}] "
                 f"path={path:.2f} net_fwd={travel.dot(f_start):.2f} net_left={travel.dot(lat0):.2f}")
    # الاتجاه مقارنة بالسير (يتأكد إن حساب الوجه صح): متوسط ضرب السرعة الأفقية بالوجه
    agree, moving = 0.0, 0
    for i in range(1, n):
        v = clip.pos['Hips'][i] - clip.pos['Hips'][i - 1]; v.z = 0
        if v.length * fps > 1.0:
            agree += v.normalized().dot(clip.facing(i)); moving += 1
    hd = [heading(clip.facing(i)) for i in range(0, n, max(1, n // 12))]
    lines.append(f"  facing_vs_travel={agree / max(1, moving):.2f} (moving frames {moving}) heading_deg={[round(h) for h in hd]}")
    for s in ('Left', 'Right'):
        sp = [clip.speed(clip.toe(s), i) for i in range(n)]
        pk = peaks(sp, fps)
        hand = [clip.pos[s + 'Hand'][i].z - clip.ground for i in range(n)]
        hs = [clip.speed(s + 'Hand', i) for i in range(n)]
        lines.append(f"  {s}: toe_speed_peaks={[(round(sp[i], 1), round(i / fps, 2)) for i in pk]} "
                     f"hand_z_max={max(hand):.2f}@{hand.index(max(hand)) / fps:.2f} hand_speed_peaks={[(round(hs[i], 1), round(i / fps, 2)) for i in peaks(hs, fps)]}")
    step = max(1, n // 16)
    prof = []
    for i in range(0, n, step):
        rel = clip.pos['Hips'][i] - clip.pos['Hips'][0]
        prof.append((round(i / fps, 1), round(hz[i], 2), round(rel.dot(f_start), 1), round(rel.dot(lat0), 1), round(clip.speed('Hips', i), 1)))
    lines.append(f"  profile(t,hips_z,fwd,left,speed)={prof}")


# ---------------------------------------------------------------- اختيار النوافذ واللحظات
def tackle_window(clip):
    """التدخل: نفس قياس الركلة، بس الوجه = اتجاه القدم الممدودة لحظة الإصابة (الجسم جانبي والرجل قدام، مثل التدخل الحقيقي)."""
    w = kick_window(clip)
    c, side = w['key'], w['side']
    reach = clip.pos[clip.toe(side)][c] - clip.pos['Hips'][c]
    reach.z = 0
    if reach.length > 0.2:
        w['face'] = reach.normalized()
        log(f'tackle: foot reach {reach.length:.2f}m, turned {math.degrees(clip.facing(c).angle(w["face"])):.0f}deg from the chest')
    return w


def kick_window(clip):
    """لمس الكرة = أسرع لحظة لمقدمة القدم. أعلى نقطة للتحضير = القدم أبعد ما تكون ورا الورك قبلها."""
    best = None
    for s in ('Left', 'Right'):
        for i in range(min(int(0.3 * clip.fps), clip.n // 3), clip.n):
            v = clip.speed(clip.toe(s), i)
            if best is None or v > best[0]: best = (v, i, s)
    v, c, side = best
    f = clip.facing(c)
    rel = [(clip.pos[clip.toe(side)][i] - clip.pos['Hips'][i]).dot(f) for i in range(clip.n)]
    lo = max(0, c - int(0.6 * clip.fps))
    top = min(range(lo, c), key=lambda i: rel[i]) if c > lo else c
    start = max(0, top - int(0.15 * clip.fps))
    end = min(clip.n - 1, c + int(0.35 * clip.fps))
    log(f'kick: foot={side} toe_peak={v:.1f}m/s contact={c / clip.fps:.3f}s top={top / clip.fps:.3f}s window={start / clip.fps:.2f}-{end / clip.fps:.2f}s')
    return dict(start=start, end=end, key=c, face=f, marks=dict(top=top, contact=c), side=side)


def celebrate_window(clip, length=2.6):
    """من أول حركة واضحة (اليد أو الورك) لمدة طولها؛ الوجه = متوسط الاتجاه."""
    n, fps = clip.n, clip.fps
    act = [max(clip.speed('LeftHand', i), clip.speed('RightHand', i), 1.5 * clip.speed('Hips', i)) for i in range(n)]
    first = next((i for i in range(n) if act[i] > 1.6), 0)
    start = max(0, first - int(0.15 * fps))
    end = min(n - 1, start + int(length * fps))
    f = Vector((0, 0, 0))
    for i in range(start, end + 1): f += clip.facing(i)
    f.z = 0
    f = f.normalized() if f.length > 1e-6 else clip.facing(start)
    log(f'celebrate: window={start / fps:.2f}-{end / fps:.2f}s')
    return dict(start=start, end=end, key=start, face=f, marks={})


def save_window(clip):
    """الغطسة: أسرع لحظة جانبية للورك = نص الطيران؛ الانطلاق والهبوط = قبلها وبعدها لما السرعة الجانبية تهدى."""
    n, fps = clip.n, clip.fps
    skip = int(0.3 * fps)
    m = max(range(skip, n - 1), key=lambda i: clip.speed('Hips', i))
    pre = max(0, m - int(0.6 * fps))
    f = clip.facing(pre)
    left = UP.cross(f).normalized()
    lat = [(clip.pos['Hips'][i] - clip.pos['Hips'][pre]).dot(left) for i in range(n)]
    ls = [abs(lat[min(n - 1, i + 1)] - lat[max(0, i - 1)]) * fps / 2 for i in range(n)]
    take = m
    while take > max(0, m - int(0.8 * fps)) and ls[take] > 0.6: take -= 1
    land = m
    while land < min(n - 1, m + int(1.0 * fps)) and ls[land] > 0.6: land += 1
    if land - take < int(0.15 * fps): land = min(n - 1, take + int(0.45 * fps))
    lateral = lat[land] - lat[take]
    side = 'L' if lateral > 0 else 'R'
    start = max(0, take - int(0.2 * fps))
    end = min(n - 1, land + int(0.6 * fps))
    hz = max(clip.pos['Hips'][i].z for i in range(take, land + 1)) - clip.ground
    log(f'save: dives {side} lateral={abs(lateral):.2f}m peak_speed={clip.speed("Hips", m):.1f}m/s hips_max={hz:.2f}m '
        f'takeoff={take / fps:.2f}s land={land / fps:.2f}s window={start / fps:.2f}-{end / fps:.2f}s')
    return dict(start=start, end=end, key=start, face=f, marks=dict(takeoff=take, land=land), side=side, lateral=abs(lateral))


def cycle_window(clip):
    """دورة جري بالكورة: أطول جزء ثابت الاتجاه والسرعة، وطولها خطوتين (من ضربة قدم يسار للي بعدها)."""
    n, fps = clip.n, clip.fps
    half = int(0.25 * fps)
    best = None
    lz = [clip.pos[clip.toe('Left')][i].z for i in range(n)]
    for i in range(half, n - half):
        sp = clip.speed('Hips', i)
        if sp < 1.5: continue
        lows = [j for j in range(max(1, i - int(0.6 * fps)), min(n - 1, i + int(0.6 * fps))) if lz[j] <= lz[j - 1] and lz[j] < lz[j + 1]]
        for a in lows:
            for b in lows:
                period = (b - a) / fps
                if not (0.45 <= period <= 0.9): continue
                h0, h1 = heading(clip.facing(a)), heading(clip.facing(b))
                turn = abs((h1 - h0 + 180) % 360 - 180)
                if turn > 12: continue
                err = sum((clip.dir(bn, a) - clip.dir(bn, b)).length for bn in ('LeftThigh', 'RightThigh', 'LeftShin', 'RightShin', 'LeftArm', 'RightArm'))
                score = err + turn * 0.02
                if best is None or score < best[0]: best = (score, a, b, turn)
    if best is None:
        log('cycle: no steady stride found'); return None
    _, a, b, turn = best
    d = clip.pos['Hips'][b] - clip.pos['Hips'][a]; d.z = 0
    speed = d.length / ((b - a) / fps)
    blend = min(int(0.15 * fps), n - 1 - b)
    log(f'cycle: {a / fps:.2f}-{b / fps:.2f}s period={(b - a) / fps:.3f}s speed={speed:.2f}m/s turn={turn:.1f}deg loop_err={best[0]:.3f} blend={blend}')
    return dict(start=a, end=b + blend, key=a, face=d.normalized(), marks={}, speed=speed, loop=True, blend=blend, err=best[0])


# ---------------------------------------------------------------- الهيكل الهدف
class Target:
    def __init__(self, path):
        bpy.ops.import_scene.fbx(filepath=path, automatic_bone_orientation=False)
        self.arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
        for o in list(bpy.data.objects):
            if o is not self.arm: bpy.data.objects.remove(o, do_unlink=True)
        arm = self.arm
        err = max(abs(arm.matrix_world[r][c] - (1.0 if r == c else 0.0)) for r in range(4) for c in range(4))
        assert err < 1e-4, f'target armature must sit at the origin (off by {err})'
        self.bones = []
        def walk(b):
            self.bones.append(b.name)
            for c in b.children: walk(c)
        for b in arm.data.bones:
            if b.parent is None: walk(b)
        self.parent = {b.name: (b.parent.name if b.parent else None) for b in arm.data.bones}
        self.rest = {b.name: b.matrix_local.copy() for b in arm.data.bones}
        self.rrot = {k: m.to_quaternion() for k, m in self.rest.items()}
        self.rpos = {k: m.to_translation() for k, m in self.rest.items()}
        self.dloc = {k: Vector((0, 1, 0)) for k in self.rest}      # عظامنا: المحور Y على طول العظمة
        # الأصابع وعظام المساعدة: وضعها المحلي من أول إطار في حركة الوقوف (قبضة مرتاحة)
        idle = next((a for a in bpy.data.actions if a.name.endswith('|Idle')), None)
        self.idle_local = {}
        if idle:
            arm.animation_data.action = idle
            bpy.context.scene.frame_set(int(idle.frame_range[0]))
            for b in self.bones:
                pb = arm.pose.bones[b]
                self.idle_local[b] = pb.matrix_basis.to_quaternion()
        for a in list(bpy.data.actions): bpy.data.actions.remove(a)
        arm.animation_data_clear()
        self.leg = (self.rpos['UpperLeg.L'] - self.rpos['Foot.L']).length
        self.foot_z = self.rpos['Foot.L'].z
        for pb in arm.pose.bones: pb.rotation_mode = 'QUATERNION'

    def solve(self, clip, win, mirror=False, horizontal='smooth'):
        """يرجع لكل إطار: عظمة -> (دوران، مكان) في فضاء الهيكل."""
        fps = clip.fps
        frames = list(range(win['start'], win['end'] + 1))
        # لف أفقي: وجه المصدر في لحظة المفتاح -> -Y
        f = win['face']
        yaw = Quaternion(UP, math.atan2(f.x, -f.y)).inverted()
        piv = clip.pos['Hips'][win['key']].copy(); piv.z = 0
        Mx = Matrix.Diagonal((-1, 1, 1))

        def src_name(n):
            if not mirror: return n
            return 'Right' + n[4:] if n.startswith('Left') else 'Left' + n[5:] if n.startswith('Right') else n

        def q_of(qs, turn=yaw):
            q = turn @ qs
            if mirror: q = Quaternion((q.w, q.x, -q.y, -q.z))
            return q

        def p_of(p):
            p = yaw @ (p - piv)
            if mirror: p = Mx @ p
            return p

        def d_of(n):
            d = clip.dloc[src_name(n)]
            return Mx @ d if mirror else d

        # الراحة تنلف لحالها عشان تواجه -Y مثل راحة لاعبنا (وجهها غير وجه لحظة المفتاح)
        rf = clip.rest_facing()
        yaw_rest = Quaternion(UP, math.atan2(rf.x, -rf.y)).inverted()
        S0 = {n: q_of(clip.rest_rot[src_name(n)], yaw_rest) for n in clip.names}
        scale = self.leg / ((clip.leg_length('Left') + clip.leg_length('Right')) / 2)
        hips0 = clip.rest_pos['Hips'].z - clip.rest_ground
        # راحة لاعبنا المعدلة لكل عظمة
        T0 = {}
        for tb, (sb, how) in MAP.items():
            if sb not in S0:
                alt = {'Spine4': 'Spine3'}.get(sb)
                if alt in S0: sb = alt; MAP[tb] = (alt, how)
                else: continue
            r = self.rrot[tb]
            if how == 'swing':
                dt = (r @ self.dloc[tb]).normalized()
                ds = (S0[sb] @ d_of(sb)).normalized()
                r = dt.rotation_difference(ds) @ r
            T0[tb] = r
        # الحركة الأفقية للورك
        hx = [p_of(clip.pos[src_name('Hips')][i]) for i in frames]
        if horizontal == 'full':
            anchor = [Vector((h.x, h.y, 0)) for h in hx]
            if win.get('loop'):                       # الدورة: نشيل الخط المستقيم بس ونبقي التمايل
                n = len(hx)
                a0, a1 = Vector((hx[0].x, hx[0].y, 0)), Vector((hx[-1].x, hx[-1].y, 0))
                anchor = [a0.lerp(a1, i / max(1, n - 1)) for i in range(n)]
                mean = Vector((0, 0, 0))
                for h, a in zip(hx, anchor): mean += Vector((h.x - a.x, h.y - a.y, 0))
                mean /= n
                anchor = [a + mean for a in anchor]
        else:
            sigma = 0.25 * fps
            k = int(3 * sigma)
            anchor = []
            for i in range(len(hx)):
                acc, wsum = Vector((0, 0, 0)), 0.0
                for j in range(-k, k + 1):
                    jj = min(len(hx) - 1, max(0, i + j))
                    w = math.exp(-0.5 * (j / sigma) ** 2)
                    acc += Vector((hx[jj].x, hx[jj].y, 0)) * w; wsum += w
                anchor.append(acc / wsum)
        out = []
        for fi, i in enumerate(frames):
            W, H = {}, {}
            for b in self.bones:
                p = self.parent[b]
                if b in T0:
                    sb = MAP[b][0]
                    s_now = q_of(clip.rot[src_name(sb)][i])
                    W[b] = (s_now @ S0[sb].inverted()) @ T0[b]
                elif p is None:
                    W[b] = self.rrot[b]
                else:
                    local = self.idle_local.get(b, Quaternion())
                    W[b] = W[p] @ (self.rrot[p].inverted() @ self.rrot[b]) @ local
                if b == 'Body':
                    h = hx[fi]
                    rel = Vector((h.x - anchor[fi].x, h.y - anchor[fi].y, (h.z - (clip.ground - clip.rest_ground) - clip.rest_pos['Hips'].z)))
                    H[b] = self.rpos[b] + rel * scale
                elif b.startswith('Foot.') and 'LowerLeg' + b[4:] in H:
                    ll = 'LowerLeg' + b[4:]
                    H[b] = H[ll] + (W[ll] @ self.rrot[ll].inverted()) @ (self.rpos[b] - self.rpos[ll])
                elif p is None:
                    H[b] = self.rpos[b]
                else:
                    H[b] = H[p] + (W[p] @ self.rrot[p].inverted()) @ (self.rpos[b] - self.rpos[p])
            out.append((W, H))
        # الأرض: القدم المزروعة على ارتفاع الراحة، وبدون دخول تحت الأرض
        feet = [min(H['Foot.L'].z, H['Foot.R'].z) for _, H in out]
        srt = sorted(feet)
        c = srt[max(0, int(0.1 * len(srt)) - 1)] - self.foot_z
        if abs(c) > 0.15: log(f'ground shift {c:.3f} large; clamped'); c = max(-0.15, min(0.15, c))
        lift = [max(0.0, self.foot_z - (z - c)) for z in feet]
        sm = []
        for i in range(len(lift)):
            js = range(max(0, i - 2), min(len(lift), i + 3))
            sm.append(max(lift[j] for j in js))
        movers = [b for b in self.bones if b != 'Root' and not b.startswith('PT.')]
        for (W, H), dz in zip(out, sm):
            for b in movers: H[b] = H[b] + Vector((0, 0, dz - c))
        ground_err = max(0.0, max(self.foot_z - (z - c + d) for z, d in zip(feet, sm)))
        info = dict(scale=round(scale, 3), ground_shift=round(c, 3), max_lift=round(max(sm), 3), ground_err=round(ground_err, 3),
                    frames=len(out))
        return out, info

    def write(self, name, frames, fps):
        arm = self.arm
        act = bpy.data.actions.new(name)
        self.written = getattr(self, 'written', []) + [act]
        act.use_fake_user = True
        arm.animation_data_create()
        arm.animation_data.action = act
        keys = {b: ([[], [], []], [[], [], [], []]) for b in self.bones}
        prev = {}
        for fi, (W, H) in enumerate(frames):
            M = {b: Matrix.Translation(H[b]) @ W[b].to_matrix().to_4x4() for b in self.bones}
            for b in self.bones:
                p = self.parent[b]
                local_rest = self.rest[b] if p is None else self.rest[p].inverted() @ self.rest[b]
                rel = M[b] if p is None else M[p].inverted() @ M[b]
                basis = local_rest.inverted() @ rel
                loc, rot, _ = basis.decompose()
                if b in prev and prev[b].dot(rot) < 0: rot = -rot
                prev[b] = rot
                for k in range(3): keys[b][0][k] += [fi, loc[k]]
                for k in range(4): keys[b][1][k] += [fi, rot[k]]
        for b in self.bones:
            for prop, comps in (('location', keys[b][0]), ('rotation_quaternion', keys[b][1])):
                for k, co in enumerate(comps):
                    fc = act.fcurve_ensure_for_datablock(arm, f'pose.bones["{b}"].{prop}', index=k, group_name=b)
                    fc.keyframe_points.add(len(co) // 2)
                    fc.keyframe_points.foreach_set('co', co)
                    for kp in fc.keyframe_points: kp.interpolation = 'LINEAR'
                    fc.update()
        return act

    def export(self, path, fps):
        arm = self.arm
        # كل الحركات في الملف تنصدّر: نتأكد إنها حركاتنا المنقولة بس (ولا شي من ملفات الحزمة)
        ours = getattr(self, 'written', [])
        for a in list(bpy.data.actions):
            if a not in ours: bpy.data.actions.remove(a)
        assert len(bpy.data.actions) == len(ours), 'unexpected actions left before export'
        log(f'exporting {len(ours)} actions: ' + ', '.join(a.name for a in ours))
        scn = bpy.context.scene
        scn.render.fps = fps; scn.render.fps_base = 1
        arm.animation_data.action = None
        for pb in arm.pose.bones: pb.matrix_basis = Matrix.Identity(4)
        bpy.ops.object.select_all(action='DESELECT')
        arm.select_set(True); bpy.context.view_layer.objects.active = arm
        bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'ARMATURE'},
                                 add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True,
                                 bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
                                 apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
                                 axis_forward='-Z', axis_up='Y', use_armature_deform_only=True)


def main():
    files = find_files()
    log(f'{len(files)} source clips found')
    bpy.ops.wm.read_factory_settings(use_empty=True)
    fps = A.fps
    if A.analyze:
        lines = []
        for key in sorted(files):
            if key in ('04', '05', '06'): continue   # الشقلبات طويلة وما نحتاجها
            arm, act = import_source(files[key])
            clip = Clip(arm, act, fps)
            analyze(os.path.basename(files[key]).split('.')[0][:2] + ':' + re.sub(r'^\d\d_', '', os.path.splitext(os.path.basename(files[key]))[0]), clip, lines)
            drop(arm)
        open(A.analyze, 'w').write('\n'.join(lines) + '\n')
        print('\n'.join(lines))
        return

    tgt = Target(A.target)
    timings = dict(fps=fps, clips=[])
    def put(name, entry):
        entry = dict(name=name, **entry)
        timings['clips'] = [c for c in timings['clips'] if c['name'] != name] + [entry]
    def bake(name, key, picker, horizontal='smooth', mirror_also=None, use=None):
        if key not in files: log(f'{name}: clip {key} missing'); return None
        arm, act = import_source(files[key])
        clip = Clip(arm, act, fps)
        drop(arm)
        win = picker(clip)
        if win is None: return None
        res = {}
        variants = [(name, False)] + ([(mirror_also, True)] if mirror_also else [])
        for nm, mir in variants:
            frames, info = tgt.solve(clip, win, mirror=mir, horizontal=horizontal)
            tgt.write(nm, frames, fps)
            entry = dict(length=round((win['end'] - win['start']) / fps, 4))
            for mk, fr in win['marks'].items(): entry[mk] = round((fr - win['start']) / fps, 4)
            for extra in ('speed',):
                if extra in win: entry[extra] = round(win[extra] * info['scale'], 4)
            put(nm, entry)
            log(f'{nm}: {entry} {info}')
            res[nm] = (win, info)
        return res

    bake('Mocap_Shot', '09', kick_window)
    bake('Mocap_Pass', '08', kick_window)
    for k, nm in (('12', 'Mocap_Celebrate1'), ('13', 'Mocap_Celebrate2'), ('14', 'Mocap_Celebrate3')):
        bake(nm, k, celebrate_window)
    # الضربة (التدخل): اندفاعة القدم في مقطع الدفاع، نفس قياس الركلة (أسرع لحظة لمقدمة القدم)
    bake('Mocap_Tackle', '18', tackle_window)
    # الغطسة: نختار المقطع اللي فيه أبعد غطسة جانبية، ونعكسه للجهة الثانية
    best = None
    for k in ('15', '16', '17'):
        if k not in files: continue
        arm, act = import_source(files[k])
        clip = Clip(arm, act, fps); drop(arm)
        w = save_window(clip)
        if best is None or w['lateral'] > best[1]['lateral']: best = (k, w, clip)
    if best:
        k, w, clip = best
        own = 'Mocap_Save' + w['side']
        other = 'Mocap_Save' + ('R' if w['side'] == 'L' else 'L')
        log(f'save source: clip {k}')
        for nm, mir in ((own, False), (other, True)):
            frames, info = tgt.solve(clip, w, mirror=mir, horizontal='full')
            tgt.write(nm, frames, fps)
            entry = dict(length=round((w['end'] - w['start']) / fps, 4))
            for mk, fr in w['marks'].items(): entry[mk] = round((fr - w['start']) / fps, 4)
            put(nm, entry)
            log(f'{nm}: {entry} {info}')
    # الجري بالكورة: أحسن دورة من مقاطع المراوغة
    best = None
    for k in ('01', '02', '03'):
        if k not in files: continue
        arm, act = import_source(files[k])
        clip = Clip(arm, act, fps); drop(arm)
        w = cycle_window(clip)
        if w and w['speed'] >= 0.8 and (best is None or w['err'] < best[1]['err']): best = (k, w, clip)
    if best:
        k, w, clip = best
        log(f'dribble source: clip {k}')
        frames, info = tgt.solve(clip, w, horizontal='full')
        # دورة بدون قفزة: أول إطارات الدورة تمتزج من تكملة آخرها (اللي بعد نهاية الدورة) لبدايتها
        k = w['blend']
        period = len(frames) - k - 1                # الدورة نفسها (من بدايتها لقبل نهايتها بإطار)
        loop = frames[:period]
        for j in range(k):
            t = (j + 1) / (k + 1)
            We, He = frames[period + j]
            Ws, Hs = loop[j]
            Wb = {b: We[b].slerp(Ws[b], t) if We[b].dot(Ws[b]) >= 0 else (-We[b]).slerp(Ws[b], t) for b in Ws}
            Hb = {b: He[b].lerp(Hs[b], t) for b in Hs}
            loop[j] = (Wb, Hb)
        loop.append(loop[0])                        # آخر إطار = أول إطار
        frames = loop
        tgt.write('Mocap_Dribble', frames, fps)
        entry = dict(length=round(period / fps, 4), speed=round(w['speed'] * info['scale'], 4))
        put('Mocap_Dribble', entry)
        log(f'Mocap_Dribble: {entry} {info}')
    tgt.export(A.out, fps)
    json.dump(timings, open(A.timings, 'w'), indent=1)
    log(f'wrote {len(timings["clips"])} clips')


main()
