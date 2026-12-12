extends SceneTree
const C=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ClubConstruction.gd")
const U=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/UtilityToolProfiles.gd")
var errors=[];var checks=0
func _init():call_deferred("run")
func key(v:Vector3)->String:return "%d,%d,%d"%[roundi(v.x*1000000),roundi(v.y*1000000),roundi(v.z*1000000)]
func audit(root:Node3D,label:String):
 for node in root.find_children("*","MeshInstance3D",true,false):
  var edges={};var vol=0.0;var bad=0
  for surface in node.mesh.get_surface_count():
   var a=node.mesh.surface_get_arrays(surface);var v:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var n:PackedVector3Array=a[Mesh.ARRAY_NORMAL];var ix:PackedInt32Array=a[Mesh.ARRAY_INDEX]
   for j in range(0,ix.size(),3):
    var x=v[ix[j]];var y=v[ix[j+1]];var z=v[ix[j+2]];var normal=(y-x).cross(z-x)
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
  if bad or boundary or vol>=0:errors.append([label,node.name,bad,boundary,vol])
  checks+=1
func run():
 for material in ["braided_natural_rope","plant_fiber","leather","rawhide","canvas","natural_rubber"]:
  for seed_value in [4,731,9021]:
   for diameter in [.022,.048]:
    for length in [.35,1.1]:
     var cfg={"profile_id":"club","parameters":{"length":length,"thickness":diameter,"curvature":.04},"materials":{"body":"hardwood","wrap":material},"optional_components":{"grip":true},"attachments":{},"seed":seed_value,"quality":.3,"condition":.4,"lod":seed_value%3}
     var root=U.generate({"id":"hammer_weapon"},cfg)
     if not root.has_node("FittedGrip"):errors.append("missing grip")
     else:
      var grip=root.get_node("FittedGrip")
      if float(grip.get_meta("coverage_length_m",0))<length*.20:errors.append("token grip")
      var triangles=0
      for part in grip.find_children("*","MeshInstance3D",true,false):
       for surface in part.mesh.get_surface_count():triangles+=part.mesh.surface_get_array_index_len(surface)/3
      if triangles>11000:errors.append(["grip polygon budget",triangles])
      audit(grip,material+str(seed_value)+str(diameter)+str(length))
      if material in ["braided_natural_rope","plant_fiber"] and not grip.has_node("ContinuousCord"):errors.append("cord not modeled")
      if grip.has_node("ContinuousCord"):
       var cord=grip.get_node("ContinuousCord");var path=cord.get_meta("contact_path");var radius:float=cord.get_meta("cord_radius");var hp=root.get_meta("handle_profile")
       for point in path:
        var u:float=point.y/length*(hp.size()-1);var k:int=mini(int(u),hp.size()-2);var row:Array=hp[k];var next:Array=hp[k+1];var t:float=u-k
        var cx:float=lerpf(row[1],next[1],t);var rx:float=lerpf(row[2],next[2],t);var rz:float=lerpf(row[3],next[3],t)
        var angle:float=atan2((point.z)/(rz+radius*.7),(point.x-cx)/(rx+radius*.7));var py:float=point.y/length
        var irregularity:float=.008+(1-.3)*.025+(1-.4)*.014
        var uneven:float=1+irregularity*(sin(angle*3+py*5+seed_value*.13)*.6+cos(angle*5-py*3)*.4)
        var surface:=Vector3(cos(angle)*rx*uneven+.04*sin(py*PI)*py,point.y,sin(angle)*rz*uneven)
        if point.distance_to(surface)>radius*1.05:errors.append("detached cord contact")
     root.free()
     cfg.optional_components.grip=false
     root=U.generate({"id":"hammer_weapon"},cfg)
     if root.has_node("FittedGrip"):errors.append("disabled grip remains")
     root.free()
 print("CLUB_GRIP checks ",checks," errors ",errors)
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/club_grip_construction_test.json",FileAccess.WRITE);f.store_string(JSON.stringify({"checks":checks,"errors":errors},"\t"));quit(0 if errors.is_empty() else 1)
