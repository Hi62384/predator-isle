extends RefCounted
## Static arrow and bolt assets with distinct visual component geometry.
const B=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ArcheryFamilyProfiles.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
static var generator=preload("res://scripts/csharp/items/ItemProjectileProfiles.cs").new()

static func supports(id:String)->bool:return id in ["arrows","crossbow_bolts"]

static func generate(bp:Dictionary,c:Dictionary)->Node3D:
	if not supports(str(bp.get("id",""))) or str(c.get("profile_id","")) not in ["arrow","bolt"]:return null
	var bamboo:=B.mid(c,"shaft","hardwood")=="bamboo"
	var stone:=M.material_family(B.mid(c,"tip","steel"))=="stone"
	var add_part:=func(root:Node3D,mesh:Mesh,label:String,config:Dictionary,slot:String,fallback:String)->MeshInstance3D:
		return B.part(root,mesh,label,config,slot,fallback)
	return generator.Generate(c,add_part,bamboo,stone)
