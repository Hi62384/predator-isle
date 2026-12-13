extends SceneTree
const D=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/AuthoredDeviceProfiles.gd")
const C=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ContactValidator.gd")
const S=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemStatCalculator.gd")
var errors=[];var records=[]
func _init():call_deferred("run")
func run():
 var families=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleItemGenerator/tools/authored_device_profiles.json"))
 for family in families:
  for profile in families[family]:
   for variant in 3:
    var cfg={"profile_id":profile.id,"materials":{},"parameters":{},"optional_components":{},"attachments":{},"seed":731,"quality":.9,"condition":.95}
    for component in profile.components:
     cfg.materials[component.id]=component.default_material
     if not component.required:cfg.optional_components[component.id]=variant!=1
    for parameter in profile.parameters:cfg.parameters[parameter.id]=parameter.default if variant==0 else parameter.min if variant==1 else parameter.max
    for attachment in profile.attachments:cfg.attachments[attachment.id]=bool(attachment.available) and variant==2
    if variant==1:cfg.materials.housing="hard_polymer"
    var root=D.generate({"id":profile.backend_id},cfg)
    if root==null:errors.append([profile.id,variant,"No actual model"]);continue
    var parts={};var tris=0;var bad=0
    for node in root.find_children("*","MeshInstance3D",true,false):
     parts[str(node.get_meta("component_id",""))]=true
     for surf in node.mesh.get_surface_count():
      var material=node.get_active_material(surf)
      if material is StandardMaterial3D and material.cull_mode!=BaseMaterial3D.CULL_BACK:errors.append([profile.id,node.name,"Backface culling is not enabled"])
      var a=node.mesh.surface_get_arrays(surf);var v:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var ix:PackedInt32Array=a[Mesh.ARRAY_INDEX];var normals:PackedVector3Array=a[Mesh.ARRAY_NORMAL]
      if ix.is_empty():
       for index in v.size():ix.append(index)
      for j in range(0,ix.size(),3):
       var x=v[ix[j]];var y=v[ix[j+1]];var z=v[ix[j+2]];var normal=(y-x).cross(z-x)
       if not x.is_finite() or normal.length_squared()<1e-20:bad+=1
       elif normal.normalized().dot((normals[ix[j]]+normals[ix[j+1]]+normals[ix[j+2]]).normalized())>0.05:bad+=1
       tris+=1
    for component in profile.components:
     if component.required and not parts.has(component.id):errors.append([profile.id,variant,"Missing actual component",component.id])
    if bad:errors.append([profile.id,variant,"Bad triangles",bad])
    if tris>50000:errors.append([profile.id,variant,"Budget exceeded",tris])
    var contact=C.validate(root)
    if not contact.passed:errors.append([profile.id,variant,"Contacts",contact.failures])
    records.append({"profile":profile.id,"variant":variant,"triangles":tris,"parts":parts.keys(),"bounds":str(S.bounds_of(root))});root.free()
 var report={"errors":errors,"cases":records,"note":"Authored external optical reflector sheets may be open intentionally; finiteness/frontface and actual required mesh roles/contact are audited, no closed-shell claim for optical sheets."}
 FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/authored_device_profiles_test.json",FileAccess.WRITE).store_string(JSON.stringify(report,"\t"));print("DEVICE_CASES ",records.size()," ERRORS ",errors);quit(0 if errors.is_empty() else 1)
