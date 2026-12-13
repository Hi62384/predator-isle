extends SceneTree
const P=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ProceduralEquipment.gd")
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ProfileBackendRegistry.gd")
const Contact=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ContactValidator.gd")
var failures:Array=[]
var checks:=0
func _init()->void:call_deferred("run")
func key(v:Vector3)->String:return "%d,%d,%d"%[roundi(v.x*1000000),roundi(v.y*1000000),roundi(v.z*1000000)]
func audit(root:Node3D,label:String)->void:
	for n in root.find_children("*","MeshInstance3D",true,false):
		var edges:Dictionary={};var volume:=0.0;var bad:=0
		for si in n.mesh.get_surface_count():
			var a=n.mesh.surface_get_arrays(si);var vv:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var nn:PackedVector3Array=a[Mesh.ARRAY_NORMAL];var ix:PackedInt32Array=a[Mesh.ARRAY_INDEX]
			if ix.is_empty():for j in vv.size():ix.append(j)
			for i in range(0,ix.size(),3):
				var p:Vector3=vv[ix[i]];var q:Vector3=vv[ix[i+1]];var r:Vector3=vv[ix[i+2]];var cr:Vector3=(q-p).cross(r-p)
				if not p.is_finite() or cr.length_squared()<1e-20 or cr.normalized().dot((nn[ix[i]]+nn[ix[i+1]]+nn[ix[i+2]]).normalized())>=-.00001:bad+=1
				volume+=p.dot(q.cross(r))/6
				for edge in [[key(p),key(q)],[key(q),key(r)],[key(r),key(p)]]:
					var forward:bool=edge[0]<edge[1];var k:String=edge[0]+"|"+edge[1] if forward else edge[1]+"|"+edge[0]
					if not edges.has(k):edges[k]=[0,0]
					edges[k][0]+=1;edges[k][1]+=1 if forward else -1
		var defects:=0
		for e in edges.values():if e[0]!=2 or e[1]!=0:defects+=1
		checks+=1
		if bad or defects or volume>=0:failures.append({"item":label,"part":n.name,"normal_errors":bad,"edge_errors":defects,"volume":volume})
	var result:=Contact.validate(root);checks+=1
	if not result.passed:failures.append({"item":label,"contact_errors":result.failures})
func run()->void:
	var cases:=0
	for id in ["knife","machete","spear","torch"]:
		var bp:Dictionary=R.get_blueprint(id)
		for handle in ["hardwood","bamboo","polymer","steel"]:
			for fitting in bp.materials.fittings:
				for extreme in [false,true]:
					var cfg:Dictionary=R.default_config(id);cfg.materials.handle=handle;cfg.materials.fittings=fitting;cfg.seed=2 if extreme else 731;cfg.lod=0 if extreme else 1
					for attachment in cfg.attachments:cfg.attachments[attachment]=true
					if extreme:
						cfg.parameters.length=bp.parameters[0].max
						if id in ["knife","machete"]:cfg.parameters.width=.02;cfg.parameters.thickness=.002
						else:cfg.parameters.thickness=.05
					if id in ["knife","spear"] and extreme:cfg.materials.head="obsidian"
					var root:=P.generate(bp,cfg);audit(root,"%s/%s/%s/%s"%[id,handle,fitting,extreme]);root.free();cases+=1
	var file:=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/melee_material_revision.json",FileAccess.WRITE);file.store_string(JSON.stringify({"cases":cases,"checks":checks,"failures":failures},"\t"));print("MELEE REVISION ",cases," cases ",checks," checks failures ",failures.size())
	for failure in failures.slice(0,12):print(failure)
	quit(0 if failures.is_empty() else 1)
