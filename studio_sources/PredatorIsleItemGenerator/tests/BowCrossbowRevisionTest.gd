extends SceneTree
const B=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/BowCrossbowConstruction.gd")
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const C=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ContactValidator.gd")
var failures:Array=[]
var records:Array=[]
var checks:int=0
func _init():call_deferred("run")
func check(ok:bool,msg:String):
 checks+=1
 if not ok:failures.append(msg)
func key(p:Vector3)->String:return "%d,%d,%d"%[roundi(p.x*1e6),roundi(p.y*1e6),roundi(p.z*1e6)]
func inspect(root:Node3D,label:String)->String:
 var digest:=HashingContext.new();digest.start(HashingContext.HASH_SHA256)
 for node in root.get_children():
  if not node is MeshInstance3D:continue
  var volume:float=0;var edges:Dictionary={};var directions:Dictionary={};var normal_bad:int=0;var degenerate:int=0
  for surface in node.mesh.get_surface_count():
   var a:Array=node.mesh.surface_get_arrays(surface);var v:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var ix:PackedInt32Array=a[Mesh.ARRAY_INDEX];var ns:PackedVector3Array=a[Mesh.ARRAY_NORMAL]
   digest.update(v.to_byte_array());digest.update(ix.to_byte_array())
   for p in v:check(p.is_finite(),label+" finite "+node.name)
   for i in range(0,ix.size(),3):
    var p:Vector3=v[ix[i]];var q:Vector3=v[ix[i+1]];var rr:Vector3=v[ix[i+2]];var face:Vector3=(q-p).cross(rr-p)
    if face.length_squared()<1e-20:degenerate+=1;continue
    volume+=p.dot(q.cross(rr))/6
    var normal:Vector3=ns[ix[i]]+ns[ix[i+1]]+ns[ix[i+2]]
    if face.normalized().dot(normal.normalized())>.0001:normal_bad+=1
    for j in range(3):
     var ka:String=key(v[ix[i+j]]);var kb:String=key(v[ix[i+(j+1)%3]]);var e:String=ka+"/"+kb if ka<kb else kb+"/"+ka
     edges[e]=edges.get(e,0)+1;directions[e]=directions.get(e,0)+(1 if ka<kb else -1)
  var bad_edges:int=0
  for e in edges:
   if edges[e]!=2 or directions[e]!=0:bad_edges+=1
  check(volume<0,label+" outward "+node.name+" volume "+str(volume));check(degenerate==0,label+" degenerate "+node.name);check(normal_bad==0,label+" normals "+node.name+" "+str(normal_bad));check(bad_edges==0,label+" edges "+node.name+" "+str(bad_edges))
 var contact:=C.validate(root);check(contact.passed,label+" contacts "+str(contact.failures))
 records.append({"label":label,"contacts":contact})
 return digest.finish().hex_encode()
func run():
 for id in ["bow","crossbow"]:
  var base:Dictionary=R.default_config(id);base.quality=1;base.condition=1
  var hashes:Array=[]
  for seed_value in [4,73,731]:
   var c:Dictionary=base.duplicate(true);c.seed=seed_value
   var root:=Node3D.new();B.build(root,c,id)
   var h:String=inspect(root,id+" seed"+str(seed_value));hashes.append(h);root.free()
   var duplicate:=Node3D.new();B.build(duplicate,c,id);check(h==inspect(duplicate,id+" repeated"+str(seed_value)),id+" deterministic");duplicate.free()
  check(hashes[0]!=hashes[1] and hashes[1]!=hashes[2],id+" visible seed geometry")
  for low in [true,false]:
   for material in ["hardwood","bamboo","composite"] if id=="bow" else ["hardwood","polymer","composite"]:
    var c:Dictionary=base.duplicate(true);c.materials.body=material;c.parameters.length=(.8 if low else 2.2) if id=="bow" else (.55 if low else .95)
    if id=="crossbow":c.parameters.width=.5 if low else .9;c.parameters.thickness=.04 if low else .075
    c.parameters.limb_width=.025 if low else .045;c.quality=.1;c.condition=.2
    var root:=Node3D.new();B.build(root,c,id);inspect(root,id+" "+material+str(low));root.free()
 for id in ["bow","crossbow"]:
  var cfg:Dictionary=R.default_config(id)
  var specs:Dictionary={"limb_width":[.025,.055],"recurve":[0.0,1.0],"grip_length":[.10,.20]} if id=="bow" else {"stock_drop":[.015,.055],"limb_width":[.022,.045]}
  for parameter in specs:
   var digests:Array=[]
   for value in specs[parameter]:
    var c:Dictionary=cfg.duplicate(true);c.parameters[parameter]=value
    var root:=Node3D.new();B.build(root,c,id);digests.append(inspect(root,id+" "+parameter+str(value)));root.free()
   check(digests[0]!=digests[1],id+" unique control "+parameter)
  if id=="crossbow":
   var hashes:Array=[]
   for material in ["hardwood","steel","composite"]:
    var c:Dictionary=cfg.duplicate(true);c.materials.limbs=material
    var root:=Node3D.new();B.build(root,c,id);hashes.append(inspect(root,id+" limb "+material));root.free()
   check(hashes[0]!=hashes[1] and hashes[1]!=hashes[2],"material specific limb sections")
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/bow_crossbow_test.json",FileAccess.WRITE);f.store_string(JSON.stringify({"checks":checks,"failures":failures,"records":records},"\t"))
 print("BOW_CROSSBOW ",checks," checks, ",failures.size()," failures ",failures);quit(0 if failures.is_empty() else 1)
