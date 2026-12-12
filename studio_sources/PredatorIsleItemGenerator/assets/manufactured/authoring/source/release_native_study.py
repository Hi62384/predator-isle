"""Presentation/documentation only; geometry, UVs and materials remain untouched."""
import bpy,json
from pathlib import Path
from mathutils import Vector
P=Path(__file__).resolve().parents[1]/'realism_study';bpy.ops.wm.open_mainfile(filepath=str(P/'output'/'M1911_RealismStudy.blend'))
m=json.loads((P/'output'/'M1911_RealismStudy_manifest.json').read_text());mid=Vector([(a+b)/2 for a,b in zip(m['bounds_m']['min'],m['bounds_m']['max'])]);cam=bpy.context.scene.camera;cam.data.type='PERSP';cam.data.lens=85;cam.location=mid+Vector((1.3,-.58,.29)).normalized()*.72;cam.rotation_euler=(mid-cam.location).to_track_quat('-Z','Y').to_euler()
for tname in ['STUDY_README','QC_ENGINE_VALIDATION']:
 t=bpy.data.texts.get(tname) or bpy.data.texts.new(tname);t.clear();t.write((P/'output'/'M1911_Study_README.txt').read_text() if tname=='STUDY_README' else (P/'qa'/'engine_alignment.json').read_text())
preview=bpy.data.images.load(str(P/'output'/'M1911_Study_Preview.png'),check_existing=True);preview.name='NATIVE_STUDY_PREVIEW — user art approval pending';preview.pack()
for o in bpy.data.collections['STUDY_PHOTOGRAPHIC_STUDIO'].objects:o.hide_set(True)
bpy.ops.object.select_all(action='DESELECT');root=bpy.data.objects['M1911_RealismStudy__ROOT'];root.select_set(True);bpy.context.view_layer.objects.active=root
for screen in bpy.data.screens:
 for area in screen.areas:
  if area.type=='VIEW_3D':
   area.spaces.active.region_3d.view_location=mid;area.spaces.active.region_3d.view_distance=.36;area.spaces.active.region_3d.view_rotation=cam.rotation_euler.to_quaternion();area.spaces.active.shading.type='MATERIAL'
bpy.ops.wm.save_as_mainfile(filepath=str(P/'output'/'M1911_RealismStudy.blend'),compress=True)
print('NATIVE_PRESENTATION_SAVED',flush=True)
