extends SceneTree
const S=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/SpearShieldProfiles.gd")
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ProfileBackendRegistry.gd")
var errors=[]
func _init():call_deferred("run")
func back_z(mesh:Mesh,x:float,y:float)->float:
 var best=INF
 for surface in mesh.get_surface_count():
  var a=mesh.surface_get_arrays(surface);var vertices=a[Mesh.ARRAY_VERTEX];var indices=a[Mesh.ARRAY_INDEX]
  for j in range(0,indices.size(),3):
   var v:Vector3=vertices[indices[j]];var b:Vector3=vertices[indices[j+1]];var c:Vector3=vertices[indices[j+2]]
   var denominator=(b.y-c.y)*(v.x-c.x)+(c.x-b.x)*(v.y-c.y)
   if absf(denominator)<.000000001:continue
   var u=((b.y-c.y)*(x-c.x)+(c.x-b.x)*(y-c.y))/denominator
   var w=((c.y-v.y)*(x-c.x)+(v.x-c.x)*(y-c.y))/denominator
   if u>=-.00001 and w>=-.00001 and u+w<=1.00001:best=minf(best,u*v.z+w*b.z+(1-u-w)*c.z)
 return best
func run():
 var rows=[]
 for id in S.SHIELDS:
  for curve in [.025,.06,.12]:
   var cfg=R.default_config("round_shield");cfg.profile_id=id;cfg.parameters={"width":.65,"height":.85,"curvature":curve};cfg.optional_components={};cfg.materials={"body":"hardwood","grip":"leather","straps":"leather","rim":"leather","backing":"hardwood"}
   var root=S.generate(R.get_blueprint("round_shield"),cfg);var panel=root.get_node("CurvedShieldPanel");var grip=root.get_node("RearHandGrip");var gap=INF;var samples=0
   for surface in grip.mesh.get_surface_count():
    for point in grip.mesh.surface_get_arrays(surface)[Mesh.ARRAY_VERTEX]:
     if absf(point.x)>.025:continue
     var back=back_z(panel.mesh,point.x,point.y)
     if is_finite(back):gap=minf(gap,back-point.z);samples+=1
   rows.append({"profile":id,"curve":curve,"middle_grip_clearance_m":gap,"samples":samples})
   if samples==0 or gap<.030:errors.append(rows[-1])
   root.free()
 var file=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/shield_grip_clearance.json",FileAccess.WRITE);file.store_string(JSON.stringify({"rows":rows,"errors":errors},"\t"))
 print("SHIELD_GRIP_CLEARANCE errors ",errors)
 quit(0 if errors.is_empty() else 1)
