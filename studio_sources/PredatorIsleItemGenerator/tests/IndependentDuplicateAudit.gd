extends SceneTree
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
var groups:Dictionary={}
var records:Array=[]
func _init()->void:call_deferred("run")
func collect(n:Node,t:Transform3D,out:Array)->void:
 if n is Node3D:t=t*n.transform
 if n is MeshInstance3D and n.mesh:
  for s in n.mesh.get_surface_count():
   var a=n.mesh.surface_get_arrays(s)
   var vs=a[Mesh.ARRAY_VERTEX];var ix=a[Mesh.ARRAY_INDEX]
   if ix==null or ix.size()==0:
    for v in vs:out.append(t*v)
   else:
    for i in ix:out.append(t*vs[i])
 for c in n.get_children():collect(c,t,out)
func digest(v:Array)->String:
 if v.is_empty():return "empty"
 var lo:Vector3=v[0];var hi:Vector3=v[0]
 for p in v:lo=lo.min(p);hi=hi.max(p)
 var size=hi-lo
 # Per-axis unit-box normalization ignores absolute size and proportions, but retains every relative profile/topology detail.
 for k in 3:if size[k]<.000001:size[k]=1
 var faces:Array[String]=[]
 for i in range(0,v.size()-2,3):
  var pts:Array[String]=[]
  for j in 3:
   var p=(v[i+j]-lo)/size
   pts.append("%d,%d,%d"%[roundi(p.x*10000),roundi(p.y*10000),roundi(p.z*10000)])
  pts.sort();faces.append(";".join(pts))
 faces.sort()
 return ("|".join(faces)).sha256_text()
func run()->void:
 for bp in R.all():
  var result=G.generate(R.default_config(bp.id))
  if result.root==null:continue
  var vertices:Array=[];collect(result.root,Transform3D.IDENTITY,vertices)
  var hash=digest(vertices);result.root.free()
  var record={"id":bp.id,"family":bp.family,"method":bp.method,"hash":hash,"triangles":vertices.size()/3}
  records.append(record)
  if not groups.has(hash):groups[hash]=[]
  groups[hash].append(record)
 var duplicates:Array=[]
 for h in groups:
  if groups[h].size()>1:duplicates.append(groups[h])
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/independent/duplicates.json",FileAccess.WRITE);f.store_string(JSON.stringify({"note":"Triangle soup sorted independent of node names, material colors, face/vertex ordering, translation and per-axis scale. Quantized unit-box coordinates at1e-4. Flags require semantic review; not proof of unacceptable reuse.","duplicate_groups":duplicates,"items":records},"\t"));f.close()
 print(JSON.stringify(duplicates,"\t"));quit()
