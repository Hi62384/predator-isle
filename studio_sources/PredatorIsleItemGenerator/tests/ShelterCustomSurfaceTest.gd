extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
func _init():call_deferred("run")
func run():
 var errors=[];var cfg=R.default_config("bedroll","fur_bedroll");var a=G.generate(cfg);var b=G.generate(cfg)
 if a.root==null or b.root==null:errors.append("Generation failed")
 else:
  var aa=[];var bb=[]
  for pair in [[a.root,aa],[b.root,bb]]:
   for node in pair[0].find_children("*","MeshInstance3D",true,false):
    var mat=node.material_override
    if mat and mat.get_meta("custom_surface",false):pair[1].append(mat)
  if aa.is_empty() or bb.is_empty():errors.append("Custom fur material lost in public pipeline")
  else:
   if aa[0]==bb[0]:errors.append("Cross-instance mutable surface sharing")
   if aa[0].normal_texture==null or aa[0].albedo_texture==null:errors.append("Original nap maps missing")
   var old=bb[0].albedo_color;aa[0].albedo_color=Color.RED
   if bb[0].albedo_color!=old:errors.append("Mutating first instance changes second")
  a.root.free();b.root.free()
 print("SHELTER_CUSTOM_SURFACE errors ",errors);quit(0 if errors.is_empty() else 1)
