extends SceneTree
func _initialize():
 for name in ['skin_young','skin_age','skin_young_normal','skin_age_normal','skin_regions','pigment_variation','skin_roughness']:
  for size in [512,1024]:
   var image=Image.load_from_file('res://character_lab/assets/appearance/'+name+'.png');image.resize(size,size,Image.INTERPOLATE_LANCZOS)
   assert(image.save_png('res://character_lab/assets/appearance/tiers/'+name+'_'+str(size)+'.png')==OK)
 print('Prepared offline skin texture tiers');quit()
