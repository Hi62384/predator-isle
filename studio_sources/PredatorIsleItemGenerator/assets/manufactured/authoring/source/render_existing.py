"""Bounded representative renders of existing, unmodified saved assets."""
import bpy,sys,json,argparse
from pathlib import Path
from mathutils import Vector
p=argparse.ArgumentParser();p.add_argument('--blend',required=True);p.add_argument('--only',default='');p.add_argument('--samples',type=int,default=64);p.add_argument('--views',default='perspective,side');args=p.parse_args(sys.argv[sys.argv.index('--')+1:])
root=Path(__file__).resolve().parents[1];bpy.ops.wm.open_mainfile(filepath=args.blend);scene=bpy.context.scene
manifest=json.loads((Path(args.blend).parent/(Path(args.blend).stem+'_manifest.json')).read_text());records=manifest['weapons']
only=set(args.only.split(',')) if args.only else {r['id'] for r in records}
scene.render.engine='CYCLES';scene.cycles.device='CPU';scene.cycles.samples=args.samples;scene.cycles.use_denoising=False
scene.render.threads_mode='FIXED';scene.render.threads=2;scene.render.resolution_x=1200;scene.render.resolution_y=580;scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG';scene.render.image_settings.color_mode='RGBA';scene.render.film_transparent=True
camera=scene.camera
for record in records:
    if record['id'] not in only:continue
    aid=record['id'];r=bpy.data.objects[aid+'__ROOT'];old=r.location.copy();r.location=(0,0,0)
    for other in records:
        for obj in bpy.data.collections[other['id']].objects:obj.hide_render=(other['id']!=aid)
    b=record['bounds_m'];mid=Vector([(b['min'][k]+b['max'][k])*.5 for k in range(3)]);length=b['size'][1];height=b['size'][2]
    for kind,offset,scale in [('perspective',(2,-.5,.58),max(length*1.16,height*2.45,.28)),('side',(2,0,.04),max(length*1.12,height*2.4,.28))]:
        if kind not in args.views.split(','):continue
        camera.location=mid+Vector(offset);camera.rotation_euler=(mid-camera.location).to_track_quat('-Z','Y').to_euler();camera.data.ortho_scale=scale
        scene.render.filepath=str(root/'previews'/(aid+'_'+kind+'.png'));bpy.ops.render.render(write_still=True)
    r.location=old;print('RENDERED '+aid,flush=True)
print('RENDER_BATCH_COMPLETE',flush=True)
