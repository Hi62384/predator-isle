extends SceneTree
const Core=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
func _initialize():
	var core=Core.new();core.prepare()
	var payload=core.generate(core.definitions_by_id["tree_willow"],{"seed":785122,"quality":1,"detail":.65,"variation":.55,"weathering":.15,"params":{}})
	var wood=payload.parts[0];var vertices=[]
	for v in wood.vertices:vertices.append([v.x,v.y,v.z])
	FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/tree_rebuild/willow_support_payload.json",FileAccess.WRITE).store_string(JSON.stringify({"qa_spans":wood.get("_qa_spans",[]),"vertices":vertices,"indices":Array(wood.indices),"roots":wood.get("_qa_spray_roots",[]),"metadata":payload.metadata}))
	print("WILLOW_SUPPORT_ROOTS ",wood.get("_qa_spray_roots",[]).size());quit()
