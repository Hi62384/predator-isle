extends SceneTree
const AX=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/MaterialToolConstruction.gd")
func _init():
 var data=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleItemGenerator/tools/blade_axe_profiles.json"))
 for profile in data.axe:
  if not profile.id in ["hatchet","splitting"]:continue
  var cfg={"profile_id":profile.id,"blueprint_id":"axe","seed":9021,"quality":.25,"condition":.3,"lod":2,"parameters":{},"materials":{"head":"steel","handle":"hardwood","fittings":"steel"},"optional_components":{}}
  for spec in profile.parameters:cfg.parameters[spec.id]=spec.default
  cfg.parameters.thickness=.06
  for c in profile.components:
   if not c.required:cfg.optional_components[c.id]=c.enabled_default
  var root=Node3D.new();AX.build(root,cfg);var mesh=root.get_node("ForgedHead").mesh;var edges={}
  for si in mesh.get_surface_count():
   var a=mesh.surface_get_arrays(si);var vv=a[Mesh.ARRAY_VERTEX];var ix=a[Mesh.ARRAY_INDEX]
   for i in range(0,ix.size(),3):
    for pair in [[ix[i],ix[i+1]],[ix[i+1],ix[i+2]],[ix[i+2],ix[i]]]:
     var q=vv[pair[0]];var r=vv[pair[1]];var k1="%d,%d,%d"%[roundi(q.x*1e6),roundi(q.y*1e6),roundi(q.z*1e6)];var k2="%d,%d,%d"%[roundi(r.x*1e6),roundi(r.y*1e6),roundi(r.z*1e6)];var forward=k1<k2;var key=k1+"|"+k2 if forward else k2+"|"+k1
     if not edges.has(key):edges[key]=[0,0]
     edges[key][0]+=1;edges[key][1]+=1 if forward else -1
  for key in edges:
   if edges[key]!=[2,0]:print(profile.id," ",key," ",edges[key])
  root.free()
 quit()
