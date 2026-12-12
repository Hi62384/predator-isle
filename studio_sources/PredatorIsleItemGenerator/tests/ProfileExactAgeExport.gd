extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/tests/fixtures/performance/ExactCurrentGenerator.gd")
const E=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MeshExporter.gd")
func _init():call_deferred("run")
func run():
 var result=G.generate(R.default_config("m1911"))
 if result.root==null:quit(1);return
 var path="res://studio_sources/PredatorIsleItemGenerator/reports/revision/performance/exactage_m1911.glb"
 var exported=E.export_mesh(result.root,path);result.root.free();G.clear_cache();await process_frame;await process_frame
 var doc=GLTFDocument.new();var state=GLTFState.new();var code=doc.append_from_file(path,state)
 var report={"export":exported,"import_error":code,"scope":"Exact texture reuse prototype export/reimport, not native visual review"}
 FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/performance/exactage_export.json",FileAccess.WRITE).store_string(JSON.stringify(report,"\t"));print(report);quit(0 if exported.get("ok",false) and code==OK else 1)
