extends "res://studio_sources/PredatorIsleItemGenerator/tests/UtilityMaterialRevisionTest.gd"
func run()->void:
 var records=[]
 for id in ["pickaxe","hammer_weapon","shovel","hoe"]:
  var seen={}
  for material in ["steel","gold","granite","flint","hardwood","bone","hard_polymer"]:
   for lod in [0,2]:
    for diameter in [.022,.048]:
     var cfg=R.default_config(id);cfg.materials.head=material;cfg.materials.fittings="braided_natural_rope" if material in ["granite","flint","bone"] else "steel";cfg.parameters.thickness=diameter;cfg.lod=lod;cfg.seed=731 if lod==0 else 1234
     cfg.profile_id={"pickaxe":"long_pickaxe","hammer_weapon":"utility_hammer","shovel":"shovel","hoe":"hoe"}[id]
     cfg.optional_components={}
     var root=U.generate({"id":id},cfg);cases+=1
     inspect(root,id+"/"+material+"/"+str(diameter)+"/"+str(lod))
     if lod==0 and diameter==.022:seen[material]=digest(root)
     records.append({"id":id,"material":material,"diameter":diameter,"lod":lod,"construction":root.get_meta("head_construction",""),"digest":digest(root)})
     root.free()
  for material in ["granite","hardwood","hard_polymer"]:
   if seen[material]==seen.steel:failures.append(id+" recolored metal construction: "+material)
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/utility_head_construction.json",FileAccess.WRITE);f.store_string(JSON.stringify({"cases":cases,"triangles_checked":triangle_count,"errors":failures,"records":records},"\t"))
 print("UTILITY_HEAD_CONSTRUCTION ",cases," errors ",failures.size())
 for failure in failures.slice(0,30):print(failure)
 quit(0 if failures.is_empty() else 1)
