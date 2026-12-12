extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
var errors=[]
func _init():call_deferred("run")
func run():
 if load("res://studio_sources/PredatorIsleItemGenerator/tools/FamilyGallery.gd")==null:errors.append("Gallery script did not compile")
 var pages=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleItemGenerator/tools/family_review_cases.json"))
 var results=[]
 for page_index in range(pages.size()):
  var page=pages[page_index]
  for i in range(page.ids.size()):
   var cfg=R.default_config(page.ids[i],page.profiles[i])
   if page.has("overrides"):
    for key in page.overrides[i]:
     var value=page.overrides[i][key]
     if value is Dictionary:
      for sub in value:cfg[key][sub]=value[sub]
     else:cfg[key]=value
   var check=G.validate(cfg)
   var row={"page":page_index+1,"panel":i+1,"family":page.ids[i],"profile":page.profiles[i],"errors":check.errors,"warnings":check.warnings}
   if not check.valid:errors.append(row);results.append(row);continue
   var result=G.generate(cfg)
   row["warnings"]=result.validation.warnings;row["status"]=result.status;row["triangles"]=result.triangles;row["generation_ms"]=result.generation_ms
   if result.root==null or result.status!="ready" or result.triangles<=0:
    row.errors.append("No actual generated geometry: "+str(result.status));errors.append(row)
   if result.root!=null and page.has("detail_targets"):
    var bounds=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/ui/ItemViewer.gd").compute_bounds(result.root)
    for detail in page.detail_targets[i]:
     var point=detail.get("point",[])
     if point.size()!=3 or not bounds.grow(.003).has_point(Vector3(float(point[0]),float(point[1]),float(point[2]))) or float(detail.get("distance",0))<.03:
      row.errors.append("Invalid detail camera target outside actual item bounds: "+str(detail));errors.append(row)
   if result.root!=null and cfg.components.get("grip_wrap",{}).get("enabled",false):
    var bare_cfg=cfg.duplicate(true);bare_cfg.components.grip_wrap.enabled=false
    var bare=G.generate(bare_cfg)
    if bare.root==null or mesh_count(result.root)-mesh_count(bare.root)!=1:
     row.errors.append("Grip wrap must add exactly one construction mesh, not duplicate legacy and profile wraps");errors.append(row)
    if bare.root!=null:bare.root.free()
   if result.root!=null:result.root.free()
   results.append(row)
   await process_frame
   await process_frame
 var report={"cases_sha256":FileAccess.get_sha256("res://studio_sources/PredatorIsleItemGenerator/tools/family_review_cases.json"),"page_count":pages.size(),"case_count":results.size(),"errors":errors,"cases":results,"visual_approval":false}
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/family_gallery_validation.json",FileAccess.WRITE);f.store_string(JSON.stringify(report,"\t"))
 print("FAMILY_GALLERY_VALIDATION ",results.size()," cases / ",errors.size()," errors")
 for error in errors:print(error)
 quit(0 if errors.is_empty() else 1)

func mesh_count(node:Node)->int:
 var count=1 if node is MeshInstance3D else 0
 for child in node.get_children():count+=mesh_count(child)
 return count
