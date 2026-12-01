# معاينة: نفس الملف بأطقم مختلفة (يقلد اللي تسويه اللعبة وقت التشغيل)، بوضعيات مختلفة.
import bpy, sys, math, mathutils
args = sys.argv[sys.argv.index('--') + 1:]
blend, out = args[0], args[1]
looks = [  # (قميص، شورت، جوارب، رأس، بشرة، شعر، حارس؟، حركة، إطار)
    ((0.12, 0.33, 0.85), (1, 1, 1), (0.12, 0.33, 0.85), 'Head_Casual', (0.85, 0.66, 0.5), (0.2, 0.12, 0.07), False, 'Idle', 10),
    ((0.12, 0.33, 0.85), (1, 1, 1), (0.12, 0.33, 0.85), 'Head_Beard', (0.55, 0.38, 0.26), (0.08, 0.06, 0.05), False, 'Run', 5),
    ((0.08, 0.75, 0.7), (0.05, 0.05, 0.08), (0.08, 0.75, 0.7), 'Head_Neat', (0.75, 0.56, 0.42), (0.1, 0.07, 0.05), True, 'Idle_Neutral', 10),
    ((0.85, 0.18, 0.12), (0.08, 0.08, 0.1), (0.85, 0.18, 0.12), 'Head_Mohawk', (0.9, 0.72, 0.58), (0.9, 0.85, 0.2), False, 'Kick_Right', 14),
    ((0.85, 0.18, 0.12), (0.08, 0.08, 0.1), (0.85, 0.18, 0.12), 'Head_Hoodie', (0.42, 0.29, 0.2), (0.05, 0.04, 0.03), False, 'Run', 14),
    ((0.98, 0.78, 0.1), (0.08, 0.08, 0.1), (0.98, 0.78, 0.1), 'Head_Beach', (0.8, 0.6, 0.45), (0.35, 0.2, 0.1), True, 'Idle', 20),
]
scn = bpy.context.scene
for i, (shirt, shorts, socks, head, skin, hair, keeper, act, frame) in enumerate(looks):
    bpy.ops.wm.append(directory=blend + '/Collection/', filename='Collection') if False else None
    with bpy.data.libraries.load(blend) as (src, dst):
        dst.objects = list(src.objects)
    rig = None
    new = [o for o in dst.objects if o is not None]
    for o in new: scn.collection.objects.link(o)
    rig = next(o for o in new if o.type == 'ARMATURE')
    rig.location.x = i * 1.1
    for o in new:
        if o.type != 'MESH': continue
        o.parent = rig
        show = (o.name.startswith('Head_') and o.name.split('.')[0] == head) or (o.name.split('.')[0] in ('Shorts', 'Boots')) \
            or (o.name.split('.')[0] == ('KeeperShirt' if keeper else 'Shirt'))
        o.hide_render = not show
        cols = {'Shirt': shirt, 'Shorts': shorts, 'Socks': socks, 'ShortsTrim': shirt, 'Skin': skin, 'Hair': hair}
        for si, slot in enumerate(o.material_slots):
            base = slot.material.name.split('.')[0]
            m = slot.material.copy(); slot.link = 'OBJECT'; slot.material = m
            if base in cols: m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (*cols[base], 1)
    rig.animation_data_create(); rig.animation_data.action = bpy.data.actions[act]
    # كل لاعب بوضعيته: نثبت الإطار بنسخة الحركة
    a = rig.animation_data.action.copy(); rig.animation_data.action = a
    for fc in a.fcurves if hasattr(a, 'fcurves') else []:
        pass
    rig['frame'] = frame
scn.frame_set(1)
# ما نقدر نعطي كل هيكل إطار مختلف بسهولة: نستخدم NLA بإزاحة
for o in scn.objects:
    if o.type == 'ARMATURE':
        act = o.animation_data.action; o.animation_data.action = None
        tr = o.animation_data.nla_tracks.new(); st = tr.strips.new(act.name, 1, act)
        st.frame_start = 1; st.action_frame_start = o['frame']; st.action_frame_end = o['frame'] + 1
        st.scale = 1.0; st.extrapolation = 'HOLD'
scn.frame_set(1)
scn.render.engine = 'CYCLES'; scn.cycles.device = 'CPU'; scn.cycles.samples = 32; scn.cycles.use_denoising = False
sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN')); scn.collection.objects.link(sun)
sun.data.energy = 3.2; sun.rotation_euler = (math.radians(50), math.radians(8), math.radians(-25))
scn.world = bpy.data.worlds.new('w'); scn.world.use_nodes = True
scn.world.node_tree.nodes['Background'].inputs[0].default_value = (0.42, 0.5, 0.62, 1)
ground = bpy.data.objects.new('g', bpy.data.meshes.new('g')); scn.collection.objects.link(ground)
import bmesh; bm = bmesh.new(); bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=20); bm.to_mesh(ground.data)
gm = bpy.data.materials.new('grass'); gm.use_nodes = True; gm.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (0.13, 0.36, 0.14, 1)
ground.data.materials.append(gm)
scn.render.resolution_x, scn.render.resolution_y = 1600, 700
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); scn.collection.objects.link(cam); scn.camera = cam
cam.data.lens = 50
cx = (len(looks) - 1) * 1.1 / 2
cam.location = (cx, -8.5, 2.2); cam.rotation_euler = (math.radians(84), 0, 0)
scn.render.filepath = out
bpy.ops.render.render(write_still=True)
