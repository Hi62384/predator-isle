extends SceneTree
const AX=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/MaterialToolConstruction.gd")
const Contact=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ContactValidator.gd")
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ProfileBackendRegistry.gd")
var failures:Array=[]
var checks:=0
func _init()->void:call_deferred("run")
func check(ok:bool,label:String)->void:
	checks+=1
	if not ok:failures.append(label)
func key(v:Vector3)->String:return "%d,%d,%d"%[roundi(v.x*1000000),roundi(v.y*1000000),roundi(v.z*1000000)]
func mesh_audit(n:MeshInstance3D,label:String)->void:
	var edges:Dictionary={};var volume:=0.0;var deg:=0;var bad_normal:=0
	for si in n.mesh.get_surface_count():
		var ar=n.mesh.surface_get_arrays(si);var vv:PackedVector3Array=ar[Mesh.ARRAY_VERTEX];var nn:PackedVector3Array=ar[Mesh.ARRAY_NORMAL];var ids=ar[Mesh.ARRAY_INDEX]
		var count:int=ids.size() if ids!=null and ids.size()>0 else vv.size()
		for i in range(0,count,3):
			var ia:int=ids[i] if ids!=null and ids.size()>0 else i;var ib:int=ids[i+1] if ids!=null and ids.size()>0 else i+1;var ic:int=ids[i+2] if ids!=null and ids.size()>0 else i+2
			var a:=vv[ia];var b:=vv[ib];var c:=vv[ic];var cross:Vector3=(b-a).cross(c-a)
			if cross.length_squared()<1e-20:deg+=1
			if cross.dot(nn[ia]+nn[ib]+nn[ic])>1e-10:bad_normal+=1
			volume+=a.dot(b.cross(c))/6
			for pair in [[key(a),key(b)],[key(b),key(c)],[key(c),key(a)]]:
				pair.sort();var k:String=pair[0]+"|"+pair[1];edges[k]=int(edges.get(k,0))+1
	check(deg==0,label+" degenerates "+str(deg));check(bad_normal==0,label+" front-normal "+str(bad_normal))
	if n.name in ["ForgedHead","KnappedStoneHead","Handle"]:
		var boundary:=0
		for e in edges.values():if e!=2:boundary+=1
		check(boundary==0,label+" closed boundary "+str(boundary));check(volume<0,label+" clockwise signed volume "+str(volume))
func run()->void:
	var records:Array=[]
	for handle in ["hardwood","bamboo","bone","horn","steel"]:
		for head in ["steel","stone","obsidian"]:
			for fittings in ["woven_rope","leather","steel"]:
				for diameter in [.018,.031,.055]:
					var cfg:Dictionary=default_cfg();cfg.materials={"handle":handle,"head":head,"fittings":fittings};cfg.parameters.thickness=diameter
					var root:=Node3D.new();AX.build(root,cfg);AX.grip_wrap(root,cfg)
					var label:String="%s/%s/%s/%.3f"%[handle,head,fittings,diameter]
					for n in root.find_children("*","MeshInstance3D",true,false):mesh_audit(n,label+"/"+n.name)
					var contact_result:=Contact.validate(root)
					check(contact_result.passed,label+" contact "+str(contact_result.failures))
					records.append(label);root.free()
	var cfg:Dictionary=default_cfg();var shapes:Array=[]
	for seed_value in [1,2,3,7,731,9999]:
		cfg.seed=seed_value;var d:=AX.design(cfg);var h:=AX.head_design(d);shapes.append(JSON.stringify(h)+JSON.stringify(AX.shaft(d,.3)))
	for i in range(shapes.size()):
		for j in range(i):check(shapes[i]!=shapes[j],"structural seed duplicate")
	var f:=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/axe_material_construction.json",FileAccess.WRITE);f.store_string(JSON.stringify({"checks":checks,"cases":records.size(),"failures":failures},"\t"))
	print("AXE_MATERIAL_CONSTRUCTION ",checks," checks, ",failures.size()," failures")
	for x in failures.slice(0,20):print(x)
	quit(0 if failures.is_empty() else 1)

func default_cfg()->Dictionary:
	return {"blueprint_id":"axe","seed":731,"quality":.8,"condition":.92,"lod":1,"materials":{"handle":"hardwood","head":"steel","fittings":"woven_rope"},"parameters":{"length":.72,"thickness":.031,"head_size":.22,"curvature":.025}}
