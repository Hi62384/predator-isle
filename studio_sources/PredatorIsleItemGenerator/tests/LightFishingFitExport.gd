extends SceneTree
const R=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd')
const G=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd')
const IO=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemIO.gd')
func _init():call_deferred('run')
func run():
 var errors=[];DirAccess.make_dir_recursive_absolute('res://studio_sources/PredatorIsleItemGenerator/reports/revision/light_fishing_exports')
 for family in ['torch']:
  for profile in R.profiles(family):
   if profile.id not in ['small','wall']:continue
   var cfg=R.default_config(family,profile.id);var result=G.generate(cfg)
   if result.root==null:errors.append([family,profile.id,result.status,result.validation]);continue
   var path='res://studio_sources/PredatorIsleItemGenerator/reports/revision/light_fishing_exports/'+family+'_'+profile.id+'.glb';var exported=IO.export_item(result,path)
   if not exported.get('ok',false):errors.append([profile.id,exported])
   result.root.free()
 print('LIGHT_FISHING_PUBLIC_EXPORT ',errors);quit(0 if errors.is_empty() else 1)
