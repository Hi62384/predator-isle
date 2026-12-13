"""Extract original exterior art by explicit semantic names; never rebuild full stations."""
import bpy,json,hashlib
from pathlib import Path
from mathutils import Vector
R=Path(__file__).resolve().parents[1];OUT=R/'assets/modules/stations';OUT.mkdir(parents=True,exist_ok=True)
SPECS={
 'sewing_top':('sewing_station',.8025,['Cast sewing machine body','Draped cloth under needle','Handwheel','Handwheel column bearing','Handwheel hub','Handwheel seated axle','Handwheel spoke','Inset identification plate','Polished needle plate','Presser foot','Seated spool pin','Thread spool','Visual needle bar']),
 'sewing_treadle':('sewing_station',0,['Foot treadle','Pedal axle support bracket','Supported treadle pedal axle','Treadle cast side left','Treadle cast side right','Treadle drive wheel','Treadle opening rail','Treadle wheel bearing bracket','Treadle wheel seated axle','Wheel spoke']),
 'armor_top':('armor_assembly_bench',.8575000166893005,['Contoured hammer handle','Form securing belt','Hammer forged head','Loose broad rivet','Padded torso assembly form','Rivet sorting tray bottom','Rivet sorting tray end','Rivet sorting tray side','Shaped protective panel blank','Torso form stand']),
 'anvil_top':('anvil_station',.60,['Base retaining bolt','Contoured hammer handle','Forged anvil body and heel','Hammer forged head','Hardened working face','Rounded tapering horn']),
 'processing_top':('resource_processing_station',.75,['Crank hand grip','Crank spoke','Crank wheel','Enclosed processing drum','Flared feed hopper','Hopper rim']),
 'processing_tray':('resource_processing_station',.424,['Graded collection tray bottom','Graded collection tray end','Graded collection tray side']),
 'forge_upper':('forge',.60,['Coal bed support','Cold coal','Fire bowl rim bottom','Fire bowl rim end','Fire bowl rim side','Front tool rest','Hood lip reinforcement','Hood rear support','Sheet metal extraction hood','Square chimney neck']),
 'forge_blower':('forge',.23,['Blower housing seam','Decorative blower housing','Gauge bezel','Gauge pointer','Gauge recessed dial']),
}
records=[];source_hashes={}
for module,(source,mount,prefixes) in SPECS.items():
 path=R/'assets/stations'/f'{source}.blend';source_hashes[str(path)]=hashlib.sha256(path.read_bytes()).hexdigest()
 bpy.ops.wm.open_mainfile(filepath=str(path));selected=[]
 for o in list(bpy.context.scene.objects):
  base=o.name.rsplit('.',1)[0] if o.name.rsplit('.',1)[-1].isdigit() else o.name
  if o.type=='MESH' and base in prefixes:selected.append(o)
 for prefix in prefixes:assert any(o.name==prefix or o.name.startswith(prefix+'.') for o in selected),(module,prefix)
 for o in selected:
  matrix=o.matrix_world.copy();o.parent=None;o.matrix_world=matrix;o.location.z-=mount
 for o in list(bpy.context.scene.objects):
  if o not in selected:bpy.data.objects.remove(o,do_unlink=True)
 bpy.context.view_layer.update()
 points=[o.matrix_world@v.co for o in selected for v in o.data.vertices]
 bounds=[[min(p[i] for p in points) for i in range(3)],[max(p[i] for p in points) for i in range(3)]]
 root=bpy.data.objects.new(module,None);bpy.context.collection.objects.link(root)
 root['source_asset']=source;root['mount_plane_y']=0.;root['authored_module']=True
 for o in selected:o.parent=root;o['component_id']='functional_module';o['preserve_authored_materials']=True
 output=OUT/f'{module}.glb';bpy.ops.export_scene.gltf(filepath=str(output),export_format='GLB',export_apply=True,export_yup=True,export_extras=True,export_materials='EXPORT')
 records.append({'id':module,'source':source,'source_sha256':source_hashes[str(path)],'source_mount_z':mount,'names':[o.name for o in selected],'bounds_blender':bounds,'path':str(output.relative_to(R)),'sha256':hashlib.sha256(output.read_bytes()).hexdigest()})
for path,sha in source_hashes.items():assert hashlib.sha256(Path(path).read_bytes()).hexdigest()==sha
(OUT/'manifest.json').write_text(json.dumps({'modules':records,'original_sources_unchanged':True},indent=2));print('STATION_MODULE_EXTRACTION_PASS',len(records))
