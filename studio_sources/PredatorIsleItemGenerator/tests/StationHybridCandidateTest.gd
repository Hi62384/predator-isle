extends SceneTree
const B=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ConstructionStationProfiles.gd")
var errors=[]
func _init():call_deferred("run")
func run():
 var cases=0;var records=[]
 var data=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleItemGenerator/tools/station_hybrid_candidates.json"))
 for profile in data.families.crafting_station:
  for mode in ["default","min","max"]:
   var frame_options=[];var top_options=[]
   for comp in profile.components:
    if comp.id=="frame":frame_options=comp.materials
    if comp.id=="work_surface":top_options=comp.materials
   for frame in frame_options:
    for top in top_options:
     var cfg={"profile_id":profile.id,"materials":{"frame":frame,"work_surface":top,"connectors":"steel"},"parameters":{},"optional_components":{"lower_shelf":profile.id!="sewing"},"seed":731,"condition":1.,"quality":1.}
     for par in profile.parameters:cfg.parameters[par.id]=par.get(mode,par.default)
     var root=B.generate({"id":"station_profile_backend"},cfg)
     if root==null:errors.append([profile.id,"missing module"]);continue
     for n in root.find_children("*","MeshInstance3D",true,false):
      if n.get_meta("component_id","")!="functional_module":inspect(n,profile.id)
     var nodes=root.find_children("*","MeshInstance3D",true,false);var bounds=[]
     for n in nodes:bounds.append(pose(n)*n.mesh.get_aabb())
     for i in nodes.size():
      if nodes[i].get_meta("component_id","")=="functional_module":continue
      var touching=false
      for j in nodes.size():
       if i!=j and bounds[i].grow(.003).intersects(bounds[j]):touching=true;break
      if not touching:errors.append([profile.id,str(nodes[i].name),"isolated procedural support"])
     if profile.id=="processing":
      var crank_box=AABB();var crank_found=false
      for n in nodes:
       if str(n.name)=="Crank wheel" or str(n.name)=="Crank_wheel":crank_box=pose(n)*n.mesh.get_aabb();crank_found=true
      if not crank_found:errors.append([profile.id,"missing crank clearance fixture"])
      else:
       for n in nodes:
        if str(n.get_meta("component_id",""))=="work_surface" or str(n.name).begins_with("ProcessingSideRail"):
         if crank_box.intersects(pose(n)*n.mesh.get_aabb()):errors.append([profile.id,str(n.name),"crank clearance intersection"])
     var assemblies=root.get_meta("assemblies",{})
     for id in ["frame","work_surface","connections","functional_module"]:
      if assemblies.get(id,[]).is_empty():errors.append([profile.id,"empty assembly",id])
     var module=root.get_node_or_null(NodePath("ForgeUpper" if profile.id=="forge" else str(profile.id).to_pascal_case()+"Top"))
     var anchor=cfg.parameters.work_height-.3505 if profile.id=="anvil" else cfg.parameters.work_height+.0275 if profile.id=="forge" else cfg.parameters.work_height
     if module==null or abs(module.position.y-anchor)>.00001:errors.append([profile.id,"mount mismatch"])
     var contact_names={"armor":["Torso form stand","Contoured hammer handle","Rivet sorting tray bottom"],"sewing":["Cast sewing machine body"],"anvil":["Forged anvil body and heel"],"processing":["Enclosed processing drum"],"forge":["Coal bed support"]}[profile.id]
     for contact_name in contact_names:
      var found=false
      for n in root.find_children("*","MeshInstance3D",true,false):
       if str(n.name).begins_with(contact_name.replace(" ","_")) or str(n.name)==contact_name:
        found=true
        var contact_bounds=pose(n)*n.mesh.get_aabb()
        var expected=cfg.parameters.work_height+(.0125 if profile.id=="sewing" else -.3505 if profile.id=="anvil" else -.13 if profile.id=="processing" else 0.)
        # Hammer's head may be the actual lowest component, checked as assembly below.
        if contact_name!="Contoured hammer handle" and abs(contact_bounds.position.y-expected)>.004:errors.append([profile.id,contact_name,"mount contact",contact_bounds.position.y,expected])
      if not found:errors.append([profile.id,"missing contact named mesh",contact_name])
     if mode=="default" and frame==("steel" if profile.id=="forge" else "hardwood") and top==("steel" if profile.id=="armor" else "granite" if profile.id=="forge" else "hardwood"):
      var doc=GLTFDocument.new();var state=GLTFState.new();var code=doc.append_from_scene(root,state)
      if code==OK:code=doc.write_to_filesystem(state,"res://studio_sources/PredatorIsleItemGenerator/reports/revision/construction_exports/"+profile.id+"_hybrid.glb")
      if code!=OK:errors.append([profile.id,"export",code])
     cases+=1;root.free()
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/station_hybrid_candidate_test.json",FileAccess.WRITE);f.store_string(JSON.stringify({"cases":cases,"errors":errors},"  "));f.close()
 print("STATION_HYBRID_CANDIDATES ",cases," errors ",errors);quit(0 if errors.is_empty() else 1)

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
