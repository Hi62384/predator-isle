extends SceneTree
const C=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ContactValidator.gd")
const S=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ContainerFamilyProfiles.gd")
var errors=[];var checks=0;var records=[]
func _init():call_deferred("run")
func key(v:Vector3)->String:return "%d,%d,%d"%[roundi(v.x*1000000),roundi(v.y*1000000),roundi(v.z*1000000)]
func run():
 var families=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleItemGenerator/tools/container_family_profiles.json")).families
 for family in families:
  for profile in families[family]:
   for variant in [0,1,2,3,4,5]:
    var c={"profile_id":profile.id,"parameters":{},"materials":{},"optional_components":{},"attachments":{},"seed":731+variant,"quality":.8,"condition":.92,"lod":variant%3}
    for param in profile.parameters:c.parameters[param.id]=param.default if variant==0 or param.has("options") else param.min if variant==1 else param.max if variant==2 else param.default
    for component in profile.components:
     c.materials[component.backend_material]=component.default_material
     if not component.required:c.optional_components[component.id]=component.enabled_default if variant==0 else true
    if variant>=3:
     if family=="storage_container":c.materials.body=["steel","fired_clay","hardwood"][variant-3] if profile.id!="basket" else ["bamboo","plant_fiber","hardwood"][variant-3]
     else:c.materials.vessel=["steel","fired_clay","glass"][variant-3] if profile.id!="waterskin" else ["leather","rawhide","flexible_polymer"][variant-3]
    var root=S.generate({"id":profile.backend_id},c);var tris=0
    var contacts=C.validate(root)
    if not contacts.passed:errors.append([profile.id,variant,"contacts",contacts.failures])
    for node in root.find_children("*","MeshInstance3D",true,false):
     var edges={};var vol=0.0;var bad=0
     for surface in node.mesh.get_surface_count():
      var a=node.mesh.surface_get_arrays(surface);var v:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var n:PackedVector3Array=a[Mesh.ARRAY_NORMAL];var ix:PackedInt32Array=a[Mesh.ARRAY_INDEX]
      for j in range(0,ix.size(),3):
       var x=v[ix[j]];var y=v[ix[j+1]];var z=v[ix[j+2]];var normal=(y-x).cross(z-x);tris+=1
       if not x.is_finite() or normal.length_squared()<1e-20 or normal.normalized().dot((n[ix[j]]+n[ix[j+1]]+n[ix[j+2]]).normalized())>=-.000001:bad+=1
       vol+=x.dot(y.cross(z))/6
       var ps=[x,y,z]
       for k in range(3):
        var ka=key(ps[k]);var kb=key(ps[(k+1)%3]);var e=ka+"|"+kb if ka<kb else kb+"|"+ka
        if not edges.has(e):edges[e]=[0,0]
        edges[e][0]+=1;edges[e][1]+=1 if ka<kb else -1
     var boundary=0
     for e in edges.values():
      if e[0]!=2 or e[1]!=0:boundary+=1
     if bad or boundary or vol>=0:errors.append([profile.id,variant,node.name,bad,boundary,vol])
     checks+=1
    if tris>50000:errors.append([profile.id,variant,"triangle budget",tris])
    records.append({"profile":profile.id,"variant":variant,"triangles":tris});root.free()
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/container_family_test.json",FileAccess.WRITE);f.store_string(JSON.stringify({"checks":checks,"records":records,"errors":errors},"\t"));print("CONTAINER_FAMILIES ",checks," errors ",errors);quit(0 if errors.is_empty() else 1)
