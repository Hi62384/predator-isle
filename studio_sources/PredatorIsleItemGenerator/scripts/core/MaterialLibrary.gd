extends RefCounted
## Shared PBR material resources. UV direction follows each component's construction.
## Properties are game-balancing profiles, never engineering specifications.
const Wear=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/materials/ConditionWear.gd")
static var _definitions: Dictionary = {}
const MAX_MATERIAL_TEMPLATES = 16
const AmbientPalette=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/AmbientCGPalette.gd")
static var _materials: Dictionary = {}
static var _textures: Dictionary = {}
static var _aliases:Dictionary={}
static func canonical_id(id:String)->String:
	if _aliases.is_empty():
		var data=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleItemGenerator/definitions/material_aliases.json"))
		if data is Dictionary:_aliases=data
	return str(_aliases.get(id,id))

static func material_family(id:String)->String:
	return str(get_definition(id).get("pool","unknown"))

## Separate renderability, load-bearing plausibility and functional suitability.
## Warnings permit experimental rigid constructions; these are gameplay judgements.
static func compatibility(material_id:String,component_role:String="body",intended_use:String="")->Dictionary:
	var d:=get_definition(material_id)
	var warnings:Array[String]=[]
	if d.is_empty():return {"constructible":false,"viable":false,"effective":false,"warnings":["Unknown material"]}
	var key:=canonical_id(material_id)
	var form:=str(d.get("geometry_class","rigid"))
	var rigid_role:=component_role in ["head","blade","handle","shaft","frame","body","plate","limb","receiver","barrel"]
	var flexible_role:=component_role in ["cord","string","rope","strap","wrap","lining","fabric"]
	var armor_use:=intended_use.begins_with("armor_")
	var non_tool_head:=armor_use or intended_use in ["torch","powered_light","electronic_crystal_device"]
	if intended_use=="torch" and component_role=="head":rigid_role=false
	if armor_use:
		# A garment head component is a hood/helmet, never a cutting tool head.
		rigid_role=intended_use in ["armor_rigid_plated","armor_bone_chitin"] and component_role in ["plate","hardened_panels","shoulder_guards","shell","head"]
		flexible_role=component_role in ["underlayer","lining","padding","quilting","insulation","hood"]
	if intended_use=="backpack_bag" and component_role in ["body","straps","backing","padding"]:rigid_role=false
	if intended_use in ["shelter","bedroll"] and component_role in ["body","cover","fabric","bedding","insulation"]:rigid_role=false
	var constructible:bool=bool(d.get("structural_selectable",true)) or component_role in ["battery","electronics","crystal","adhesive","emitter","secondary_emitter","controls","functional_module","power","connectors","display"]
	var viable:bool=constructible
	var effective:bool=constructible
	if rigid_role and form in ["cordage","flexible"]:
		viable=false;effective=false;warnings.append("Flexible material lacks rigidity for this component; rendered experimental construction is not load-bearing.")
	if flexible_role and form=="rigid":
		viable=false;effective=false;warnings.append("Rigid material cannot behave as a flexible strap or cord without a different articulated construction.")
	if not non_tool_head and component_role in ["blade","head","striking_head","working_head"]:
		if intended_use!="hammer_club" and float(d.get("hardness",0))<.45:
			effective=false;warnings.append("Soft working edge deforms or wears quickly; poor cutting performance.")
		if float(d.get("toughness",0))<.30:
			viable=false;warnings.append("Brittle working material: high fracture risk under impact.")
		if intended_use!="hammer_club" and material_family(key)=="wood_plants":
			effective=false;warnings.append("Wooden edge lacks metal-like cutting and edge retention.")
	if float(d.get("density_kg_m3",0))>12000 and rigid_role:
		warnings.append("Very dense: weight and balance penalties, especially in long components.")
	if float(d.get("processing_quality_requirement",0))>.7:
		warnings.append("Specialist processing required; ordinary craftsmanship may not realize its nominal properties.")
	if not constructible:warnings.append("Nonstructural module/resource: choose its dedicated component role.")
	return {"constructible":constructible,"viable":viable,"effective":effective and viable,"warnings":warnings}

static func definitions() -> Dictionary:
	if _definitions.is_empty():
		var data = JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleItemGenerator/definitions/materials.json"))
		if data is Dictionary:
			_definitions = data
	return _definitions.duplicate(true)

static func get_definition(id: String) -> Dictionary:
	if _definitions.is_empty():
		definitions()
	var key: String = canonical_id(id)
	return _definitions.get(key,{}).duplicate(true)

static func make(id: String, condition: float = 1.0, seed_value: int = 0, quality:float=1.0) -> StandardMaterial3D:
	var key: String = canonical_id(id)
	var wear_bucket: int = clampi(int(round(condition * 20.0)),0,20)
	# A perfect item has a canonical appearance independent of seed.
	if quality >= 1.0: seed_value = 731
	var variant: int = posmod(seed_value,5)
	var quality_bucket:=clampi(roundi(quality*20),0,20)
	var cache_key: String = "%s_%d_%d_%d" % [key,wear_bucket,variant,quality_bucket]
	if _materials.has(cache_key):
		var cached:StandardMaterial3D=_materials[cache_key]
		_materials.erase(cache_key);_materials[cache_key]=cached
		return cached
	var d: Dictionary = get_definition(key)
	if d.is_empty():
		push_warning("Unknown material ID: " + id)
		d = get_definition("steel")
	var mat := StandardMaterial3D.new()
	mat.resource_name = str(d.get("name",id))
	var color: Array = d.get("color",[1.0,1.0,1.0])
	var variation: float = 1.0 + float(variant-2)*0.012
	var wear: float = 1.0-float(wear_bucket)/20.0
	mat.albedo_color = Color(float(color[0]),float(color[1]),float(color[2]),1.0) * Color(variation,variation,variation,1.0)
	# Condition changes spatial wear masks below, never a global brown tint.
	mat.metallic = float(d.get("metallic",0.0))
	mat.roughness = clampf((float(d.get("roughness",.65))+wear*.16)/.95,.08,1.0)
	mat.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
	var surface: String = str(d.get("surface","polymer"))
	# The former iron preset multiplied an already dark oxide map by a dark
	# tint (mean RGB ~.15), making the entire metal read as a black void.
	# Iron is a neutral rough forged finish, not black-oxide/blued steel.
	if key=="iron":
		surface="satin"
		mat.albedo_color=Color(.82,.82,.80,1)*Color(variation,variation,variation,1)
		mat.roughness=.58

	var use_photographic:bool=key in ["hardwood","softwood","dense_hardwood","flexible_wood","leather","rawhide"]
	mat.albedo_texture = null if use_photographic else _texture(surface + "_albedo.png")
	if key=="bamboo":
		mat.albedo_texture=_texture("wear/bamboo_albedo.png")
		mat.albedo_color=Color(1,1,1,1)
	mat.normal_texture = null if use_photographic else _texture(surface + "_normal.png")
	if key=="bamboo":mat.normal_texture=_texture("wear/bamboo_normal.png")
	mat.normal_enabled = mat.normal_texture != null
	mat.normal_scale = float(d.get("normal_scale",.25))
	mat.roughness_texture = null if use_photographic else _texture(surface + "_roughness_multiplier.png")
	if key=="bamboo":mat.roughness_texture=_texture("wear/bamboo_roughness.png")
	# Real CC0 surfaces, unchanged source bytes. Imported fixed assets are never
	# routed through these generic construction materials.
	if key in ["hardwood","softwood","dense_hardwood","flexible_wood"]:
		mat.albedo_texture=_texture("photographic/fine_grained_wood_col_1k.png")
		mat.normal_texture=_texture("photographic/fine_grained_wood_nor_gl_1k.png")
		mat.roughness_texture=_texture("photographic/fine_grained_wood_rough_1k.png")
		mat.albedo_color=Color(.82,.76,.68,1) if key=="dense_hardwood" else Color(1.12,1.09,1.01,1) if key in ["softwood","flexible_wood"] else Color.WHITE
		mat.normal_scale=.28;mat.roughness=.86
		mat.set_meta("physical_tile_m",.6)
		mat.set_meta("physical_tile_m_uv",Vector2(.18,.60))
		mat.set_meta("surface_source","Poly Haven fine_grained_wood CC0")
	elif key=="stick":
		# Share the embedded environment studio's existing artist-authored bark
		# instead of duplicating textures. Retain a deterministic fallback.
		var bark:=_shared_bark_maps()
		mat.albedo_texture=bark[0];mat.normal_texture=bark[1];mat.roughness_texture=bark[2]
		mat.albedo_color=Color.WHITE;mat.roughness=.94;mat.normal_scale=.62
		mat.set_meta("physical_tile_m",.20);mat.set_meta("physical_tile_m_uv",Vector2(.12,.28))
		mat.set_meta("surface_source","Embedded Prop Studio oak bark artwork or original periodic fallback")
	elif key in ["leather","rawhide"]:
		mat.albedo_texture=_texture("photographic/brown_leather_albedo_1k.png")
		mat.normal_texture=_texture("photographic/brown_leather_nor_gl_1k.png")
		mat.roughness_texture=_texture("photographic/brown_leather_rough_1k.png")
		mat.albedo_color=Color(.78,.90,1,1) if key=="leather" else Color(.98,1.02,1,1)
		mat.normal_scale=.16;mat.roughness=.91
		mat.set_meta("physical_tile_m",.10)
		mat.set_meta("surface_source","Poly Haven brown_leather CC0")
	elif key in ["flint","granite","basalt","limestone","sandstone","slate","quartzite","obsidian"]:
		mat.set_meta("physical_tile_m",.35)
		mat.roughness=float(d.get("roughness",.75));mat.normal_scale=minf(float(d.get("normal_scale",.23)),.23)
		var geological:Dictionary=_geological_maps(key)
		if not geological.is_empty():
			mat.albedo_texture=geological.maps[0];mat.normal_texture=geological.maps[1];mat.roughness_texture=geological.maps[2]
			mat.albedo_color=geological.tint
			mat.normal_scale=float(geological.normal_scale)
			mat.set_meta("physical_tile_m",float(geological.tile))
			mat.set_meta("surface_source",str(geological.source))
		if key=="obsidian":mat.roughness=.19;mat.normal_scale=.16
	elif key=="bamboo":
		mat.set_meta("physical_tile_m",.25)
		mat.set_meta("physical_tile_m_uv",Vector2(.09,.35))
		mat.roughness=.86;mat.normal_scale=.32
	elif key in ["fur","wool_felt"]:
		mat.albedo_texture=_texture("photographic/curly_teddy_natural_diff_1k.png")
		mat.normal_texture=_texture("photographic/curly_teddy_natural_nor_gl_1k.png")
		mat.roughness_texture=_texture("photographic/curly_teddy_natural_rough_1k.png")
		mat.albedo_color=Color(.65,.49,.34) if key=="fur" else Color(.82,.76,.67)
		mat.set_meta("physical_tile_m",.06 if key=="fur" else .025);mat.roughness=.96;mat.normal_scale=.22
		mat.set_meta("surface_source","Poly Haven curly_teddy_natural CC0")
	elif key in ["carbon_fiber_composite","fiberglass_composite"]:
		var composite:=_composite_maps(key=="carbon_fiber_composite")
		mat.albedo_texture=composite[0];mat.normal_texture=composite[1];mat.roughness_texture=composite[2]
		mat.albedo_color=Color.WHITE;mat.normal_scale=.26
		mat.roughness=.34 if key=="carbon_fiber_composite" else .62
		mat.set_meta("physical_tile_m",.024);mat.set_meta("surface_source","Original periodic composite weave")
	elif key=="foam":
		var porous:=_surface_triplet("material_surfaces/porous")
		if porous.size()==3:
			mat.albedo_texture=porous[0];mat.normal_texture=porous[1];mat.roughness_texture=porous[2]
		mat.albedo_color=Color(.48,.47,.43);mat.normal_scale=.42;mat.roughness=.96
		mat.set_meta("physical_tile_m",.035)
	elif key.begins_with("crystal_"):
		var mineral:=_surface_triplet("mineral_surfaces/quartz")
		if mineral.size()==3:
			mat.albedo_texture=mineral[0];mat.normal_texture=mineral[1];mat.roughness_texture=mineral[2]
		mat.roughness=.21;mat.normal_scale=.12;mat.set_meta("physical_tile_m",.12)
		mat.set_meta("surface_source","Environment Studio quartz surface artwork")
	elif key in ["cloth","canvas","waterproof_fabric","aramid_fabric"]:
		mat.albedo_texture=_texture("wear/fine_canvas_albedo.png");mat.normal_texture=_texture("wear/fine_canvas_normal.png");mat.roughness_texture=_texture("wear/fine_canvas_roughness.png")
		mat.normal_scale=.30;mat.roughness=.91 if key!="waterproof_fabric" else .76
		mat.set_meta("physical_tile_m",.016 if key=="canvas" else .010)
	elif material_family(key)=="cordage" or key=="plant_fiber":
		mat.set_meta("physical_tile_m",.025)
		if key in ["braided_natural_rope","primitive_plant_cord","plant_fiber"]:
			mat.albedo_texture=_texture("wear/directional_rope_albedo.png")
			mat.normal_texture=_texture("wear/directional_rope_normal.png")
			mat.roughness_texture=_texture("wear/directional_rope_roughness.png")
			mat.albedo_color=Color.WHITE;mat.normal_scale=.70;mat.roughness=.93
			mat.set_meta("physical_tile_m_uv",Vector2(.012,.024))
		elif key in ["sinew_cord","insect_silk_rope","synthetic_rope","steel_cable","alien_fiber_cord"]:
			mat.albedo_texture=_texture("wear/"+key+"_albedo.png");mat.normal_texture=_texture("wear/"+key+"_normal.png");mat.roughness_texture=_texture("wear/"+key+"_roughness.png")
			mat.set_meta("physical_tile_m_uv",Vector2(.008,.025) if key in ["synthetic_rope","steel_cable"] else Vector2(.014,.045))

	elif key=="fired_clay":
		mat.albedo_texture=_texture("wear/fired_clay_albedo.png");mat.normal_texture=_texture("wear/fired_clay_normal.png");mat.roughness_texture=_texture("wear/fired_clay_roughness.png")
		mat.normal_scale=.40;mat.roughness=.88;mat.set_meta("physical_tile_m",.12)
	elif mat.metallic>.5:
		mat.set_meta("physical_tile_m",.20)
		mat.normal_scale=maxf(mat.normal_scale,.22)
	elif key in ["hard_polymer","flexible_polymer","natural_rubber","synthetic_rubber","resin"]:
		mat.set_meta("physical_tile_m",.10)
	elif key in ["bone","horn","antler","chitin","hardened_alien_tissue"]:
		mat.set_meta("physical_tile_m",.15)
	if key in ["glass","tempered_glass"]:
		mat.transparency=BaseMaterial3D.TRANSPARENCY_ALPHA
		mat.albedo_color=Color(.76,.88,.90,.28 if key=="glass" else .38)
		mat.albedo_texture=null
		mat.normal_texture=null
		mat.roughness_texture=null
		mat.roughness=.12 if key=="glass" else .16
		mat.metallic=0
	_calibrate_daylight_surface(mat,key)
	# Complete local ambientCG maps take precedence over procedural defaults.
	# Optics, fictional materials and exact authored artwork are not replaced
	# with unrelated surfaces solely to satisfy a source-name requirement.
	AmbientPalette.apply(mat,key)
	mat.normal_enabled=mat.normal_texture!=null
	mat.roughness_texture_channel = BaseMaterial3D.TEXTURE_CHANNEL_RED
	# A small fabric tile keeps weave near millimetre scale on metric garment UVs.
	var tile_scale: float = float(d.get("uv_scale",1.0))
	mat.uv1_scale = Vector3(tile_scale,tile_scale,1.0)
	mat.set_meta("material_id",key)
	mat.set_meta("condition",float(wear_bucket)/20.0)
	Wear.apply(mat,key,float(wear_bucket)/20.0,float(quality_bucket)/20.0,seed_value)
	mat.set_meta("construction_quality",float(quality_bucket)/20.0)
	mat.set_meta("material_seed_variant",variant)
	mat.albedo_color=Color(clampf(mat.albedo_color.r,0,1),clampf(mat.albedo_color.g,0,1),clampf(mat.albedo_color.b,0,1),clampf(mat.albedo_color.a,0,1))
	if _materials.size()>=MAX_MATERIAL_TEMPLATES:_materials.erase(_materials.keys()[0])
	_materials[cache_key] = mat
	return mat


# Calibrated material values after inspection of the real daylight catalog
# (the former obsidian was white, slate was tan, and steel was washed out).
# These are visual art values, not changes to material gameplay properties.
static func _calibrate_daylight_surface(mat:StandardMaterial3D,id:String)->void:
	var tint:Color=mat.albedo_color
	match id:
		"iron":tint=Color(.36,.38,.39);mat.roughness=.68
		"steel":tint=Color(.53,.55,.58);mat.roughness=.48
		"spring_steel":tint=Color(.34,.39,.44);mat.roughness=.46
		"tool_steel":tint=Color(.40,.43,.47);mat.roughness=.36
		"stainless_steel":tint=Color(.76,.79,.82);mat.roughness=.36
		"aluminum_alloy":tint=Color(.72,.74,.76);mat.roughness=.38
		"titanium_alloy":tint=Color(.46,.49,.53);mat.roughness=.48
		"bronze":tint=Color(.53,.34,.18);mat.roughness=.52
		"copper":tint=Color(.77,.39,.23);mat.roughness=.37
		"brass":tint=Color(.72,.53,.25);mat.roughness=.35
		"carbon_fiber_composite":tint=Color(.43,.47,.52);mat.roughness=.48;mat.metallic_specular=.33;mat.normal_scale=.32
		"fiberglass_composite":tint=Color(.68,.70,.63);mat.roughness=.69;mat.metallic_specular=.36;mat.normal_scale=.24
		"natural_rubber","synthetic_rubber":tint=Color(.20,.21,.20);mat.roughness=.85;mat.metallic_specular=.27
		"obsidian":tint=Color(.075,.068,.090);mat.roughness=.25;mat.metallic=0.0;mat.metallic_specular=.38
		"flint":tint=Color(.37,.34,.31);mat.roughness=.56
		"slate":tint=Color(.28,.33,.40);mat.roughness=.88
		"granite":tint=Color(.57,.57,.55);mat.roughness=.91
		"basalt":tint=Color(.34,.36,.39);mat.roughness=.87
		"stick":tint=Color(.66,.57,.47);mat.roughness=.96
		"cloth":tint=Color(.70,.67,.59);mat.normal_scale=.48
		"canvas":tint=Color(.36,.40,.29);mat.normal_scale=.55
		"waterproof_fabric":tint=Color(.29,.34,.29);mat.normal_scale=.40
		"aramid_fabric":tint=Color(.51,.42,.25);mat.normal_scale=.46
		"wool_felt":tint=Color(.57,.51,.42);mat.normal_scale=.38
		"bone","antler":tint=Color(.79,.72,.60);mat.normal_scale=.38
		"fired_clay":tint=Color(.57,.35,.23);mat.roughness=.90
		_:return
	mat.albedo_color=tint
	if id in ["iron","steel","tool_steel","spring_steel","stainless_steel","aluminum_alloy","titanium_alloy"]:
		mat.normal_scale=maxf(mat.normal_scale,.32)
	# No altered sun, environment, emissive fake lighting or authored GLB tint.
	mat.set_meta("daylight_surface_calibrated",true)

## Cached, tileable original bark PBR. Detail is shared by all raw branch handles.
const ENV_ART="res://studio_sources/PredatorIsleEnvironmentGenerator/assets/"
static func _load_external_texture(path:String)->Texture2D:
	if _textures.has(path):return _textures[path]
	var tex:Texture2D=null
	if ResourceLoader.exists(path):tex=load(path) as Texture2D
	elif FileAccess.file_exists(path):
		var img:=Image.load_from_file(path)
		if img and not img.is_empty():img.generate_mipmaps();tex=ImageTexture.create_from_image(img)
	if tex:_textures[path]=tex
	return tex

static func _external_triplet(paths:Array)->Array:
	var maps:Array=[]
	for path in paths:
		var tex:=_load_external_texture(ENV_ART+str(path))
		if not tex:return []
		maps.append(tex)
	return maps

static func _surface_triplet(prefix:String)->Array:
	return _external_triplet([prefix+"_albedo.png",prefix+"_normal.png",prefix+"_roughness.png"])

static func _geological_maps(id:String)->Dictionary:
	var maps:Array=[];var tint:=Color.WHITE;var tile:float=.22;var normal:float=.34
	var source:String="Environment Studio original PBR material artwork"
	match id:
		"granite":maps=_surface_triplet("material_surfaces/granite");tile=.16
		"obsidian":maps=_surface_triplet("material_surfaces/obsidian");tint=Color(.72,.71,.76);tile=.15;normal=.16
		"flint":maps=_surface_triplet("material_surfaces/obsidian");tint=Color(.80,.76,.69);tile=.18;normal=.20
		"quartzite":maps=_surface_triplet("mineral_surfaces/quartz");tile=.16;normal=.29
		"limestone":maps=_surface_triplet("material_surfaces/calcite");tile=.22;normal=.24
		"slate":
			maps=_external_triplet(["geology_surfaces/source/cliff_side_diff_1k.jpg","geology_surfaces/source/cliff_side_nor_gl_1k.jpg","geology_surfaces/source/cliff_side_rough_1k.jpg"])
			tint=Color(.66,.73,.82);tile=.34;source="Poly Haven Cliff Side CC0; embedded Environment Studio"
		"sandstone":
			maps=_external_triplet(["geology_surfaces/bedded_sandstone_albedo.png","geology_surfaces/rock_boulder_cracked_normal.png","geology_surfaces/source/rock_boulder_cracked_rough_1k.jpg"])
			tile=.30;source="Poly Haven Rock Boulder Cracked CC0; calibrated embedded sandstone"
		"basalt":
			maps=_external_triplet(["geology_surfaces/weathered_stone_albedo.png","geology_surfaces/rock_boulder_cracked_normal.png","geology_surfaces/source/rock_boulder_cracked_rough_1k.jpg"])
			tint=Color(.60,.64,.68);tile=.27;source="Poly Haven Rock Boulder Cracked CC0; calibrated embedded stone"
	if maps.size()!=3:return {}
	return {"maps":maps,"tint":tint,"tile":tile,"normal_scale":normal,"source":source}

static func branch_end(condition:float,seed_value:int,quality:float)->StandardMaterial3D:
	var material:StandardMaterial3D=make("hardwood",condition,seed_value,quality).duplicate()
	var maps:=_surface_triplet("material_surfaces/rings")
	if maps.size()==3:
		material.albedo_texture=maps[0];material.normal_texture=maps[1];material.roughness_texture=maps[2]
		material.albedo_color=Color(.88,.79,.65)
	material.resource_name="Raw branch end grain";material.set_meta("material_id","stick")
	material.set_meta("custom_surface",true);material.set_meta("surface_source","Environment Studio end-grain artwork")
	for key in ["physical_tile_m","physical_tile_m_uv","uv_units"]:
		if material.has_meta(key):material.remove_meta(key)
	material.uv1_scale=Vector3.ONE
	return material

# Fine twill cloth beneath a resin finish: distinct from soft canvas.
# A single periodic image triplet is cached per composite, not per item or seed.
static func _composite_maps(carbon:bool)->Array:
	var key:String="_composite_carbon" if carbon else "_composite_glass"
	if _textures.has(key+"_color"):return [_textures[key+"_color"],_textures[key+"_normal"],_textures[key+"_rough"]]
	var size:int=256
	var color:=Image.create(size,size,false,Image.FORMAT_RGBA8)
	var height:=Image.create(size,size,false,Image.FORMAT_RGBA8)
	var rough:=Image.create(size,size,false,Image.FORMAT_RGBA8)
	for y in range(size):
		var v:float=float(y)*12.0/size
		for x in range(size):
			var u:float=float(x)*12.0/size
			var horizontal:bool=posmod(floori(u)-floori(v),4)<2
			var cross:float=fposmod(v if horizontal else u,1.0)
			var along:float=u if horizontal else v
			var crown:float=pow(maxf(0.0,sin(cross*PI)),.65)
			var fiber:float=.5+.5*cos(cross*TAU*9.0+.10*sin(along*TAU))
			var detail:float=.54*crown+.12*fiber+.20
			var dark:Color=Color(.075,.083,.095) if carbon else Color(.25,.28,.24)
			var light:Color=Color(.32,.35,.39) if carbon else Color(.65,.66,.57)
			color.set_pixel(x,y,dark.lerp(light,detail))
			height.set_pixel(x,y,Color(detail,detail,detail,1))
			var r:float=lerpf(.78,.56,crown) if carbon else lerpf(.92,.75,crown)
			rough.set_pixel(x,y,Color(r,r,r,1))
	height.bump_map_to_normal_map(1.25)
	for image:Image in [color,height,rough]:image.generate_mipmaps()
	_textures[key+"_color"]=ImageTexture.create_from_image(color)
	_textures[key+"_normal"]=ImageTexture.create_from_image(height)
	_textures[key+"_rough"]=ImageTexture.create_from_image(rough)
	return [_textures[key+"_color"],_textures[key+"_normal"],_textures[key+"_rough"]]

static func _shared_bark_maps()->Array:
	var path:String="res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/textures/oak_bark_"
	var maps:Array=[]
	for suffix in ["albedo","normal","roughness"]:
		var source:String=path+suffix+".png"
		if not ResourceLoader.exists(source):return _bark_maps()
		var texture:Texture2D=load(source) as Texture2D
		if not texture:return _bark_maps()
		maps.append(texture)
	return maps

static func _bark_maps()->Array:
	if _textures.has("_bark_color"):return [_textures["_bark_color"],_textures["_bark_normal"],_textures["_bark_roughness"]]
	var w:int=128;var h:int=256
	var color:=Image.create(w,h,false,Image.FORMAT_RGBA8)
	var height:=Image.create(w,h,false,Image.FORMAT_RGBA8)
	var rough:=Image.create(w,h,false,Image.FORMAT_RGBA8)
	for y in range(h):
		var v:float=TAU*float(y)/h
		for x in range(w):
			var u:float=TAU*float(x)/w
			var grain:float=.5+.5*sin(u*17+.85*sin(v*2+u*3)+.33*sin(v*5-u*2))
			var fissure:float=pow(grain,.44)
			var fine:float=.5+.5*sin(u*43+1.3*sin(v*4+u*7)+.45*sin(v*11))
			var weather:float=.5+.5*sin(u*4+sin(v*3)+.7*sin(u*8-v*2))
			var level:float=clampf(fissure*.77+fine*.13+weather*.10,0,1)
			var c:Color=Color(.095,.055,.032).lerp(Color(.39,.29,.19),level)
			color.set_pixel(x,y,c);height.set_pixel(x,y,Color(level,level,level,1))
			var r:float=.83+.13*fine;rough.set_pixel(x,y,Color(r,r,r,1))
	height.bump_map_to_normal_map(2.0)
	for image:Image in [color,height,rough]:image.generate_mipmaps()
	_textures["_bark_color"]=ImageTexture.create_from_image(color)
	_textures["_bark_normal"]=ImageTexture.create_from_image(height)
	_textures["_bark_roughness"]=ImageTexture.create_from_image(rough)
	return [_textures["_bark_color"],_textures["_bark_normal"],_textures["_bark_roughness"]]
static func _texture(filename: String) -> Texture2D:
	if _textures.has(filename):
		return _textures[filename]
	var path: String = "res://studio_sources/PredatorIsleItemGenerator/assets/materials/" + filename
	var texture: Texture2D = null
	if ResourceLoader.exists(path):
		texture = load(path) as Texture2D
	elif FileAccess.file_exists(path):
		var img := Image.load_from_file(path)
		if img != null and not img.is_empty():
			img.generate_mipmaps()
			texture = ImageTexture.create_from_image(img)
	_textures[filename] = texture
	return texture

## Apply independent craftsmanship to generated materials only; never replace authored
## GLB texture maps with an unrelated material. Generator owner calls this once.
static func apply_workmanship(root:Node,cfg:Dictionary)->void:
	var refs:Array=[]
	_apply_workmanship(root,cfg,refs,{})
	root.set_meta("_material_lifetime_refs",refs)
# Generated surfaces are already constructed for this exact configuration.
# Replacing them again discarded the generator's deliberate UV scale and
# local finish (notably on bags, straps and several raw meshes).
static func _prepared_source(current:StandardMaterial3D,cfg:Dictionary)->StandardMaterial3D:
	if current.get_meta("custom_surface",false):return current
	var quality:float=float(cfg.get("quality",1))
	var condition:float=float(cfg.get("condition",1))
	var seed_value:int=731 if quality>=1.0 else int(cfg.get("seed",0))
	if absf(float(current.get_meta("condition",-1))-roundf(condition*20)/20)<.00001 and absf(float(current.get_meta("construction_quality",-1))-roundf(quality*20)/20)<.00001 and int(current.get_meta("material_seed_variant",-1))==posmod(seed_value,5):
		return current
	return make(str(current.get_meta("material_id","steel")),condition,seed_value,quality)

static func _apply_workmanship(node:Node,cfg:Dictionary,refs:Array,instances:Dictionary)->void:
	if node is MeshInstance3D and node.mesh:
		var current=node.material_override
		if current is StandardMaterial3D and current.has_meta("material_id"):
			var updated:=_prepared_source(current,cfg)
			updated=_metric_instance(updated,node,instances)
			node.material_override=updated;refs.append(updated)
		elif current==null:
			for surface in node.mesh.get_surface_count():
				var original=node.get_active_material(surface)
				if original is StandardMaterial3D and original.has_meta("material_id"):
					var updated:=_prepared_source(original,cfg)
					updated=_metric_instance(updated,node,instances)
					node.set_surface_override_material(surface,updated);refs.append(updated)
	if node is MeshInstance3D and node.mesh and node.has_meta("surface_finish_settings"):
		var settings:Array=node.get_meta("surface_finish_settings",[])
		# Snapshot active materials before clearing the common override. All
		# unconfigured surfaces must retain their original material as well.
		var active:Array=[]
		for surface in node.mesh.get_surface_count():active.append(node.get_active_material(surface))
		node.material_override=null
		for surface in node.mesh.get_surface_count():
			var original:Material=active[surface]
			if surface>=settings.size() or not original is StandardMaterial3D:
				node.set_surface_override_material(surface,original)
				if original:refs.append(original)
				continue
			var mid:String=str(original.get_meta("material_id",node.get_meta("material_id","steel")))
			var base:StandardMaterial3D=_metric_instance(make(mid,float(cfg.get("condition",1)),int(cfg.get("seed",0)),float(cfg.get("quality",1))),node,instances)
			var spec:Dictionary=settings[surface]
			var finish_key="finish:"+str(base.get_instance_id())+":"+JSON.stringify(spec)
			if instances.has(finish_key):
				node.set_surface_override_material(surface,instances[finish_key]);refs.append(instances[finish_key]);continue
			var finished:StandardMaterial3D=base.duplicate()
			var shade:float=clampf(float(spec.get("albedo_scale",1)),.65,1.15)
			finished.albedo_color*=Color(shade,shade,shade,1)
			finished.roughness=clampf(finished.roughness*float(spec.get("roughness_scale",1))+float(spec.get("roughness_offset",0)),float(spec.get("roughness_min",.08)),float(spec.get("roughness_max",.98)))
			finished.normal_scale*=clampf(float(spec.get("normal_scale_multiplier",1)),0,2)
			finished.set_meta("finish_zone",str(spec.get("zone","default")))
			node.set_surface_override_material(surface,finished);refs.append(finished);instances[finish_key]=finished
	for child in node.get_children():_apply_workmanship(child,cfg,refs,instances)

## Imported fixed designs retain original albedo/normal maps and geometry. The caller
## supplies a known material identity; unknown proprietary finishes are left alone.
static func age_authored(source:StandardMaterial3D,id:String,condition:float,quality:float,seed_value:int=0)->StandardMaterial3D:
	var material:StandardMaterial3D=source.duplicate()
	material.set_meta("preserve_authored_surface_maps",true)
	Wear.apply(material,id,condition,quality,seed_value)
	return material

## Complete missing maps on known workshop materials only. Preserve authored
## colors, UV transforms, existing textures and all imported geometry.
static func age_authored_station(source:StandardMaterial3D,id:String,condition:float,quality:float,seed_value:int=0)->StandardMaterial3D:
	var material:StandardMaterial3D=source.duplicate()
	if material.transparency==BaseMaterial3D.TRANSPARENCY_DISABLED:
		var template:=make(id,1.0,731,1.0)
		var supplemented:Array[String]=[]
		if not material.albedo_texture and template.albedo_texture:
			material.albedo_texture=template.albedo_texture;supplemented.append("albedo")
		if not material.normal_texture and template.normal_texture:
			material.normal_texture=template.normal_texture;material.normal_enabled=true;material.normal_scale=minf(template.normal_scale,.23);supplemented.append("normal")
		if not material.roughness_texture and template.roughness_texture:
			material.roughness_texture=template.roughness_texture;material.roughness_texture_channel=template.roughness_texture_channel;supplemented.append("roughness")
		material.set_meta("supplemented_station_maps",supplemented)
	return age_authored(material,id,condition,quality,seed_value)

static func _metric_instance(material:StandardMaterial3D,node:Node,instances:Dictionary={})->StandardMaterial3D:
	# Reuse identical material instances within one generated root, never between roots.
	# This avoids duplicate glTF packed textures while preserving editable-instance isolation.
	var metric:bool=str(node.get_meta("uv_units",""))=="metres" and material.has_meta("physical_tile_m")
	var tile:float=float(material.get_meta("physical_tile_m",1.0))
	var tile_uv:Vector2=material.get_meta("physical_tile_m_uv",Vector2(tile,tile))
	var family:String=material_family(str(material.get_meta("material_id","")))
	var mid:String=str(material.get_meta("material_id",""))
	var continuous:bool=family in ["metals","stone"] or mid in ["carbon_fiber_composite","fiberglass_composite","hard_polymer","flexible_polymer","natural_rubber","synthetic_rubber","resin","fired_clay"]
	var triplanar:bool=metric and str(node.get_meta("uv_mapping",""))=="planar" and continuous and material.albedo_texture!=null and not material.get_meta("custom_surface",false)
	var wrap:float=float(node.get_meta("uv_wrap_m",0.0))
	var loop:float=float(node.get_meta("uv_loop_m",0.0))
	if metric and not triplanar:
		if wrap>.0001:tile_uv.x=wrap/maxf(1.0,roundf(wrap/maxf(.0001,tile_uv.x)))
		if loop>.0001:tile_uv.y=loop/maxf(1.0,roundf(loop/maxf(.0001,tile_uv.y)))
	# A bounded set of coherent per-piece phases reduces conspicuous repeats.
	# Never independently shift cylindrical seams, authored charts or loops.
	var phase:=Vector3.ZERO
	if metric and str(node.get_meta("uv_mapping",""))=="planar" and not material.get_meta("custom_surface",false) and wrap<=.0001 and loop<=.0001:
		var bucket:int=posmod(hash(str(node.name)+":"+str(node.get_parent().name if node.get_parent() else "")),8)
		phase=Vector3(float(bucket)*.137,float(posmod(bucket*3,8))*.119,float(posmod(bucket*5,8))*.113)
	var key=str(material.get_instance_id())+":"+str(tile_uv)+":"+str(triplanar)+":"+str(phase) if metric else str(material.get_instance_id())+":raw"
	if instances.has(key):return instances[key]
	var instance:StandardMaterial3D=material.duplicate()
	if metric:
		instance.uv1_scale=Vector3(1.0/tile_uv.x,1.0/tile_uv.y,1)
		instance.uv1_offset+=phase
		instance.set_meta("uv_units","metres")
		if triplanar:
			instance.uv1_triplanar=true;instance.uv1_triplanar_sharpness=3.0
			instance.uv1_scale=Vector3.ONE/maxf(.001,tile)
	instances[key]=instance
	return instance
