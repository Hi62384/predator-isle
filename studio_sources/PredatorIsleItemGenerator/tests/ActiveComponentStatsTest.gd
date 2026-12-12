extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const S=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemStatCalculator.gd")
var errors=[]
func _init():call_deferred("run")
func run():
 var root=Node3D.new();var mesh=MeshInstance3D.new();var box=BoxMesh.new();box.size=Vector3(.1,.1,.1);mesh.mesh=box;mesh.set_meta("material_id","steel");mesh.set_meta("volume_m3",.001);root.add_child(mesh)
 var bp={"family":"tool","method":"procedural"}
 var cfg={"materials":{"head":"steel","guard":"gold"},"active_component_materials":[{"id":"blade","role":"blade","material_id":"steel"}],"public_family_id":"blade_weapon","quality":1.0,"condition":1.0}
 var steel=S.calculate(bp,cfg,root)
 cfg.materials.guard="softwood"
 var disabled=S.calculate(bp,cfg,root)
 if JSON.stringify(steel)!=JSON.stringify(disabled):errors.append("disabled material changed derived stats")
 cfg.active_component_materials[0].material_id="softwood";cfg.materials.head="softwood";mesh.set_meta("material_id","softwood")
 var wood=S.calculate(bp,cfg,root)
 if wood.mass_kg>=steel.mass_kg:errors.append("material density did not change actual component mass")
 if wood.task_effectiveness>=steel.task_effectiveness or wood.material_effective:errors.append("soft edge not penalized")
 if not steel.mass_sources.explicit_volume_components==1:errors.append("mass provenance missing")
 if not is_equal_approx(steel.stat_weighting.blade,1.0):errors.append("role weights not normalized")
 for value in [steel,wood,disabled]:
  for key in value:
   if value[key] is float and (not is_finite(value[key]) or value[key]<0):errors.append(["invalid stat",key,value[key]])
 cfg.erase("active_component_materials")
 var legacy=S.calculate(bp,cfg,root)
 if legacy.model!="gameplay_relative_v1" or legacy.has("stat_weighting"):errors.append("legacy path changed")
 mesh.remove_meta("volume_m3")
 cfg.active_component_materials=[{"id":"blade","role":"blade","material_id":"softwood"}]
 var measured=S.calculate(bp,cfg,root)
 if measured.mass_sources.triangle_volume_components!=1:errors.append("triangle volume provenance missing")
 root.free()
 var item=R.default_config("blade_weapon","knife");item.components.guard.enabled=false
 var base=G.generate(item)
 item.components.guard.material_id="gold"
 var changed=G.generate(item)
 if base.root==null or changed.root==null:errors.append("public pipeline generation failed")
 elif JSON.stringify(base.stats)!=JSON.stringify(changed.stats):errors.append("public disabled guard changed stats")
 for result in [base,changed]:
  if result.root!=null:result.root.free()
 var file=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/active_component_stats.json",FileAccess.WRITE);file.store_string(JSON.stringify({"errors":errors,"steel":steel,"wood":wood},"\t"));file.close()
 print("ACTIVE_COMPONENT_STATS ",errors);quit(0 if errors.is_empty() else 1)
