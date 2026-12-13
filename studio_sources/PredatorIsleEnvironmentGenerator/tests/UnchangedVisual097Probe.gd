extends SceneTree
## Fast deterministic payload check across released baseline and candidate.
## Rendering/material pixel equivalence is checked separately by final packed probe.
const PG=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const DNA=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropDNA.gd")
func _initialize():call_deferred("run")
func digest(value:Variant)->String:
 var h:=HashingContext.new();h.start(HashingContext.HASH_SHA256);h.update(var_to_bytes(value));return h.finish().hex_encode()
func run():
 var args=OS.get_cmdline_user_args();assert(args.size()==2)
 var generator=PG.new();generator.prepare();assert(generator.errors.is_empty());var rows:Array=[]
 for id in args[1].split(","):
  for seed_value in [731,785122]:
   for quality in 3:
    var payload=generator.generate(generator.definitions_by_id[id],DNA.normalize({"seed":seed_value,"quality":quality}))
    assert(not payload.has("error"));var parts:Array=[]
    for part in payload.parts:
     var stable:Dictionary={}
     for key in ["name","vertices","indices","normals","uvs","colors","material"]:
      if part.has(key):stable[key]=part[key]
     parts.append(digest(stable))
    rows.append({"id":id,"seed":seed_value,"quality":quality,"parts":parts,"components":digest(payload.components)})
 FileAccess.open(args[0],FileAccess.WRITE).store_string(JSON.stringify({"rows":rows,"scope":"Exact deterministic mesh, material descriptor and assembly-component payload comparison; no rendered appearance certification."},"\t"));quit()
