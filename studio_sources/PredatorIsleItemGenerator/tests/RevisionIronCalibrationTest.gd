extends SceneTree
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
var fails:Array=[]
func avg(m:StandardMaterial3D)->Color:
	var im=m.albedo_texture.get_image();if im.is_compressed():im.decompress()
	im=im.duplicate();im.resize(16,16,Image.INTERPOLATE_BILINEAR)
	var c:=Color(0,0,0,0)
	for y in 16:
		for x in 16:c+=im.get_pixel(x,y)*m.albedo_color
	return c/256.0
func _init()->void:call_deferred("run")
func run()->void:
	var rows:Array=[]
	for id in ["iron","steel","stainless_steel","aluminum","titanium_alloy","copper","bronze"]:
		var m=M.make(id,1,731,1);var c=avg(m)
		rows.append({"id":id,"average_effective_albedo_srgb":[c.r,c.g,c.b],"roughness":m.roughness})
		if id=="iron" and (c.r<.45 or c.r>.66 or absf(c.r-c.b)>.055):fails.append("Iron should be readable neutral mid-grey, not black or white paint")
	var aged=M.make("iron",.1,731,1)
	if aged.get_meta("wear_family")!="ferrous":fails.append("Iron lost appropriate rust")
	if avg(aged)==avg(M.make("iron",1,731,1)):fails.append("Iron condition inert")
	var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/iron_calibration.json",FileAccess.WRITE);f.store_string(JSON.stringify({"palette":rows,"failures":fails,"source_iron_before":[.152,.149,.142],"scope":"PBR base-colour energy check, native reflection/readability review still required."},"\t"))
	print("IRON CALIBRATION failures=",fails);quit(0 if fails.is_empty() else 1)
