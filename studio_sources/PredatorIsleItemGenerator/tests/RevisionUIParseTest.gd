extends SceneTree
func _init():
 var failures=[]
 for path in ["res://studio_sources/PredatorIsleItemGenerator/scripts/ui/Main.gd","res://studio_sources/PredatorIsleItemGenerator/tools/RevisionGallery.gd"]:
  var script=load(path)
  if script==null or not script.can_instantiate():failures.append(path)
 print("REVISION_UI_PARSE_FAILURES ",failures)
 quit(0 if failures.is_empty() else 1)
