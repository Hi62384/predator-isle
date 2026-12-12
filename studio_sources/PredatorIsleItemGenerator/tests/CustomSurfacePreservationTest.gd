extends SceneTree
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
var errors=[]
func _init():call_deferred("run")
func run():
 for override in [true,false]:
  var root=Node3D.new();var node=MeshInstance3D.new();root.add_child(node);node.mesh=BoxMesh.new();node.set_meta("uv_units","metres")
  var custom=M.make("canvas",1,731,1).duplicate();var tex=ImageTexture.create_from_image(Image.create(8,8,false,Image.FORMAT_RGBA8));custom.albedo_texture=tex;custom.set_meta("custom_surface",true);custom.set_meta("physical_tile_m",.02);custom.set_meta("physical_tile_m_uv",Vector2(.02,.02))
  if override:node.material_override=custom
  else:node.set_surface_override_material(0,custom)
  M.apply_workmanship(root,{"condition":1,"quality":1,"seed":731})
  var result=node.get_active_material(0)
  if result==custom:errors.append("Custom material not isolated")
  if result.albedo_texture!=tex or result.get_meta("material_id","")!="canvas":errors.append("Custom map/identity replaced")
  if result.uv1_scale.distance_to(Vector3(50,50,1))>.001:errors.append("Metric customUV not retained")
  result.roughness=.123
  if is_equal_approx(custom.roughness,.123):errors.append("Instance edit mutated source")
  root.free()
 FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/custom_surface_preservation.json",FileAccess.WRITE).store_string(JSON.stringify({"cases":2,"errors":errors},"\t"))
 print("CUSTOM_SURFACE errors ",errors);quit(0 if errors.is_empty() else 1)
