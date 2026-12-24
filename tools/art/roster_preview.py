# معاينة شخصيات القائمة (build_roster.py): لكل شخصية صور من قدام وجنب وورا + وضعيات (ركلة، جري، تدحرج/زحلقة)
# بألوان طقم فريقها (نفس اللي تسويه اللعبة تقريباً). Cycles على المعالج، صور صغيرة.
# الاستخدام: python roster_preview.py -- <FootballerKit.blend> <out_dir> [ids...]
# الصور تنحفظ <out_dir>/<id>_<view>.png، وتنجمع بعدين بـ tools/art/roster_sheet.py (Pillow).
import bpy, sys, math, os
from mathutils import Vector, Euler

args = sys.argv[sys.argv.index('--') + 1:]
blend, out = args[0], args[1]
only = args[2:]
bpy.ops.wm.open_mainfile(filepath=blend)
scn = bpy.context.scene
rig = bpy.data.objects['Footballer']
os.makedirs(out, exist_ok=True)

FIRE = {'Shirt': 0xFA343D, 'Shorts': 0x24182D, 'Socks': 0xDF243E, 'ShortsTrim': 0xFFC858, 'Boots': 0xFFF0CB, 'BootsTrim': 0xFFC858}
ICE = {'Shirt': 0x8FD6FF, 'Shorts': 0x1B2D4D, 'Socks': 0x2F86D6, 'ShortsTrim': 0xEAF8FF, 'Boots': 0xDCEBF7, 'BootsTrim': 0xEAF8FF}
# البشرة والشعر = CharacterRoster.cs (Fallback)
LOOKS = {
    'kindle': (FIRE, 0xC99470, 0x3A2416), 'flint': (FIRE, 0xE0B08C, 0x4A2E1C), 'magmo': (FIRE, 0xC99470, 0x1A1412),
    'sleet': (ICE, 0xE8BFA0, 0xDDEFFF), 'tundra': (ICE, 0xE8BFA0, 0xE8EEF5), 'rime': (ICE, 0xE0B08C, 0x9FD8FF),
}
def col(h): return (*(((h >> s) & 255) / 255.0 for s in (16, 8, 0)), 1)

def srgb_to_lin(c):
    return tuple((v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4) for v in c[:3]) + (1,)

def apply_look(cid):
    kit, skin, hair = LOOKS[cid]
    cols = dict(kit); cols['Skin'] = skin; cols['Hair'] = hair; cols['Eyebrows'] = hair
    for m in bpy.data.materials:
        base = m.name.split('.')[0]
        if base in cols and m.use_nodes:
            m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = srgb_to_lin(col(cols[base]))
        if base.startswith('FxGlow') and m.use_nodes:
            bsdf = m.node_tree.nodes['Principled BSDF']
            bsdf.inputs['Emission Color'].default_value = bsdf.inputs['Base Color'].default_value
            bsdf.inputs['Emission Strength'].default_value = 0.6

def show_only(cid):
    parts = [o for o in bpy.data.objects if o.type == 'MESH']
    acc = [o.name for o in parts if o.name.startswith(f'Acc_{cid}_')]
    replaced = {n.split('_', 2)[2] for n in acc}
    for o in parts:
        n = o.name
        if n.startswith('Head_'): vis = n == 'Head_' + cid.capitalize()
        elif n.startswith('Acc_'): vis = n in acc
        elif n == 'KeeperShirt': vis = False
        else: vis = n not in replaced
        o.hide_render = not vis

# الإضاءة والأرضية والكاميرا
scn.render.engine = 'CYCLES'; scn.cycles.device = 'CPU'; scn.cycles.samples = 24
scn.cycles.use_denoising = True
try: scn.cycles.denoiser = 'OPENIMAGEDENOISE'
except Exception: pass
scn.render.resolution_x, scn.render.resolution_y = 360, 480
scn.view_settings.view_transform = 'Standard'
scn.render.film_transparent = False
sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN')); scn.collection.objects.link(sun)
sun.data.energy = 3.4; sun.rotation_euler = (math.radians(48), math.radians(10), math.radians(-30))
fill = bpy.data.objects.new('fill', bpy.data.lights.new('fill', 'SUN')); scn.collection.objects.link(fill)
fill.data.energy = 1.1; fill.rotation_euler = (math.radians(70), 0, math.radians(150))
scn.world = bpy.data.worlds.new('w'); scn.world.use_nodes = True
scn.world.node_tree.nodes['Background'].inputs[0].default_value = (0.16, 0.18, 0.22, 1)
scn.world.node_tree.nodes['Background'].inputs[1].default_value = 1.0
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); scn.collection.objects.link(cam); scn.camera = cam
cam.data.lens = 60

def aim(target, yaw_deg, dist=4.6, height=1.15, look_z=0.95):
    a = math.radians(yaw_deg)
    pos = Vector((math.sin(a) * dist, -math.cos(a) * dist, height)) + Vector((target.x, target.y, 0))
    cam.location = pos
    d = Vector((target.x, target.y, look_z)) - pos
    cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()

rig.animation_data_create()
VIEWS = [  # (اسم، حركة، إطار، زاوية الكاميرا)
    ('front', 'Idle', 1, 0), ('side', 'Idle', 1, 90), ('back', 'Idle', 1, 180), ('three', 'Idle', 10, 35),
    ('kick', 'Kick_Right', 13, 60), ('run', 'Run', 6, 300), ('roll', 'Roll', 14, 80), ('punch', 'Punch_Right', 9, 330),
]
ids = only or [k for k in LOOKS if any(o.name.startswith(f'Acc_{k}_') for o in bpy.data.objects)]
for cid in ids:
    apply_look(cid); show_only(cid)
    for name, act, frame, yaw in VIEWS:
        a = bpy.data.actions.get(act) or next(x for x in bpy.data.actions if x.name.endswith(act))
        rig.animation_data.action = a
        scn.frame_set(frame)
        aim(Vector((0, 0, 0)), yaw, dist=4.2 if name in ("roll",) else 3.5, look_z=0.75 if name == 'roll' else 0.95)
        scn.render.filepath = os.path.join(out, f'{cid}_{name}.png')
        bpy.ops.render.render(write_still=True)
    print('[preview]', cid)
