# test: put the mesh on our rig in Blender, pose with the game's clips, render
import bpy,sys,numpy as np,math,os
from mathutils import Vector
cid=sys.argv[1]; mode=sys.argv[2] if len(sys.argv)>2 else 'poses'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath='/tmp/Footballer.fbx',automatic_bone_orientation=False)
rig=[o for o in bpy.data.objects if o.type=='ARMATURE'][0]
for o in [o for o in bpy.data.objects if o.type=='MESH']: bpy.data.objects.remove(o)
d=np.load(f'/tmp/char_{cid}.npz',allow_pickle=True)
J=d['joints']
# longer/shorter arms: move the joints only
bpy.context.view_layer.objects.active=rig; rig.select_set(True); bpy.ops.object.mode_set(mode='EDIT')
eb=rig.data.edit_bones
for b in eb: b.use_connect=False
for s,sg in(('L',1),('R',-1)):
    new={'UpperArm':J[0],'LowerArm':J[1],'Wrist':J[2]}
    dl={k:Vector((sg*v[0],v[1],v[2]))-eb[f'{k}.{s}'].head for k,v in new.items()}
    kids=[b for b in eb if b.name.endswith('.'+s) and b.name[:4] in('Inde','Midd','Ring','Pink','Thum')]
    for b in kids: b.head+=dl['Wrist']; b.tail+=dl['Wrist']
    for k in new: b=eb[f'{k}.{s}']; b.head+=dl[k]; b.tail+=dl[k]
rest={b.name:b.matrix_local.copy() for b in []}
bpy.ops.object.mode_set(mode='OBJECT')
local={b.name:(b.parent.matrix_local.inverted()@b.matrix_local) if b.parent else b.matrix_local.copy() for b in rig.data.bones}
me=bpy.data.meshes.new('Body'); v=d['rest']; f=d['f']
me.from_pydata([tuple(map(float,p)) for p in v],[],[tuple(map(int,t)) for t in f]); 
uvl=me.uv_layers.new(name='UVMap'); uv=d['uvl'].reshape(-1,2).copy(); uv[:,1]=1-uv[:,1]; uvl.data.foreach_set('uv',uv.reshape(-1)); me.validate()
for p in me.polygons: p.use_smooth=True
ob=bpy.data.objects.new('Painted_'+cid,me); bpy.context.scene.collection.objects.link(ob)
for i,n in enumerate(d['names']):
    g=ob.vertex_groups.new(name=str(n)); w=d['w'][:,i]
    for k in np.flatnonzero(w>1e-3): g.add([int(k)],float(w[k]),'REPLACE')
ob.parent=rig; mo=ob.modifiers.new('a','ARMATURE'); mo.object=rig
mat=bpy.data.materials.new('p'); mat.use_nodes=True; nt=mat.node_tree; im=nt.nodes.new('ShaderNodeTexImage'); im.image=bpy.data.images.load(f'/tmp/{cid}_paint.png')
bs=nt.nodes['Principled BSDF']; nt.links.new(im.outputs[0],bs.inputs['Base Color']); bs.inputs['Roughness'].default_value=.9
nt.links.new(im.outputs[0],bs.inputs['Emission Color']); bs.inputs['Emission Strength'].default_value=.45
me.materials.append(mat)
if mode=='export':
    out=sys.argv[3]; os.makedirs(out,exist_ok=True)
    for m_ in (mat,): bpy.data.materials.remove(m_)
    pm=bpy.data.materials.new('Painted'); me.materials.clear(); me.materials.append(pm)
    for a in list(bpy.data.actions): bpy.data.actions.remove(a)
    rig.animation_data_clear(); rig.data.pose_position='POSE'
    bpy.ops.object.select_all(action='DESELECT'); rig.select_set(True); ob.select_set(True); bpy.context.view_layer.objects.active=rig
    bpy.ops.export_scene.fbx(filepath=f'{out}/{cid}.fbx',use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,bake_anim=False,
        apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',mesh_smooth_type='OFF',use_armature_deform_only=True)
    from PIL import Image
    Image.open(f'/tmp/{cid}_paint.png').convert('RGB').save(f'{out}/{cid}_paint.jpg',quality=91)
    print('exported',cid,len(me.polygons)); sys.exit(0)
scn=bpy.context.scene; scn.render.engine='CYCLES'; scn.cycles.samples=10; scn.cycles.use_denoising=True; scn.view_settings.view_transform='Standard'
scn.render.resolution_x,scn.render.resolution_y=(560,640) if mode=='close' else (360,480); scn.render.threads_mode='FIXED'; scn.render.threads=2
sun=bpy.data.objects.new('s',bpy.data.lights.new('s','SUN')); scn.collection.objects.link(sun); sun.data.energy=2.2; sun.rotation_euler=(math.radians(48),math.radians(10),math.radians(-30))
scn.world=bpy.data.worlds.new('w'); scn.world.use_nodes=True; scn.world.node_tree.nodes['Background'].inputs[0].default_value=(.13,.15,.18,1)
cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); scn.collection.objects.link(cam); scn.camera=cam; cam.data.lens=50 if mode=='close' else 60
def aim(yaw,dist=3.9,h=1.25,lz=1.0):
    a=math.radians(yaw); p=Vector((math.sin(a)*dist,-math.cos(a)*dist,h)); cam.location=p; cam.rotation_euler=(Vector((0,0,lz))-p).to_track_quat('-Z','Y').to_euler()
rig.animation_data_create(); os.makedirs('/tmp/pp',exist_ok=True)
V=[('rest',None,1,0),('front','Idle',1,0),('side','Idle',1,90),('back','Idle',1,180),('q','Idle',10,35),('kick','Kick_Right',13,60),('run','Run',6,300),('punch','Punch_Right',9,330)]
if mode=='close': V=[('c1','Idle',10,35),('c2','Idle',10,-40),('c3','Run',6,80),('c4','Idle',1,180)]
if mode=='two': V=V[:5:4]+V[5:7]
for name,act,fr,yaw in V:
    if act is None: rig.animation_data.action=None; rig.data.pose_position='REST'
    else:
        rig.data.pose_position='POSE'; rig.animation_data.action=next(a for a in bpy.data.actions if a.name.split('|')[-1]==act)
    scn.frame_set(fr)
    aim(yaw,2.0 if mode=='close' else 3.9,lz=1.35 if mode=='close' else 1.0,h=1.9 if mode=='close' else 2.2 if name in('run','kick') else 1.25); scn.render.filepath=f'/tmp/pp/{cid}_{name}.png'; bpy.ops.render.render(write_still=True)
