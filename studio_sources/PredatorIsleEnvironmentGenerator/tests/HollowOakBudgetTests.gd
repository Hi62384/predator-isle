extends SceneTree
const PG=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const DNA=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropDNA.gd")
func _initialize():call_deferred("run")
func run():
 var generator=PG.new();generator.prepare()
 var rows:Array=[];var failures:Array=[]
 for seed_value in [0,5,6,22,731,24681,785122]:
  for stage in ["young","mature","old_large"]:
   for q in 3:
    var definition=generator.definitions_by_id.tree_hollow_tree
    var dna=DNA.normalize({"seed":seed_value,"quality":q,"params":{"growth_stage":stage}})
    var payload=generator.generate(definition,dna)
    var result=generator.build_result(definition,dna,payload)
    if result.has("error"):failures.append({"seed":seed_value,"stage":stage,"quality":q,"error":result.error});continue
    var row={"seed":seed_value,"stage":stage,"quality":q,"triangles":result.triangles,"budget":result.metadata.performance_budget,"ports":payload.metadata.port_domain_violations,"parts":[]}
    for part in payload.parts:row.parts.append({"name":part.name,"triangles":part.indices.size()/3})
    rows.append(row)
    if row.ports>0 or row.budget.triangles_over_target:failures.append(row)
    result.node.free()
 FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/oak_taper097/hollow_budget_stage_stress.json",FileAccess.WRITE).store_string(JSON.stringify({"passed":failures.is_empty(),"rows":rows,"failures":failures,"tree_sha":FileAccess.get_sha256("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/TreeGenerator.gd"),"skin_sha":FileAccess.get_sha256("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/WoodyJunctionGeometry.gd")},"\t"))
 print("HOLLOW_STAGE_BUDGET ",rows.size()," failures ",failures.size())
 quit(0 if failures.is_empty() else 1)
