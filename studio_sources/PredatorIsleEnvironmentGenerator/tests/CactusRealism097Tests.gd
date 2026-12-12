extends SceneTree
const Plant=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/PlantGenerator.gd")
const Cactus=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/CactusGeometry.gd")
const G=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/BotanicalGeometry.gd")
const Old=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/cactus_realism097/baseline/CactusGeometry.gd")
func _initialize():
 var catalog=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json"))
 var errors=[];var rows=[]
 for d in catalog:
  if d.prop_id not in ["plant_prickly_pear_cactus","plant_barrel_cactus","plant_columnar_cactus"]:continue
  for seed in [0,1,3,6,17,25,31,731,785122,963173]:
   for q in 3:
    var dna={"seed":seed,"quality":q,"size":1.0,"variation":.55,"detail":.65,"weathering":.15,"damage":0.0,"params":{}}
    var payload=Plant.generate(d,dna);var triangles=0;var minimum=INF
    for part in payload.parts:
     triangles+=part.indices.size()/3
     if part.name=="living_stems" and open_edges(part)>0:errors.append("open body %s s%d q%d"%[d.prop_id,seed,q])
     for p in part.vertices:minimum=minf(minimum,p.y)
     for n in part.normals:
      if not n.is_finite() or absf(n.length()-1)>.002:errors.append("normal "+str(d.prop_id))
    var budget=[1333,4000,8000][q]
    if triangles>budget:errors.append("budget %s s%d q%d %d/%d"%[d.prop_id,seed,q,triangles,budget])
    if absf(minimum)>.00001:errors.append("ground "+str(d.prop_id))
    for c in payload.metadata.construction.get("joint_contacts",[]):
     if c.parent_surface_fraction_squared>1.0:errors.append("pad contact")
    if d.prop_id!="plant_prickly_pear_cactus":
     var a=G.part("body",{});var b=G.part("spines",{});var c=G.part("body",{});var e=G.part("spines",{})
     var rng=RandomNumberGenerator.new();rng.seed=seed
     var rng2=RandomNumberGenerator.new();rng2.seed=seed
     Cactus.build(a,b,d.prop_id,1.8,1,q,rng);Old.build(c,e,d.prop_id,1.8,1,q,rng2)
     if var_to_bytes(a)!=var_to_bytes(c) or var_to_bytes(b)!=var_to_bytes(e):errors.append("non-opuntia geometry changed")
    rows.append({"id":d.prop_id,"seed":seed,"q":q,"triangles":triangles,"min_y":minimum})
 var f=FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/cactus_realism097/tests.json",FileAccess.WRITE);f.store_string(JSON.stringify({"passed":errors.is_empty(),"errors":errors,"rows":rows},"\t"));f.close()
 print("CACTUS097 ",rows.size()," ",errors);quit(0 if errors.is_empty() else 1)

func open_edges(part):
 var weld={};var map=[];var edges={}
 for p in part.vertices:
  var key=p.snapped(Vector3.ONE*.000001)
  if not weld.has(key):weld[key]=weld.size()
  map.append(weld[key])
 for i in range(0,part.indices.size(),3):
  for j in 3:
   var a=map[part.indices[i+j]];var b=map[part.indices[i+(j+1)%3]];var k=Vector2i(mini(a,b),maxi(a,b));edges[k]=edges.get(k,0)+1
 var count=0
 for k in edges:
  if edges[k]!=2:count+=1
 return count
