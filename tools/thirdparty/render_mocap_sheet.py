# صور فحص للحركات المنقولة على لاعبنا (مو ملفات الحركة نفسها): لكل مقطع شريط إطارات من قدام ومن الجنب.
# يشتغل على CPU (Cycles) بدون شاشة. الاستخدام:
#   python render_mocap_sheet.py -- <Footballer.fbx> <FootballerMocap.fbx> <timings.json> <out_dir>
import bpy, sys, os, json, math

tgt, mocap, timings, out_dir = sys.argv[sys.argv.index('--') + 1:]
T = json.load(open(timings))
os.makedirs(out_dir, exist_ok=True)


def times_for(name, c):
    L = c['length']
    if 'contact' in c:
        k = c['contact']; top = c.get('top', 0)
        return [0, top, (top + k) / 2, k, min(L, k + 0.15), L]
    if 'land' in c:
        return [0, c['takeoff'], (c['takeoff'] + c['land']) / 2, c['land'], min(L, c['land'] + 0.3), L]
    return [L * i / 5 for i in range(6)]


for c in T['clips']:
    name = c['name']
    for view in ('front', 'side'):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=tgt, automatic_bone_orientation=False)
        arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
        meshes = [o for o in bpy.data.objects if o.type == 'MESH' and o.name in ('Shirt', 'Shorts', 'Boots', 'Head_Casual')]
        for o in bpy.data.objects:
            if o.type == 'MESH' and o not in meshes: bpy.data.objects.remove(o)
        before, ba = set(bpy.data.objects), set(bpy.data.actions)
        bpy.ops.import_scene.fbx(filepath=mocap, automatic_bone_orientation=False)
        act = next(a for a in bpy.data.actions if a not in ba and a.name.split('|')[-1] == name)
        for o in list(bpy.data.objects):
            if o not in before: bpy.data.objects.remove(o)
        arm.animation_data.action = act
        if arm.animation_data.action_slot is None and act.slots: arm.animation_data.action_slot = act.slots[0]
        scn = bpy.context.scene
        scn.render.fps = T['fps']
        times = times_for(name, c)
        step = 1.5
        for k, t in enumerate(times):
            scn.frame_set(int(1 + t * T['fps']))
            dg = bpy.context.evaluated_depsgraph_get()
            for o in meshes:
                me = bpy.data.meshes.new_from_object(o.evaluated_get(dg))
                cp = bpy.data.objects.new(f'{o.name}_{k}', me); scn.collection.objects.link(cp)
                cp.matrix_world = o.matrix_world.copy()
                if view == 'front': cp.location.x += k * step
                else: cp.location.y -= k * step
        for o in meshes: o.hide_render = True
        w = (len(times) - 1) * step
        bpy.ops.mesh.primitive_plane_add(size=1)
        pl = bpy.context.active_object
        pl.scale = (w + 4, w + 4, 1)
        pl.location = (w / 2, 0, 0) if view == 'front' else (0, -w / 2, 0)
        cam_d = bpy.data.cameras.new('c'); cam_d.type = 'ORTHO'; cam_d.ortho_scale = w + 1.8
        cam = bpy.data.objects.new('c', cam_d); scn.collection.objects.link(cam); scn.camera = cam
        if view == 'front':
            cam.location = (w / 2, -9, 1.0); cam.rotation_euler = (math.radians(90), 0, 0)
        else:
            cam.location = (9, -w / 2, 1.0); cam.rotation_euler = (math.radians(90), 0, math.radians(90))
        sun = bpy.data.lights.new('s', 'SUN'); sun.energy = 4
        so = bpy.data.objects.new('s', sun); scn.collection.objects.link(so); so.rotation_euler = (math.radians(50), 0, math.radians(-30))
        world = bpy.data.worlds.new('w'); world.color = (0.45, 0.5, 0.55); scn.world = world
        scn.render.engine = 'CYCLES'; scn.cycles.device = 'CPU'; scn.cycles.samples = 8; scn.cycles.use_denoising = False
        scn.render.resolution_x = 220 * len(times); scn.render.resolution_y = 380
        scn.render.filepath = os.path.join(out_dir, f'{name}_{view}.png')
        bpy.ops.render.render(write_still=True)
print('sheets done')
