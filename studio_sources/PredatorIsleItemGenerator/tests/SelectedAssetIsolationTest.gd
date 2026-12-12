extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
var errors=[]
func _init():call_deferred("run")
func run():
 R.all();var saved=R._profiles.axe.duplicate(true);var cfg=R.default_config("axe","felling")
 var warm=G.generate(cfg)
 if warm.root!=null:warm.root.free()
 for p in R._profiles.axe:
  if p.id!="felling":continue
  for c in p.components:
   if c.id=="grip_wrap":c.required_assets=["res://studio_sources/PredatorIsleItemGenerator/assets/modules/DOES_NOT_EXIST_optional_fixture.glb"]
 var off=cfg.duplicate(true);off.components.grip_wrap.enabled=false
 var out=G.generate(off)
 if out.root==null or out.status!="ready":errors.append("Disabled missing optional component disabled bare profile")
 if out.root!=null:out.root.free()
 var on=cfg.duplicate(true);on.components.grip_wrap.enabled=true
 out=G.generate(on)
 if out.root!=null or out.status!="missing_asset":errors.append("Selected missing component substituted or misclassified")
 if out.root!=null:out.root.free()
 for p in R._profiles.axe:
  if p.id!="felling":continue
  for a in p.attachments:
   if a.id=="carrying_loop":a.required_assets=["res://studio_sources/PredatorIsleItemGenerator/assets/modules/DOES_NOT_EXIST_attachment_fixture.glb"]
 off.attachments.carrying_loop=true;out=G.generate(off)
 if out.root!=null or out.status!="missing_asset":errors.append("Missing selected attachment bypassed cache")
 if out.root!=null:out.root.free()
 if not R.get_profile("axe","felling").available:errors.append("Optional absence incorrectly hid entire profile")
 R._profiles.axe=saved;G.clear_cache();await process_frame
 FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/selected_asset_isolation.json",FileAccess.WRITE).store_string(JSON.stringify({"errors":errors,"scope":"Selected optional assets checked before cache; disabled options do not hide base profile"},"\t"));print("SELECTED_ASSET_ISOLATION ",errors);quit(0 if errors.is_empty() else 1)
