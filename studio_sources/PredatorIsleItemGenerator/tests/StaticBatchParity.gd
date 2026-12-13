extends SceneTree
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
const P=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ProceduralEquipment.gd")
const S=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemStatCalculator.gd")
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
func vector_key(v:Vector3)->String:return "%d,%d,%d"%[roundi(v.x*1e6),roundi(v.y*1e6),roundi(v.z*1e6)]
func digest(root:Node3D)->String:
 var triangles=[]
 for n in root.find_children("*","MeshInstance3D",true,false):
  var t:Transform3D=n.transform;var parent=n.get_parent()
  while parent!=root and parent is Node3D:t=parent.transform*t;parent=parent.get_parent()
  var nm=t.basis.inverse().transposed()
  for surface in n.mesh.get_surface_count():
   var a=n.mesh.surface_get_arrays(surface);var v=a[Mesh.ARRAY_VERTEX];var norm=a[Mesh.ARRAY_NORMAL];var uv=a[Mesh.ARRAY_TEX_UV];var idx=a[Mesh.ARRAY_INDEX];var m=n.get_active_material(surface)
   for i in range(0,idx.size(),3):
    var corners=[]
    for j in range(3):
     var k=idx[i+j];corners.append(vector_key(t*v[k])+"/"+vector_key((nm*norm[k]).normalized())+"/"+str(roundi(uv[k].x*1e6))+","+str(roundi(uv[k].y*1e6)))
    corners.sort();triangles.append(str(m.get_instance_id())+"|"+"|".join(corners))
 triangles.sort();return str(triangles).sha256_text()
func _init():
 var report=[]
 for id in ["storage_chest","planter","woodworking_bench","wall","watchtower_module"]:
  var root=Node3D.new();var cfg=R.default_config(id);P._building(root,cfg,id)
  G.assemblies(root,{"body":["plank","post","lid","bottom","vise","dog"],"connections":["post","leg","apron","beam"]})
  var mass_before=S._component_volumes(root,1000.0).mass
  var original=capture(root);var before=digest(root);var count_before=root.find_children("*","MeshInstance3D",true,false).size();G.batch_static(root)
  var valid=true
  for role in root.get_meta("assemblies",{}):
   for path in root.get_meta("assemblies")[role]:valid=valid and root.get_node_or_null(path) is MeshInstance3D
  var proof=compare(root,original)
  report.append({"id":id,"before_draw_meshes":count_before,"after_draw_meshes":root.find_children("*","MeshInstance3D",true,false).size(),"triangle_normal_uv_material_parity":proof.ok,"max_position_error_m":proof.position_error,"max_normal_error":proof.normal_error,"max_uv_error":proof.uv_error,"normal_tolerance_note":"ArrayMesh normal re-encoding: maximum 0.00025 vector delta; position, UV, indices and material must remain exact","mass_before_kg":mass_before,"mass_after_kg":S._component_volumes(root,1000.0).mass,"mass_parity":absf(mass_before-S._component_volumes(root,1000.0).mass)<.000001,"semantic_paths_valid":valid})
  root.free()
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/static_batch_parity.json",FileAccess.WRITE);f.store_string(JSON.stringify(report,"  "));print(report);quit()

func capture(root:Node3D)->Dictionary:
 var data={}
 for n in root.find_children("*","MeshInstance3D",true,false):
  var a=n.mesh.surface_get_arrays(0);var t=n.transform;var nb=t.basis.inverse().transposed();var v=[];var normals=[]
  for q in a[Mesh.ARRAY_VERTEX]:v.append(t*q)
  for q in a[Mesh.ARRAY_NORMAL]:normals.append((nb*q).normalized())
  data[str(root.get_path_to(n))]={"v":v,"n":normals,"uv":a[Mesh.ARRAY_TEX_UV],"idx":a[Mesh.ARRAY_INDEX],"material":n.get_active_material(0)}
 return data
func compare(root:Node3D,original:Dictionary)->Dictionary:
 var pe=0.0;var ne=0.0;var ue=0.0;var ok=true
 for n in root.find_children("*","MeshInstance3D",true,false):
  if not n.has_meta("source_parts"):continue
  var a=n.mesh.surface_get_arrays(0)
  for part in n.get_meta("source_parts"):
   var old=original[part.source_path]
   ok=ok and old.material==n.get_active_material(0)
   for i in range(part.vertex_count):
    var k=part.vertex_start+i
    pe=maxf(pe,old.v[i].distance_to(a[Mesh.ARRAY_VERTEX][k]));ne=maxf(ne,old.n[i].distance_to(a[Mesh.ARRAY_NORMAL][k]));ue=maxf(ue,old.uv[i].distance_to(a[Mesh.ARRAY_TEX_UV][k]))
   for i in range(part.index_count):ok=ok and old.idx[i]+part.vertex_start==a[Mesh.ARRAY_INDEX][part.index_start+i]
 return {"ok":ok and pe<.000002 and ne<.00025 and ue<.000002,"position_error":pe,"normal_error":ne,"uv_error":ue}
