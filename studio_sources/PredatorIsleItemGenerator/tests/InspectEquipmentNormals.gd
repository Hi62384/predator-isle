extends SceneTree
## Real failure gate: full triangle orientations and welded directed-edge closure.
## The former cheek-only printout missed inverted closures and always exited zero.
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const P=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ProceduralEquipment.gd")
var failures:Array=[]
func _init():call_deferred("run")
func key(v:Vector3)->String:return "%d,%d,%d"%[roundi(v.x*1000000),roundi(v.y*1000000),roundi(v.z*1000000)]
func run():
 var records:Array=[]
 for id in ["axe","knife","machete","club","improvised_melee_weapon"]:
  var root=P.generate(R.get_blueprint(id),R.default_config(id))
  for n in root.find_children("*","MeshInstance3D",true,false):
   var edges:Dictionary={};var volume:float=0;var bad:int=0;var triangles:int=0
   for surface in n.mesh.get_surface_count():
    var a=n.mesh.surface_get_arrays(surface);var v:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var ix:PackedInt32Array=a[Mesh.ARRAY_INDEX];var ns:PackedVector3Array=a[Mesh.ARRAY_NORMAL]
    if ix.is_empty():
     for j in v.size():ix.append(j)
    for j in range(0,ix.size(),3):
     var p:Vector3=v[ix[j]];var q:Vector3=v[ix[j+1]];var r:Vector3=v[ix[j+2]];var cross_value:Vector3=(q-p).cross(r-p);triangles+=1
     volume+=p.dot(q.cross(r))/6
     if cross_value.length_squared()<1e-20 or cross_value.normalized().dot((ns[ix[j]]+ns[ix[j+1]]+ns[ix[j+2]]).normalized())>=-0.00001:bad+=1
     var points:Array=[p,q,r]
     for e in range(3):
      var ka=key(points[e]);var kb=key(points[(e+1)%3]);var k=ka+"|"+kb if ka<kb else kb+"|"+ka
      if not edges.has(k):edges[k]=[0,0]
      edges[k][0]+=1;edges[k][1]+=1 if ka<kb else -1
   var defects:int=0
   for e in edges.values():
    if e[0]!=2 or e[1]!=0:defects+=1
   var record={"id":id,"part":n.name,"triangles":triangles,"normal_errors":bad,"directed_edge_errors":defects,"signed_volume":volume};records.append(record)
   if bad or defects or volume>=0:failures.append(record)
  root.free()
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/full_normal_gate.json",FileAccess.WRITE);f.store_string(JSON.stringify({"records":records,"failures":failures},"\t"));print("FULL_NORMAL_GATE ",records.size()," parts; failures ",failures.size());quit(0 if failures.is_empty() else 1)
