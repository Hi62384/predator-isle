import json,subprocess
from pathlib import Path
root=Path(__file__).resolve().parents[1];base=root/'reports/curated_actual_ui_096';rows={r['prop_id']:r for r in json.loads((base/'manifest.json').read_text())['records']};ids=['fungus_mushroom_clusters','fungus_shelf_fungi','insect_giant_termite_mounds','insect_cocoon_clusters','alien_alien_biomass_masses','alien_membrane_walls','debris_acorns','cave_flowstone']
for id in ids:
 r=rows[id];mn=r['bounds_min'];sz=r['bounds_size'];center=[mn[0]+sz[0]/2,-mn[2]-sz[2]/2,mn[1]+sz[1]/2];span=max(sz)*1.2;folder=base/'representative_views'/id;folder.mkdir(parents=True,exist_ok=True);views=[{'name':'whole_'+str(angle),'target':center,'span':span,'azimuth':angle,'elevation':17,'bare':False} for angle in [-55,125]];views.append({'name':'closeup','target':center,'span':span*.48,'azimuth':-55,'elevation':24,'bare':False});data={'glb':str(root/r['path'].removeprefix('res://')),'label':'Iterative actual UI preset '+id+'; not native Godot screenshot','ground':id not in ['alien_membrane_walls','cave_flowstone'],'resolution':650,'samples':16,'views':views};inp=folder/'input.json';inp.write_text(json.dumps(data,indent=2))
 with (folder/'render.log').open('w') as log:subprocess.run(['/usr/bin/blender','-b','--python-exit-code','1','-P',str(root/'tools/render_tree_closeups.py'),'--',str(inp),str(folder)],stdout=log,stderr=subprocess.STDOUT,check=True)
 assert all((folder/(v['name']+'.png')).is_file() for v in views)
 print('REPRESENTATIVE_RENDER',id,flush=True)
