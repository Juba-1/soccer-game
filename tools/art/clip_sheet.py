# معاينة حركات شخصية من ملف FBX النهائي: 8 لقطات لكل حركة بالخامة، عشان نشوف التحويل قبل البناء.
# الاستخدام: python clip_sheet.py -- <model.fbx (وجنبه <model>_Color.png)> <out_dir>
import bpy,sys,math,os
from mathutils import Vector
f,out=sys.argv[-2],sys.argv[-1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=f)
sc=bpy.context.scene; sc.render.fps=24
arm=next(o for o in bpy.data.objects if o.type=='ARMATURE'); mesh=next(o for o in bpy.data.objects if o.type=='MESH')
img=bpy.data.images.load(f.replace('.fbx','_Color.png'))
mat=bpy.data.materials.new('m'); mat.use_nodes=True; t=mat.node_tree.nodes.new('ShaderNodeTexImage'); t.image=img
mat.node_tree.links.new(t.outputs[0],mat.node_tree.nodes['Principled BSDF'].inputs[0]); mesh.data.materials.clear(); mesh.data.materials.append(mat)
sc.render.engine='CYCLES'; sc.cycles.samples=6; sc.render.resolution_x=200; sc.render.resolution_y=240
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[1].default_value=1.4
cam=bpy.data.cameras.new('c'); co=bpy.data.objects.new('cam',cam); sc.collection.objects.link(co); sc.camera=co; cam.type='ORTHO'
ld=bpy.data.lights.new('l','SUN'); lo=bpy.data.objects.new('l',ld); sc.collection.objects.link(lo); lo.rotation_euler=(0.8,0.2,0.6); ld.energy=4
os.makedirs(out,exist_ok=True)
H=max((mesh.matrix_world@v.co).z for v in mesh.data.vertices)
print('ACTIONS',[(a.name,tuple(a.frame_range)) for a in bpy.data.actions])
for a in bpy.data.actions:
    arm.animation_data_create(); arm.animation_data.action=a
    if a.slots: arm.animation_data.action_slot=a.slots[0]
    s,e=[int(x) for x in a.frame_range]
    for i in range(8):
        fr=round(s+(e-s)*i/7); sc.frame_set(fr)
        # من قدام يمين (الشخصية تواجه -Y)
        co.location=(H*2.2,-H*2.6,H*0.75); co.rotation_euler=(math.radians(82),0,math.radians(40)); cam.ortho_scale=H*2.3
        sc.render.filepath=f"{out}/{a.name.split('|')[-1]}_{i}_{fr}.png"; bpy.ops.render.render(write_still=True)
