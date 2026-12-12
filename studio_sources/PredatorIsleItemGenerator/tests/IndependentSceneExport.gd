extends SceneTree
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const IO=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemIO.gd")
var failures:Array=[]
var rows:Array=[]
func _init()->void:call_deferred("run")
func check(b:bool,s:String)->void:
 if not b:failures.append(s);printerr(s)
func scan(n:Node,refs:Array)->void:
 check(not n.has_meta("preview_only"),"No preview-only node exported")
 for c in n.get_children():scan(c,refs)
 if n is MeshInstance3D:
  for s in n.mesh.get_surface_count():
   var m=n.get_active_material(s)
   if m is StandardMaterial3D:
    for property in m.get_property_list():
     var value=m.get(property.name)
     if value is Texture2D:
      refs.append({"class":value.get_class(),"path":value.resource_path})
      check(not value is CompressedTexture2D,"Export still has externally loaded compressed texture")
func run()->void:
 for id in ["axe","flashlight","crystal_housing"]:
  var result=G.generate(R.default_config(id))
  var path=ProjectSettings.globalize_path("res://studio_sources/PredatorIsleItemGenerator/reports/independent/"+id+"_portable.tscn")
  var exported=IO.export_item(result,path)
  check(exported.get("ok",false),id+" TSCN export")
  var tri=result.triangles;result.root.free()
  if not exported.get("ok",false):continue
  var txt=FileAccess.get_file_as_string(path)
  check(not txt.contains("res://studio_sources/PredatorIsleItemGenerator/assets/"),id+" contains original assets path")
  check(not txt.contains(".godot/imported/"),id+" contains original import path")
  var packed=ResourceLoader.load(path,"PackedScene",ResourceLoader.CACHE_MODE_IGNORE)
  check(packed is PackedScene,id+" TSCN independent parse")
  var refs:Array=[]
  if packed is PackedScene:
   var root=packed.instantiate();scan(root,refs)
   check(G.triangle_count(root)==tri,id+" preserves triangles")
   root.free()
  rows.append({"id":id,"bytes":exported.bytes,"textures":refs})
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/independent/scene_export.json",FileAccess.WRITE);f.store_string(JSON.stringify({"failures":failures,"items":rows},"\t"));f.close()
 print("SCENE EXPORT ",rows.size()," failures ",failures.size());quit(0 if failures.is_empty() else 1)
