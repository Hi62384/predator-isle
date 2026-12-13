extends SceneTree
func _init():
 var H=load('res://character_lab/scripts/grooming/body_hair_masks.gd');var R=load('res://character_lab/scripts/grooming/body_hair_regions.gd')
 for i in 11:
  var im=H.generate(R.defaults(R.REGIONS[i]),i);im.clear_mipmaps();im.save_png('res://character_lab/assets/grooming/body_fields/'+R.REGIONS[i]+'.png')
 print('DEFAULT BODY FIELDS GENERATED');quit()
