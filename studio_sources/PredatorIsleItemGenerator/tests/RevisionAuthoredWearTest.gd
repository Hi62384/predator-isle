extends SceneTree
const P=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/PremadeAssetLoader.gd")
var fails:Array=[]
func check(ok:bool,msg:String)->void:
	if not ok:fails.append(msg)
func _init()->void:call_deferred("run")
func run()->void:
	var source:=StandardMaterial3D.new();source.resource_name="REALISM_blued";source.metallic=1
	var im:=Image.create(32,32,false,Image.FORMAT_RGBA8);im.fill(Color(.35,.39,.42,1))
	source.albedo_texture=ImageTexture.create_from_image(im);source.normal_texture=source.albedo_texture
	var original=source.albedo_texture.get_image().get_data()
	var pristine=P._finish_material(source,"steel",1,1,731)
	var worn=P._finish_material(source,"steel",.1,1,731)
	var crude=P._finish_material(source,"steel",1,.1,731)
	check(source.albedo_texture.get_image().get_data()==original,"source map mutated")
	check(pristine.albedo_texture==source.albedo_texture,"pristine source texture lost")
	check(worn.normal_texture==source.normal_texture,"normal detail replaced")
	check(worn.albedo_texture.get_image().get_data()!=crude.albedo_texture.get_image().get_data(),"wear conflated with quality")
	check(worn.get_meta("wear_family")=="ferrous","carbon steel not ferrous")
	check(P._finish_material(source,"stainless_steel",.1,1,731).get_meta("wear_family")=="stainless","stainless rust")
	for finish in ["aluminum","titanium_alloy"]:
		var changed=P._finish_material(source,finish,.1,1,731)
		check(changed.albedo_color!=worn.albedo_color,finish+" cosmetic finish inert")
		check(changed.get_meta("wear_family")!="ferrous",finish+" incorrect red rust")
	for label in ["Graphite anodized alloy","REALISM_stainless","Titanium housing","Unknown plated metal"]:
		var m:StandardMaterial3D=source.duplicate();m.resource_name=label
		check(P._finish_material(m,"steel",.1,1,731).get_meta("wear_family")!="ferrous",label+" rust")
	var glass:StandardMaterial3D=source.duplicate();glass.resource_name="Optical lens";glass.transparency=BaseMaterial3D.TRANSPARENCY_ALPHA
	check(P._finish_material(glass,"steel",.1,.1,731).albedo_texture==glass.albedo_texture,"optical map corrupted")
	var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/authored_material_wear.json",FileAccess.WRITE);f.store_string(JSON.stringify({"failures":fails,"source_maps_preserved":fails.is_empty()},"\t"))
	print("AUTHORED WEAR TEST failures=",fails);quit(0 if fails.is_empty() else 1)
