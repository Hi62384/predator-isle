extends SceneTree
const B=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ConstructionStationProfiles.gd")
var errors=[]
var cases=0
func _init():call_deferred("run")
func inspect(n:MeshInstance3D,id:String):
 var mesh=n.mesh
 for s in mesh.get_surface_count():
  var a=mesh.surface_get_arrays(s);var v:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=a[Mesh.ARRAY_NORMAL];var ids:PackedInt32Array=a[Mesh.ARRAY_INDEX];var edges={};var signed_volume=0.0
  if ids.is_empty():ids=PackedInt32Array(range(v.size()))
  for i in range(0,ids.size(),3):
   var aa=v[ids[i]];var bb=v[ids[i+1]];var cc=v[ids[i+2]];var cross=(bb-aa).cross(cc-aa)
   signed_volume+=aa.dot(bb.cross(cc))/6.0
   if not aa.is_finite() or not bb.is_finite() or not cc.is_finite():errors.append([id,n.name,"non-finite vertex"])
   if cross.length_squared()<1e-18:errors.append([id,n.name,"degenerate"]);continue
   if cross.normalized().dot(normals[ids[i]])>=-.001:errors.append([id,n.name,"normal winding mismatch"])
   for pair in [[aa,bb],[bb,cc],[cc,aa]]:
    var k1="%d,%d,%d"%[roundi(pair[0].x*1000000),roundi(pair[0].y*1000000),roundi(pair[0].z*1000000)];var k2="%d,%d,%d"%[roundi(pair[1].x*1000000),roundi(pair[1].y*1000000),roundi(pair[1].z*1000000)]
    var key=k1+"|"+k2 if k1<k2 else k2+"|"+k1
    var e=edges.get(key,[0,0]);e[0]+=1;e[1]+=1 if k1<k2 else -1;edges[key]=e
  if signed_volume>=-1e-14:errors.append([id,n.name,"non-outward signed volume",signed_volume])
  for e in edges.values():
   if e[0]!=2 or e[1]!=0:errors.append([id,n.name,"directed edge",e]);break
func pose(n:Node3D)->Transform3D:
 var t=n.transform;var parent=n.get_parent()
 while parent is Node3D:t=parent.transform*t;parent=parent.get_parent()
 return t
func contact_check(r:Node3D,id:String):
 var nodes=r.find_children("*","MeshInstance3D",true,false);var boxes=[]
 for n in nodes:boxes.append(pose(n)*n.mesh.get_aabb())
 for i in nodes.size():
  var touched=false
  for j in nodes.size():
   if i!=j and boxes[i].grow(.003).intersects(boxes[j]):touched=true;break
  if not touched:errors.append([id,nodes[i].name,"isolated component AABB contact gate"])
func run():
 var data=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleItemGenerator/tools/construction_station_profiles.json"))
 var profiles=data.families.building_module.duplicate()
 for profile in data.families.crafting_station:
  if profile.backend_id=="station_profile_backend" and profile.id in ["workbench","woodworking"]:profiles.append(profile) # Authored hybrid modules have their own180-case gate.
 for profile in profiles:
  for mode in ["default","min","max"]:
   for material in ["hardwood","bamboo","steel"]:
    var c={"profile_id":profile.id,"materials":{"frame":material,"panels":"granite" if material=="steel" else "hardwood","supports":material,"connectors":"steel","work_surface":"steel" if material=="steel" else "hardwood"},"parameters":{},"optional_components":{"window_section":true,"lower_shelf":true},"condition":.92,"quality":.8,"seed":731,"lod":0 if mode=="min" else 2 if mode=="max" else 1}
    for p in profile.parameters:c.parameters[p.id]=p.get(mode,p.default)
    var r=B.generate({"id":profile.backend_id},c)
    if r==null:errors.append([profile.id,"null"]);continue
    for key in profile.required_assemblies:
     if r.get_meta("assemblies",{}).get(key,[]).is_empty():errors.append([profile.id,key,"empty"])
    for n in r.find_children("*","MeshInstance3D",true,false):inspect(n,profile.id)
    contact_check(r,profile.id)
    cases+=1;r.free()
 for profile_id in ["workbench","woodworking"]:
  var observed=[]
  for seed_value in [1,2,3]:
   var cfg={"profile_id":profile_id,"parameters":{},"materials":{},"optional_components":{"lower_shelf":true},"seed":seed_value}
   var item=B.generate({"id":"station_profile_backend"},cfg)
   var triangles=0
   for node in item.find_children("*","MeshInstance3D",true,false):
    for surface in node.mesh.get_surface_count():triangles+=node.mesh.surface_get_array_index_len(surface)/3
   observed.append(triangles);item.free()
  if observed[0]==observed[1] or observed[1]==observed[2] or observed[0]==observed[2]:errors.append([profile_id,"seed board-layout variation absent",observed])
 var report={"cases":cases,"errors":errors,"checks":["default/min/max dimensions","wood/bamboo/metal frame constructions","closed directed edges","clockwise face-normal agreement","required actual assemblies"]}
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/construction_profiles_geometry.json",FileAccess.WRITE);f.store_string(JSON.stringify(report,"  "));f.close()
 print(JSON.stringify(report));quit(0 if errors.is_empty() else 1)
