import bpy, sys, math, mathutils
args = sys.argv[sys.argv.index('--') + 1:]
src, out = args
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
m = next(o for o in bpy.context.scene.objects if o.type == 'MESH')
m.rotation_mode = 'XYZ'
m.rotation_euler.z += math.radians(-90)
bpy.context.view_layer.update()
bpy.ops.object.select_all(action='DESELECT'); m.select_set(True); bpy.context.view_layer.objects.active = m
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
zs = [v.co.z for v in m.data.vertices]; lo, hi = min(zs), max(zs)
s = 1.86 / (hi - lo)
for v in m.data.vertices: v.co = mathutils.Vector((v.co.x * s, v.co.y * s, (v.co.z - lo) * s))
xs = [v.co.x for v in m.data.vertices]; ys = [v.co.y for v in m.data.vertices]
print('EXT x', round(min(xs), 3), round(max(xs), 3), 'y', round(min(ys), 3), round(max(ys), 3))
bpy.ops.wm.save_as_mainfile(filepath=out + '.blend')
scn = bpy.context.scene
scn.render.engine = 'CYCLES'; scn.cycles.device = 'CPU'; scn.cycles.samples = 12; scn.cycles.use_denoising = False
scn.world = bpy.data.worlds.new('w'); scn.world.use_nodes = True
scn.world.node_tree.nodes['Background'].inputs[1].default_value = 1.5
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); scn.collection.objects.link(cam); scn.camera = cam
cam.data.type = 'ORTHO'; cam.data.ortho_scale = 2.0          # 2 م عرضاً على 1000 بكسل = 500 بكسل/م
scn.render.resolution_x, scn.render.resolution_y = 1000, 1000
for name, loc, rot in (('front', (0, -5, 1.0), (math.radians(90), 0, 0)), ('side', (5, 0, 1.0), (math.radians(90), 0, math.radians(90)))):
    cam.location = loc; cam.rotation_euler = rot
    scn.render.filepath = f'{out}_{name}.png'; bpy.ops.render.render(write_still=True)
