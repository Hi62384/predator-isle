extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ProfileBackendRegistry.gd")
const H=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/HybridEquipment.gd")
const C=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ContactValidator.gd")
var failures:Array=[]
var records:Array=[]
func _init()->void:call_deferred("run")
func run()->void:
	for id in ["harvesting_basket","ore_collection_container"]:
		var bp:=R.get_blueprint(id)
		for body in ["plant_fiber","bamboo"] if id=="harvesting_basket" else ["hardwood","steel"]:
			for mode in ["default","min","max"]:
				for seed_value in [1,731]:
					var cfg:=R.default_config(id);cfg.seed=seed_value;cfg.materials.body=body
					cfg.materials.fittings="plant_fiber" if id=="harvesting_basket" else "steel"
					cfg.materials.handle="hardwood"
					if mode!="default":
						for p in bp.parameters:cfg.parameters[p.id]=p[mode]
					var root:=H.generate(bp,cfg);var contacts:=C.validate(root)
					if not contacts.passed:failures.append(id+" "+body+" "+mode+" "+str(seed_value)+": "+str(contacts.failures))
					var handles:=0;var triangles:=0
					for child in root.get_children():
						if str(child.name).begins_with("CarryHandle"):handles+=1
						for part in child.get_meta("source_parts",[]):
							if str(part.get("source_path","")).begins_with("CarryHandle"):handles+=1
						if child is MeshInstance3D:
							for surface in child.mesh.get_surface_count():
								var a:Array=child.mesh.surface_get_arrays(surface);var v:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var indices:PackedInt32Array=a[Mesh.ARRAY_INDEX]
								triangles+=(indices.size() if not indices.is_empty() else v.size())/3
								for point in v:
									if not point.is_finite():failures.append(id+" nonfinite")
								var normals:PackedVector3Array=a[Mesh.ARRAY_NORMAL]
								var count:int=indices.size() if not indices.is_empty() else v.size()
								for k in range(0,count,3):
									var i0:int=indices[k] if not indices.is_empty() else k;var i1:int=indices[k+1] if not indices.is_empty() else k+1;var i2:int=indices[k+2] if not indices.is_empty() else k+2
									var cross:Vector3=(v[i1]-v[i0]).cross(v[i2]-v[i0])
									if cross.length_squared()>1e-16 and cross.normalized().dot((normals[i0]+normals[i1]+normals[i2]).normalized())>.15:failures.append(id+" "+str(child.name)+" vertex"+str(i0)+" face/normal mismatch "+str(child.get_meta("source_parts",[])));break
					if handles!=(1 if id=="harvesting_basket" else 2):failures.append(id+" functional handle count")
					if id=="harvesting_basket" and root.has_node("BasketBody"):failures.append(id+" opaque duplicate pail remains")
					records.append({"id":id,"body":body,"mode":mode,"seed":seed_value,"triangles":triangles,"handles":handles,"contacts":contacts.checked,"construction_family":root.get_meta("construction_family","")})
					root.free()
	var f:=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/basket_carrier_revision.json",FileAccess.WRITE);f.store_string(JSON.stringify({"records":records,"failures":failures},"\t"))
	print("BASKET/CARRIER ",records.size()," cases; failures=",failures)
	quit(0 if failures.is_empty() else 1)
