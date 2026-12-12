extends SceneTree
const B=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ConstructionStationProfiles.gd")
var errors=[]
func _init():call_deferred("run")
func run():
 var hashes=[];var records=[]
 for spec in [[1.,1.],[.1,1.],[1.,.1],[.1,.1]]:
  var c={"profile_id":"armor","parameters":{"width":1.60,"depth":.76,"work_height":.8575,"top_thickness":.065},"materials":{"work_surface":"steel","frame":"hardwood","connectors":"steel"},"optional_components":{"lower_shelf":true},"seed":731,"condition":spec[0],"quality":spec[1]}
  var root=B.generate({"id":"station_profile_backend"},c);var h=HashingContext.new();h.start(HashingContext.HASH_SHA256);var identities={}
  for node in root.find_children("*","MeshInstance3D",true,false):
   if node.get_meta("component_id","")!="functional_module":continue
   for surface in node.mesh.get_surface_count():
    var material=node.get_active_material(surface)
    var original=node.mesh.surface_get_material(surface)
    if material==original:errors.append([spec,"shared material mutated"])
    if material.get_meta("custom_surface",false)!=true:errors.append([spec,"missing custom surface preservation"])
    var name=str(material.get_meta("authored_source_name",""));identities[name]=str(material.get_meta("material_id",""))
    if material.normal_texture!=original.normal_texture or material.roughness_texture!=original.roughness_texture:errors.append([spec,name,"authored maps replaced"])
    if material.albedo_texture:h.update(material.albedo_texture.get_image().get_data())
  var digest=h.finish().hex_encode();hashes.append(digest)
  var doc=GLTFDocument.new();var state=GLTFState.new();var code=doc.append_from_scene(root,state)
  var id="armor_age_c%d_q%d"%[int(spec[0]*10),int(spec[1]*10)]
  if code==OK:code=doc.write_to_filesystem(state,"res://studio_sources/PredatorIsleItemGenerator/reports/revision/construction_exports/"+id+".glb")
  if code!=OK:errors.append([id,"export",code])
  records.append({"condition":spec[0],"quality":spec[1],"authored_identities":identities,"hash":digest});root.free()
 if hashes[0]==hashes[1] or hashes[0]==hashes[2] or hashes[1]==hashes[3]:errors.append("condition or quality inert on authored modules")
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/station_hybrid_age.json",FileAccess.WRITE);f.store_string(JSON.stringify({"records":records,"errors":errors},"  "));f.close();print("STATION_HYBRID_AGE ",errors);quit(0 if errors.is_empty() else 1)
