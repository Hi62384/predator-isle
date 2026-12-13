extends SceneTree
const B=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ConstructionStationProfiles.gd")
const C=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ContainerFamilyProfiles.gd")
var errors=[]
func _init():call_deferred("run")
func run():
 var root=Node3D.new();root.name="TestBoards"
 var records=[]
 for axis in range(3):
  var size=Vector3(.08,.08,.08);size[axis]=1.1
  var c={"materials":{"frame":"hardwood"},"seed":731,"condition":1.,"quality":1.}
  var baseline=C.box(root,c,"Baseline"+str(axis),size,Vector3.ZERO,"frame",.003)
  var one=B.box(root,c,"BoardA"+str(axis),size,Vector3.ZERO,"frame")
  var two=B.box(root,c,"BoardB"+str(axis),size,Vector3.ZERO,"frame")
  var repeat_root=Node3D.new();repeat_root.name="TestBoards"
  var repeat=B.box(repeat_root,c,"BoardA"+str(axis),size,Vector3.ZERO,"frame")
  for surface in one.mesh.get_surface_count():
   var a=one.mesh.surface_get_arrays(surface);var b=baseline.mesh.surface_get_arrays(surface);var v:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=a[Mesh.ARRAY_NORMAL];var uv:PackedVector2Array=a[Mesh.ARRAY_TEX_UV]
   if a[Mesh.ARRAY_VERTEX]!=b[Mesh.ARRAY_VERTEX] or a[Mesh.ARRAY_INDEX]!=b[Mesh.ARRAY_INDEX]:errors.append([axis,"geometry changed"])
   if uv==two.mesh.surface_get_arrays(surface)[Mesh.ARRAY_TEX_UV]:errors.append([axis,"repeated board sampling"])
   if uv!=repeat.mesh.surface_get_arrays(surface)[Mesh.ARRAY_TEX_UV]:errors.append([axis,"nondeterministic"])
   var density:Vector2=one.get_meta("construction_grain_density");var offset:Vector2=one.get_meta("construction_grain_offset_m")
   for i in v.size():
    if abs(normals[i][axis])<.7 and normals[i].abs().max_axis_index()!=axis:
     if abs((uv[i].y-offset.y)/density.y-v[i][axis])>.00001:errors.append([axis,"grain not along board"]);break
  records.append({"axis":axis,"offset":str(one.get_meta("construction_grain_offset_m")),"density":str(one.get_meta("construction_grain_density"))});repeat_root.free()
 root.free();var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/construction_grain_test.json",FileAccess.WRITE);f.store_string(JSON.stringify({"records":records,"errors":errors},"  "));f.close();print("CONSTRUCTION_GRAIN ",errors);quit(0 if errors.is_empty() else 1)
