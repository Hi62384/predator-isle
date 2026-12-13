extends SceneTree
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const IO=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemIO.gd")
var errors=[]
func _init():call_deferred("run")
func run():
 var good={"version":1,"generator_version":"0.1.0","blueprint_id":"knife","attachments":{"grip_wrap":false}}
 if not G.validate(good).valid:errors.append(["supported legacy rejected",G.validate(good)])
 var cases=[]
 for value in ["false",0,1,[],{},null]:
  var c=good.duplicate(true);c.attachments.grip_wrap=value;cases.append(c)
 for value in [99,1.5,"1",true]:
  var c=good.duplicate(true);c.version=value;cases.append(c)
 for value in ["999.0.0",1,false]:
  var c=good.duplicate(true);c.generator_version=value;cases.append(c)
 var unknown=good.duplicate(true);unknown.unrecognized_future_setting=true;cases.append(unknown)
 for c in cases:
  if G.validate(c).valid:errors.append(["malformed legacy accepted",c])
  if not G.normalize(c).is_empty():errors.append(["malformed normalization produced config",c])
  var path="user://malformed_legacy_fixture.item.json";FileAccess.open(path,FileAccess.WRITE).store_string(JSON.stringify({"format":"predator_isle_item_v1","config":c}))
  if not IO.load_config(path).has("error"):errors.append(["file load accepted malformed legacy",c])
 FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/legacy_input_validation.json",FileAccess.WRITE).store_string(JSON.stringify({"cases":cases.size(),"errors":errors},"\t"));print("LEGACY_INPUT_VALIDATION ",cases.size()," ",errors);quit(0 if errors.is_empty() else 1)
