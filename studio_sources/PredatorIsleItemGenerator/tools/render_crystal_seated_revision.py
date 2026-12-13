import bpy,math
from pathlib import Path
from mathutils import Vector
P=Path(__file__).resolve().parents[1]
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
items=['high_intensity_defensive_lamp','protective_light_perimeter_modules','alien_contamination_detector','resonance_scanner']
for i,id in enumerate(items):
 before=set(bpy.data.objects);bpy.ops.import_scene.gltf(filepath=str(P/'assets/crystal'/f'{id}.glb'))
 objects=set(bpy.data.objects)-before
 parent=bpy.data.objects.new(id+'_display',None);bpy.context.collection.objects.link(parent)
 for ob in objects:
  if ob.parent is None:ob.parent=parent
 # Blender importer converts Y up back to Z up.
 meshes=[o for o in objects if o.type=='MESH']; corners=[o.matrix_world@Vector(c) for o in meshes for c in o.bound_box]
 lo=Vector(tuple(min(c[j] for c in corners) for j in range(3)));hi=Vector(tuple(max(c[j] for c in corners) for j in range(3)))
 sc=.60/max(hi.z-lo.z,.15)
 parent.scale=(sc,sc,sc);parent.location=(i*1.05,0,-lo.z*sc)
 bpy.ops.object.text_add(location=(i*1.05-.25,0-.25,.005));t=bpy.context.object;t.data.body=id.replace('_',' ').upper();t.data.size=.052;t.rotation_euler=(0,0,0)
 mat=bpy.data.materials.new('Label');mat.diffuse_color=(.6,.65,.65,1);t.data.materials.append(mat)
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.015));m=bpy.data.materials.new('Ground');m.use_nodes=True;m.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(.045,.055,.065,1);m.node_tree.nodes.get('Principled BSDF').inputs['Roughness'].default_value=.8;bpy.context.object.data.materials.append(m)
for loc,power,size in [((0,-3,4),500,4),((3,1,3),400,3),((-3,1,2),200,3)]:
 bpy.ops.object.light_add(type='AREA',location=loc);l=bpy.context.object;l.data.energy=power;l.data.shape='DISK';l.data.size=size;l.rotation_euler=(Vector((.5,.4,.25))-l.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add(location=(2.6,-5,2.1));cam=bpy.context.object;cam.rotation_euler=(Vector((1.6,0,.3))-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.type='ORTHO';cam.data.ortho_scale=4.6;bpy.context.scene.camera=cam
scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.device='CPU';scene.cycles.samples=32;scene.cycles.use_denoising=False;scene.render.resolution_x=1000;scene.render.resolution_y=550;scene.render.resolution_percentage=100;scene.world.color=(.2,.2,.2);scene.view_settings.view_transform='AgX';scene.render.filepath=str(P/'reports/crystal_seated_revision_render.png');bpy.ops.render.render(write_still=True)
