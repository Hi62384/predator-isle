extends SceneTree
const R=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd')
const G=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd')
const IO=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemIO.gd')
var errors=[];var exports=0;var records=[]
func _init():call_deferred('run')
func run():
 DirAccess.make_dir_recursive_absolute('res://studio_sources/PredatorIsleItemGenerator/reports/revision/repeating_exports')
 for family in ['traditional_crossbow','compound_crossbow']:
  var cfg=R.default_config(family,'repeating')
  for variant in range(3):
   var c=cfg.duplicate(true)
   if variant==1:
    c.attachments.bolt_magazine={'enabled':true,'socket_id':'repeating_feed_mount','definition_id':'bolt_magazine','parameters':{'capacity':12}};c.components.lever_reload.enabled=false;c.components.crank_reload.enabled=true
   elif variant==2:c.attachments.bolt_magazine=false;c.components.lever_reload.enabled=false
   var result=G.generate(c)
   if result.root==null:errors.append([family,variant,result.status,result.validation]);continue
   records.append({'family':family,'variant':variant,'generation_ms':result.generation_ms,'triangles':result.triangles,'cache_hit':result.get('cache_hit',false)})
   var path='res://studio_sources/PredatorIsleItemGenerator/reports/revision/repeating_exports/'+family+('' if variant==0 else '_variant'+str(variant))+'.glb';var exported=IO.export_item(result,path)
   if not exported.get('ok',false):errors.append([family,variant,exported])
   else:exports+=1
   var config_path=path.get_basename()+'.item.json';var saved=IO.save_config(c,config_path);var loaded=IO.load_config(config_path)
   if saved!=OK or loaded.has('error'):errors.append([family,variant,'save/load'])
   var regenerated=G.generate(loaded)
   if regenerated.root==null or regenerated.triangles!=result.triangles:errors.append([family,variant,'regeneration'])
   if regenerated.root!=null:regenerated.root.free()
   if variant<2 and result.root.find_children('*','AnimationPlayer',true,false).is_empty():errors.append([family,variant,'missing illustrative animation'])
   result.root.free()
  var invalid=cfg.duplicate(true);invalid.components.lever_reload.enabled=true;invalid.components.crank_reload.enabled=true
  if G.validate(invalid).valid:errors.append([family,'incompatible reloads accepted'])
  R._ensure()
  for p in R._profiles[family]:
   if str(p.id)=='repeating':
    var backup=p.get('required_assets',[]).duplicate();p.required_assets=backup+['res://studio_sources/PredatorIsleItemGenerator/assets/modules/repeating_archery/ABSENT_TEST_ASSET.tscn'];G.clear_cache();var missing=G.generate(cfg)
    if missing.root!=null:errors.append([family,'missing exact module substituted']);missing.root.free()
    p.required_assets=backup
 var report=FileAccess.open('res://studio_sources/PredatorIsleItemGenerator/reports/revision/repeating_public.json',FileAccess.WRITE);report.store_string(JSON.stringify({'records':records,'exports':exports,'errors':errors},'\t'))
 G.clear_cache();print('REPEATING_PUBLIC ',exports,' exports ',errors);quit(0 if errors.is_empty() else 1)
