extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const I=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const E=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MeshExporter.gd")
var errors=[];var records=[];var checked=0
func _init():call_deferred("run")
func check_mesh(mesh:Mesh,label:String):
 for surface in mesh.get_surface_count():
  var a=mesh.surface_get_arrays(surface);var v:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var n:PackedVector3Array=a[Mesh.ARRAY_NORMAL];var groups={};var side_pairs=0;var hard_edges=0
  for j in v.size():
   if not n[j].is_finite() or absf(n[j].length()-1)>.002:errors.append([label,"invalid normal",j])
   var key="%d,%d,%d"%[roundi(v[j].x*1000000),roundi(v[j].y*1000000),roundi(v[j].z*1000000)]
   if not groups.has(key):groups[key]=[]
   groups[key].append(j)
  # Indexed meshes share one vertex across adjacent faces after SurfaceTool indexing.
  # Count those shared side vertices as smooth seams alongside split UV vertices.
  var references={}
  var mesh_indices:PackedInt32Array=a[Mesh.ARRAY_INDEX]
  for vertex_index in mesh_indices:
   references[vertex_index]=int(references.get(vertex_index,0))+1
  for vertex_index in references:
   if references[vertex_index]>1 and absf(n[vertex_index].z)<.001:
    side_pairs+=1
  for indices in groups.values():
   for x in range(indices.size()):
    for y in range(x+1,indices.size()):
     var one=n[indices[x]];var two=n[indices[y]]
     if absf(one.z)<.001 and absf(two.z)<.001:
      side_pairs+=1
      if one.dot(two)<.9999:errors.append([label,"curved side normal seam",one,two])
     if one.dot(two)<.8:hard_edges+=1
  if side_pairs<4:errors.append([label,"insufficient sampled smooth seams",side_pairs])
  if hard_edges<4:errors.append([label,"intentional chamfer edges erased",hard_edges])
  checked+=1
func run():
 DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleItemGenerator/reports/revision/compound_shading_exports")
 for profile in ["compact","hunting","long"]:
  for lod in [0,1,2]:
   var cfg=R.default_config("compound_bow",profile);cfg.lod=lod;cfg.quality=.9;cfg.condition=.92
   var result=I.generate(cfg)
   if result.root==null:errors.append([profile,result.validation]);continue
   var found=0
   for node in result.root.find_children("*","MeshInstance3D",true,false):
    if "OpenRiserWindow" in str(node.name) or "ContouredRiserSpine" in str(node.name):check_mesh(node.mesh,profile+"/"+str(lod)+"/"+node.name);found+=1
   if found!=3:errors.append([profile,"missing riser pieces",found])
   if result.triangles>17000:errors.append([profile,"excessive triangle budget",result.triangles])
   if profile=="hunting" and lod==1:
    var path="res://studio_sources/PredatorIsleItemGenerator/reports/revision/compound_shading_exports/compound_bow_hunting.glb"
    var exported=E.export_mesh(result.root,path)
    if not exported.get("ok",false):errors.append(["export",exported])
    var doc=GLTFDocument.new();var state=GLTFState.new();var code=doc.append_from_file(path,state)
    if code!=OK:errors.append(["reimport",code])
    else:
     var imported=doc.generate_scene(state)
     for node in imported.find_children("*","MeshInstance3D",true,false):
      if "OpenRiserWindow" in str(node.name) or "ContouredRiserSpine" in str(node.name):check_mesh(node.mesh,"GLB/"+node.name)
     imported.free()
   records.append({"profile":profile,"lod":lod,"triangles":result.triangles});result.root.free();await process_frame;await process_frame
 I.clear_cache()
 FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/compound_curve_normals.json",FileAccess.WRITE).store_string(JSON.stringify({"records":records,"mesh_checks":checked,"errors":errors,"scope":"Curved strip smoothing, retained chamfer creases and public GLB normals; not native visual approval"},"\t"))
 print("COMPOUND_CURVE_NORMALS ",checked," errors ",errors);quit(0 if errors.is_empty() else 1)
