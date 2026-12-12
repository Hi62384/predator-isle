extends SceneTree
const S=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ShelterTransportProfiles.gd")
const P=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const IO=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemIO.gd")
func _init():call_deferred("run")
func run():
 var errors=[];var records=[]
 for radius in [.04,.12,.25]:
  var c=Vector3(.31,.22,-.8);var original=P.tube([c-Vector3(0,0,.001),c+Vector3(0,0,.001)],radius,20);var fixed=S.endgrain_uv(original,c,radius);var a=original.surface_get_arrays(0);var b=fixed.surface_get_arrays(0)
  for kind in [Mesh.ARRAY_VERTEX,Mesh.ARRAY_INDEX]:
   if a[kind]!=b[kind]:errors.append([radius,"geometry changed",kind])
  var max_normal_delta=0.0
  for k in a[Mesh.ARRAY_NORMAL].size():max_normal_delta=maxf(max_normal_delta,a[Mesh.ARRAY_NORMAL][k].distance_to(b[Mesh.ARRAY_NORMAL][k]))
  if max_normal_delta>.0001:errors.append([radius,"normal changed",max_normal_delta])
  var ix=b[Mesh.ARRAY_INDEX];var v=b[Mesh.ARRAY_VERTEX];var uv=b[Mesh.ARRAY_TEX_UV];var area=0.0;var triangles=0
  for j in range(0,ix.size(),3):
   var ia=ix[j];var ib=ix[j+1];var ic=ix[j+2]
   if absf(v[ia].z-v[ib].z)>.00001 or absf(v[ia].z-v[ic].z)>.00001:continue
   triangles+=1;area+=absf((uv[ib]-uv[ia]).cross(uv[ic]-uv[ia]))*.5
   for i in [ia,ib,ic]:
    var expected=Vector2(.5+(v[i].x-c.x)/(2*radius),.5+(v[i].y-c.y)/(2*radius))
    if uv[i].distance_to(expected)>.00001:errors.append([radius,"nonplanar uv",i])
  if absf(area-1.545085)>.001 or triangles!=40:errors.append([radius,"cap coverage",area,triangles])
  records.append({"radius":radius,"cap_triangles":triangles,"uv_area_both_caps":area,"geometry_equal":true,"max_normal_roundtrip_delta":max_normal_delta})
 var result=G.generate(R.default_config("raft_watercraft","log_raft"))
 if result.root==null:errors.append("public generation failed")
 else:
  var exported=IO.export_item(result,"res://studio_sources/PredatorIsleItemGenerator/reports/revision/shelter_transport_exports/log_raft.glb");result.root.free()
  if not exported.get("ok",false):errors.append(exported)
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/log_endgrain_uv_test.json",FileAccess.WRITE);f.store_string(JSON.stringify({"records":records,"errors":errors},"\t"));print("LOG_ENDGRAIN_UV ",records," errors ",errors);quit(0 if errors.is_empty() else 1)
