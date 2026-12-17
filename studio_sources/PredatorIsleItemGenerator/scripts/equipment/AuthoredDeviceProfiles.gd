extends RefCounted
## Fitted exterior components from the Item Studio authored device catalog.
const P=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/PremadeAssetLoader.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
class Assets extends RefCounted:
	func load_asset(profile:String,path:String,config:Dictionary)->Node3D:
		return P.generate({"id":profile,"asset_path":path},config)

	func make_material(id:String,condition:float,seed_value:int,quality:float)->Material:
		return M.make(id,condition,seed_value,quality)

	func add_mount(root:Node3D,mesh:Mesh)->MeshInstance3D:
		return G.mesh_node(root,mesh,"Mounted rear bracket",M.make("steel"),"steel")

static var assets=Assets.new()
static var generator=preload("res://scripts/csharp/items/ItemAuthoredDevices.cs").new()

static func supports(id:String)->bool:return generator.Supports(id)

static func generate(bp:Dictionary,c:Dictionary)->Node3D:
	var result=generator.Generate(str(bp.get("id","")),c,assets)
	return G.finish(result) if result!=null else null
