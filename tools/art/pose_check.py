import bpy, sys, math
args = sys.argv[sys.argv.index('--') + 1:]
blend, out = args
bpy.ops.wm.open_mainfile(filepath=blend)
rig = bpy.data.objects['Footballer']
scn = bpy.context.scene
scn.render.engine = 'CYCLES'; scn.cycles.device = 'CPU'; scn.cycles.samples = 16; scn.cycles.use_denoising = False
scn.world = bpy.data.worlds.new('w'); scn.world.use_nodes = True
scn.world.node_tree.nodes['Background'].inputs[0].default_value = (0.55, 0.6, 0.68, 1); scn.world.node_tree.nodes['Background'].inputs[1].default_value = 1.3
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); scn.collection.objects.link(cam); scn.camera = cam
cam.data.type = 'ORTHO'; cam.data.ortho_scale = 2.4
cam.location = (3.2, -4.2, 1.2); cam.rotation_euler = (math.radians(88), 0, math.radians(37))
scn.render.resolution_x, scn.render.resolution_y = 420, 520
rig.animation_data_create()
for i, (act, f) in enumerate([('Idle', 1), ('Run', 4), ('Run', 12), ('Kick_Right', 14), ('Punch_Right', 14), ('Death', 24)]):
    rig.animation_data.action = bpy.data.actions[act]; scn.frame_set(f)
    scn.render.filepath = f'{out}_{i}.png'; bpy.ops.render.render(write_still=True)
