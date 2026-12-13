extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const S=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemStatCalculator.gd")
var errors=[];var checks=0
func _init():call_deferred("run")
func signature(root:Node)->String:
 var values=[]
 for n in root.find_children("*","MeshInstance3D",true,false):
  values.append([str(n.name),n.transform])
  for i in n.mesh.get_surface_count():
   var m=n.get_active_material(i)
   if m is StandardMaterial3D:values.append([m.albedo_color,m.metallic,m.roughness,m.emission_enabled,m.emission_energy_multiplier,m.albedo_texture.resource_path if m.albedo_texture else ""])
 return var_to_bytes(values).hex_encode().sha256_text()
func run():
 for family in ["powered_light","electronic_crystal_device"]:
  for profile in R.profiles(family):
   var base=R.default_config(family,str(profile.id));var original=G.generate(base)
   if original.root==null:errors.append([profile.id,"default",original.validation.errors]);continue
   var before=signature(original.root);var original_size=S.bounds_of(original.root).size;original.root.free();checks+=1
   for size in [.85,1.15]:
    var cfg=base.duplicate(true);cfg.parameters.size=size;var result=G.generate(cfg)
    if result.root==null or S.bounds_of(result.root).size.distance_to(original_size*size)>.0001:errors.append([profile.id,"Assembly size does not scale consistently",size])
    if result.root:result.root.free()
    checks+=1
   for component in profile.components:
    for material in component.materials:
     var cfg=base.duplicate(true);cfg.components[component.id].material_id=material
     var result=G.generate(cfg)
     if result.root==null:errors.append([profile.id,component.id,material,result.validation.errors])
     elif component.id in ["housing","lens","power","functional_module"] and material!=component.default_material and signature(result.root)==before:errors.append([profile.id,component.id,material,"No visible material change"])
     if result.root:result.root.free()
     checks+=1
   for attachment in profile.attachments:
    var cfg=base.duplicate(true);cfg.attachments[attachment.id]=not bool(base.attachments[attachment.id]) if attachment.available else true
    var result=G.generate(cfg)
    if attachment.available:
     if result.root==null or signature(result.root)==before:errors.append([profile.id,attachment.id,"No actual attachment change"])
    elif result.root!=null or result.validation.valid:errors.append([profile.id,attachment.id,"Unsupported attachment not rejected"])
    if result.root:result.root.free()
    checks+=1
   if family=="powered_light":
    var cfg=base.duplicate(true);cfg.parameters.glow=1.5;var result=G.generate(cfg)
    if result.root==null or signature(result.root)==before:errors.append([profile.id,"Emitter glow did not change"])
    if result.root:result.root.free()
    checks+=1
 G.clear_cache();var report={"checks":checks,"errors":errors,"passed":errors.is_empty()};FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/device_public_test.json",FileAccess.WRITE).store_string(JSON.stringify(report,"\t"));print(report);quit(0 if errors.is_empty() else 1)
