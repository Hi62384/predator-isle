import bpy,json,sys
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1];OUT=ROOT/'output'
IDS=['PipePistol','ScrapRevolver','SingleShotSurvivalRifle','ScrapShotgun','Musket','Glock17','M1911','BerettaM9','SmithWesson686','DoubleBarrelShotgun','Remington870','Mossberg500','BoltActionHuntingRifle','LeeEnfield','WinchesterLeverActionRifle','MP5','AKM','M16A4']
bpy.ops.wm.open_mainfile(filepath=str(OUT/'Predator_Isle_Firearms_35.blend'));manifest=json.loads((OUT/'Predator_Isle_Firearms_35_manifest.json').read_text())
for r in manifest['weapons']:
    if r['id'] not in IDS:
        c=bpy.data.collections[r['id']]
        for obj in list(c.objects):bpy.data.objects.remove(obj,do_unlink=True)
        bpy.data.collections.remove(c)
byid={r['id']:r for r in manifest['weapons']};manifest['weapons']=[byid[i] for i in IDS]
manifest['title']='Predator Isle — Starter 18 priority firearm props';manifest['totals']={'weapons':18,'triangles':sum(r['triangles'] for r in manifest['weapons']),'meshes':sum(r['mesh_count'] for r in manifest['weapons'])}
for i,aid in enumerate(IDS):bpy.data.objects[aid+'__ROOT'].location=(0,(i%5)*1.7,(i//5)*.60)
(OUT/'Predator_Isle_Firearms_Starter18_manifest.json').write_text(json.dumps(manifest,indent=2))
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'Predator_Isle_Firearms_Starter18.blend'),compress=True)
print('STARTER_18_SAVED',flush=True)
