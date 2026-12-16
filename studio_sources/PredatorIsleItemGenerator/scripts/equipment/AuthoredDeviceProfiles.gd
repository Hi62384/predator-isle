extends RefCounted
## Fitted exterior components from the Item Studio authored device catalog.
const P=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/PremadeAssetLoader.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
static var generator=preload("res://scripts/csharp/items/ItemAuthoredDevices.cs").new()

static func supports(id:String)->bool:return generator.Supports(id)

static func generate(bp:Dictionary,c:Dictionary)->Node3D:
	var load_asset:=func(profile:String,path:String)->Node3D:
		return P.generate({"id":profile,"asset_path":path},c)
	var make_material:=func(id:String,condition:float,seed_value:int,quality:float)->Material:
		return M.make(id,condition,seed_value,quality)
	var add_mount:=func(root:Node3D,mesh:Mesh)->MeshInstance3D:
		return G.mesh_node(root,mesh,"Mounted rear bracket",M.make("steel"),"steel")
	var result=generator.Generate(str(bp.get("id","")),c,load_asset,make_material,add_mount)
	return G.finish(result) if result!=null else null
