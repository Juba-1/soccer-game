# معاينة GLB: يستورد ويصور من الأمام والجنب. الاستخدام: python render_glb.py in.glb out.png [anim] [frame]
import bpy, sys, math, mathutils
args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]
src, out = args[0], args[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
objs = [o for o in bpy.context.scene.objects if o.type == 'MESH' and o.visible_get()]
if len(args) > 2:
    arm = next(o for o in bpy.context.scene.objects if o.type == 'ARMATURE')
    act = bpy.data.actions.get(args[2])
    arm.animation_data_create(); arm.animation_data.action = act
    bpy.context.scene.frame_set(int(args[3]) if len(args) > 3 else 1)
dg = bpy.context.evaluated_depsgraph_get()
pts = []
for o in objs:
    e = o.evaluated_get(dg)
    pts += [e.matrix_world @ mathutils.Vector(c) for c in e.bound_box]
lo = mathutils.Vector([min(p[i] for p in pts) for i in range(3)]); hi = mathutils.Vector([max(p[i] for p in pts) for i in range(3)])
c = (lo + hi) / 2; size = max(hi - lo)
print('bounds', [round(v, 3) for v in lo], [round(v, 3) for v in hi])
scn = bpy.context.scene
scn.render.engine = 'CYCLES'; scn.cycles.device = 'CPU'; scn.cycles.samples = 24; scn.cycles.use_denoising = False
sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN')); scn.collection.objects.link(sun)
sun.data.energy = 3.5; sun.rotation_euler = (math.radians(50), math.radians(10), math.radians(30))
scn.render.resolution_x, scn.render.resolution_y = 900, 600
scn.world = bpy.data.worlds.new('w'); scn.world.use_nodes = True
bg = scn.world.node_tree.nodes['Background']; bg.inputs[0].default_value = (0.55, 0.6, 0.7, 1); bg.inputs[1].default_value = 0.8
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); scn.collection.objects.link(cam); scn.camera = cam
cam.data.type = 'ORTHO'; cam.data.ortho_scale = size * 1.25
d = mathutils.Vector((0.6, -1.0, 0.25)).normalized()
cam.location = c + d * size * 3
cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler()
scn.render.filepath = out
bpy.ops.render.render(write_still=True)
