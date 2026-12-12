extends SceneTree
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const S=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemStatCalculator.gd")
var errors=[]
func _init():
 for family in ["armor_cloth_padded","armor_leather","armor_technical_protection"]:
  for profile in R.profiles(family):
   var cfg=R.default_config(family,str(profile.id))
   for component in profile.components:
    if not cfg.components[component.id].enabled:continue
    var result=M.compatibility(cfg.components[component.id].material_id,str(component.id),family)
    if not result.viable:errors.append(family+"/"+str(profile.id)+"/"+str(component.id)+str(result))
 if M.compatibility("cloth","head","axe").viable:errors.append("Flexible axe head wrongly made viable")
 if M.compatibility("hardwood","blade","blade_weapon").effective:errors.append("Wooden cutting edge penalty lost")
 if not M.compatibility("cloth","head","armor_cloth_padded").viable:errors.append("Cloth hood wrongly rigid")
 var report={"passed":errors.is_empty(),"errors":errors}
 FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/material_role_context_test.json",FileAccess.WRITE).store_string(JSON.stringify(report,"\t"));print(report);quit(0 if errors.is_empty() else 1)
