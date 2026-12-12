extends SceneTree
func _init():
	var a=load('res://character_lab/scripts/appearance/appearance.gd')
	var w=load('res://character_lab/scripts/wearables/wearables.gd')
	print('APPEARANCE_LOAD ',a!=null,' WEARABLES_LOAD ',w!=null)
	quit()
