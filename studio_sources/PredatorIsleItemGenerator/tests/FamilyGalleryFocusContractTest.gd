extends SceneTree
const Gallery=preload("res://studio_sources/PredatorIsleItemGenerator/tools/FamilyGallery.gd")
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
func _init():
 var errors=[]
 var pages=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleItemGenerator/reports/revision/final_contact_review_cases.json"))
 if pages.size()!=3:errors.append("Expected3 narrowpages")
 for page in pages:
  if page.ids.size()!=2 or page.detail_targets.size()!=2:errors.append("Expected paired panels and targets")
  for i in range(page.ids.size()):
   var check=G.validate(R.default_config(page.ids[i],page.profiles[i]))
   if not check.valid:errors.append(check.errors)
   for detail in page.detail_targets[i]:
    if detail.point.size()!=3 or float(detail.distance)<.03:errors.append("Invalid detail target")
    for number in detail.point:
     if not is_finite(float(number)):errors.append("Nonfinite target")
 print("FAMILY_GALLERY_FOCUS_CONTRACT ",errors)
 quit(0 if errors.is_empty() else 1)
