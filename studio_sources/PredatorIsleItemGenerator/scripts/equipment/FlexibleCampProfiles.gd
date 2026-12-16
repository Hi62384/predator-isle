extends RefCounted
## Cloth assemblies with geometrically continuous cloth and supported ties.
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
static var generator=preload("res://scripts/csharp/items/ItemFlexibleCamp.cs").new()

static func supports(id:String)->bool:return id in ["tent","tarp_shelter","bedroll"]
static func p(c:Dictionary,k:String,d:float)->float:return float(c.get("parameters",{}).get(k,d))
static func piece(root:Node3D,mesh:Mesh,label:String,c:Dictionary,key:String="body",fixed:String="")->MeshInstance3D:
	var mid:String=fixed if fixed!="" else str(c.get("materials",{}).get(key,"heavy_fabric" if key=="body" else "woven_rope"))
	var node:=G.mesh_node(root,mesh,label,M.make(mid,float(c.get("condition",1)),int(c.get("seed",0))),mid)
	return node
class Parts extends RefCounted:
	var root:Node3D
	var config:Dictionary

	func _init(target:Node3D,settings:Dictionary)->void:
		root=target
		config=settings

	func add_part(mesh:Mesh,label:String,slot:String,fixed_material:String)->MeshInstance3D:
		return piece(root,mesh,label,config,slot,fixed_material)

static func generate(root:Node3D,c:Dictionary,id:String)->void:
	var parts:=Parts.new(root,c)
	generator.Generate(root,c,id,parts)
