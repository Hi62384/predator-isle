extends SceneTree
const R=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd')
const G=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd')
const IO=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemIO.gd')
var errors=[]
func _init():call_deferred('run')
func run():
 DirAccess.make_dir_recursive_absolute('res://studio_sources/PredatorIsleItemGenerator/reports/revision/trap_exports')
 for profile in R.profiles('trap'):
  var cfg=R.default_config('trap',profile.id);var result=G.generate(cfg)
  if result.root==null:errors.append([profile.id,result.status,result.validation]);continue
  var exported=IO.export_item(result,'res://studio_sources/PredatorIsleItemGenerator/reports/revision/trap_exports/'+profile.id+'.glb')
  if not exported.get('ok',false):errors.append([profile.id,exported])
  var saved=IO.save_config(cfg,'res://studio_sources/PredatorIsleItemGenerator/reports/revision/trap_exports/'+profile.id+'.item.json')
  var loaded=IO.load_config('res://studio_sources/PredatorIsleItemGenerator/reports/revision/trap_exports/'+profile.id+'.item.json')
  if saved!=OK or loaded.has('error'):errors.append([profile.id,'save/load',saved,loaded])
  var loaded_result=G.generate(loaded)
  if loaded_result.root==null or loaded_result.triangles!=result.triangles:errors.append([profile.id,'round trip'])
  if loaded_result.root!=null:loaded_result.root.free()
  result.root.free()
  if profile.id=='cage':
   for a in profile.attachments:
    if a.available:cfg.attachments[a.id]=true
   for component in profile.components:
    if not component.required and component.get('available',true):cfg.components[component.id].enabled=true
   result=G.generate(cfg)
   if result.root==null:errors.append(['cage_full',result.status,result.validation])
   else:
    exported=IO.export_item(result,'res://studio_sources/PredatorIsleItemGenerator/reports/revision/trap_exports/cage_full.glb')
    if not exported.get('ok',false):errors.append(['cage_full',exported])
    result.root.free()
 G.clear_cache();print('TRAP_PUBLIC ',errors);quit(0 if errors.is_empty() else 1)
