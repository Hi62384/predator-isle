extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const I=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const IO=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemIO.gd")
const A=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ArcheryAttachments.gd")
const C=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ContactValidator.gd")
var errors=[];var records=[]
func _init():call_deferred("run")
func run():
 var count=0
 for family in ["traditional_bow","traditional_crossbow","compound_bow","compound_crossbow","arrow_bolt"]:
  for profile in R.profiles(family):
   var cfg=R.default_config(family,profile.id)
   count+=1
   for equipped in [false,true]:
    var config=cfg.duplicate(true)
    if equipped:
     if config.components.has("lever_reload"):config.components.lever_reload.enabled=true
     for a in profile.attachments:
      if not a.get("available",false):continue
      var settings={}
      for spec in a.get("parameters",[]):settings[spec.id]=spec.default
      config.attachments[a.id]={"enabled":true,"socket_id":a.socket_id,"parameters":settings}
    var out=I.generate(config)
    if out.root==null:errors.append([family,profile.id,equipped,out.status,out.validation]);continue
    if not out.root.get_meta("complete",false):errors.append([family,profile.id,"incomplete assembly"])
    var contacts=C.validate(out.root)
    if not contacts.passed:errors.append([family,profile.id,equipped,"contacts",contacts.failures])
    if equipped:
     for a in profile.attachments:
      if a.get("available",false) and out.root.get_node_or_null(a.id)==null:errors.append([family,profile.id,"missing selected accessory",a.id])
    records.append({"family":family,"profile":profile.id,"equipped":equipped,"triangles":out.triangles,"generation_ms":out.generation_ms})
    out.root.free()
    await process_frame
 if count!=20:errors.append(["Available profile count",count,"expected",20])
 var invalid=R.default_config("traditional_bow","recurve");invalid.attachments.arrow_feed_magazine={"enabled":true,"parameters":{"capacity":7}}
 if I.validate(invalid).valid:errors.append("Unsupported capacity accepted")
 invalid=R.default_config("traditional_crossbow","historical");invalid.components.lever_reload.enabled=true;invalid.components.crank_reload.enabled=true
 if I.validate(invalid).valid:errors.append("Conflicting reload components accepted")
 if A.modules_available({"attachments":{"arrow_feed_magazine":true},"attachment_settings":{"arrow_feed_magazine":{"capacity":7}}}):errors.append("Missing authored capacity module gate failed")
 var saved=R.default_config("compound_bow","hunting");saved.attachments.arrow_feed_magazine={"enabled":true,"parameters":{"capacity":6,"mount_offset":.02}}
 var path="user://archery_schema3_roundtrip.json"
 if IO.save_config(saved,path)!=OK:errors.append("Save failed")
 else:
  var restored=IO.load_config(path)
  if restored.has("error") or restored.attachments.arrow_feed_magazine.parameters.capacity!=6:errors.append(["Attachment settings roundtrip",restored])
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/archery_public_integration.json",FileAccess.WRITE);f.store_string(JSON.stringify({"profiles":count,"records":records,"errors":errors},"\t"));print("ARCHERY_PUBLIC ",count," errors ",errors);quit(0 if errors.is_empty() else 1)
