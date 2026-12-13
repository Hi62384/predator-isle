extends SceneTree
const R=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd')
const G=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd')
var errors=[]
func _init():call_deferred('run')
func run():
 for profile in ['small','large','wall']:
  var cfg=R.default_config('torch',profile);var result=G.generate(cfg)
  if result.root==null:errors.append([profile,result.status]);continue
  for label in ['ContinuousFiberBundle','ContinuousTextileCovering']:
   var node=result.root.find_child(label,true,false)
   if node==null:errors.append([profile,label,'missing']);continue
   var mat=node.material_override as StandardMaterial3D
   if mat==null or not mat.get_meta('custom_surface',false) or mat.get_meta('surface_source','')!='torch_local_coarse_fabric':errors.append([profile,label,'local maps overwritten']);continue
   if mat.emission_enabled or mat.roughness<.8:errors.append([profile,label,'wrong textile response'])
   var image=mat.albedo_texture.get_image()
   if image.is_compressed():image.decompress()
   var sum=0.0;var count=0
   for y in range(0,image.get_height(),16):
    for x in range(0,image.get_width(),16):
     var pixel=image.get_pixel(x,y);sum+=(pixel.r+pixel.g+pixel.b)/3;count+=1
   if sum/count>.65 or sum/count<.12:errors.append([profile,label,'unexpected cloth brightness',sum/count])
  result.root.free()
 print('TORCH_SURFACE_CONTRACT ',errors);quit(0 if errors.is_empty() else 1)
