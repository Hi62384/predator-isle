extends SceneTree
const C=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ContactValidator.gd")
const S=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ShelterTransportProfiles.gd")
var errors=[];var checks=0;var records=[]
func _init():call_deferred("run")
func key(v:Vector3)->String:return "%d,%d,%d"%[roundi(v.x*1000000),roundi(v.y*1000000),roundi(v.z*1000000)]
func run():
 var families=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleItemGenerator/tools/shelter_transport_profiles.json")).families
 for family in families:
  for profile in families[family]:
   for variant in [0,1,2,3,4,5]:
    var c={"profile_id":profile.id,"parameters":{},"materials":{},"optional_components":{},"attachments":{},"seed":731+variant,"quality":.8,"condition":.92,"lod":variant%3}
    for param in profile.parameters:c.parameters[param.id]=param.default if variant==0 or param.has("options") else param.min if variant==1 else param.max if variant==2 else param.default
    for component in profile.components:
     c.materials[component.backend_material]=component.default_material
     if not component.required:c.optional_components[component.id]=(component.enabled_default if variant==0 else true) and component.get("available",true)
    if variant>=3:
     if family=="shelter":
      c.materials.supports=(["aluminum_alloy","steel","fiberglass_composite"] if profile.id=="dome" else ["bamboo","steel","fiberglass_composite"])[variant-3];c.materials.anchors=["granite","steel","hardwood"][variant-3];c.materials.connectors=["steel","braided_natural_rope","leather"][variant-3]
     elif family=="bedroll":c.materials.surface=["fur","foam","cloth"][variant-3]
     else:
      c.materials.floats=(["softwood","hardwood","softwood"] if profile.id=="primitive_boat" else ["bamboo","hardwood","softwood"])[variant-3]
      if c.materials.has("connections"):c.materials.connections="steel" if variant==4 else "braided_natural_rope"
    for mid in c.materials.values():
     if load("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd").get_definition(mid).is_empty():errors.append([profile.id,"unknown material",mid])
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
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/shelter_transport_test.json",FileAccess.WRITE);f.store_string(JSON.stringify({"checks":checks,"records":records,"errors":errors},"\t"));print("SHELTER_TRANSPORT ",checks," errors ",errors);quit(0 if errors.is_empty() else 1)
