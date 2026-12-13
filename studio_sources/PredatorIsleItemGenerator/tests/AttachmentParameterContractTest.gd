extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
var errors=[]
func _init():call_deferred("run")
func run():
 var cfg=R.default_config("axe","felling")
 var saved=R._profiles.duplicate(true)
 var slot=-1
 for i in R._profiles.axe.size():
  if R._profiles.axe[i].id=="felling":slot=i
 if slot<0:quit(1);return
 # Isolated compiler fixture, never published as an implemented geometry control.
 var attachments=R._profiles.axe[slot].attachments
 if attachments.is_empty():quit(1);return
 var id:String=str(attachments[0].id)
 attachments[0].available=true
 attachments[0].parameters=[{"id":"fixture_length","min":.02,"max":.2,"default":.08},{"id":"fixture_style","options":["closed","open"],"default":"closed"}]
 cfg.attachments[id]={"enabled":true,"definition_id":id,"socket_id":attachments[0].socket_id,"parameters":{"fixture_length":.12,"fixture_style":"open"}}
 if not G.validate(cfg).valid:errors.append(["valid bounded settings rejected",G.validate(cfg).errors])
 var backend_id:String=str(attachments[0].get("backend_attachment",id))
 var plan=G.design_plan(G.normalize(cfg))
 if plan.backend.attachment_settings[backend_id].fixture_length!=.12:errors.append("numeric setting lost")
 if plan.backend.attachment_settings[backend_id].fixture_style!="open":errors.append("enum setting lost")
 for value in [-1,1,"bad",INF]:
  var bad=cfg.duplicate(true);bad.attachments[id].parameters.fixture_length=value
  if G.validate(bad).valid:errors.append(["invalid numeric accepted",value])
 var bad=cfg.duplicate(true);bad.attachments[id].parameters.fixture_style="invented"
 if G.validate(bad).valid:errors.append("invalid enum accepted")
 bad=cfg.duplicate(true);bad.attachments[id].parameters.unknown=1
 if G.validate(bad).valid:errors.append("unknown parameter accepted")
 bad=cfg.duplicate(true);bad.attachments[id].definition_id="other"
 if G.validate(bad).valid:errors.append("wrong definition accepted")
 R._profiles=saved
 print("ATTACHMENT_PARAMETER_CONTRACT errors ",errors)
 quit(0 if errors.is_empty() else 1)
