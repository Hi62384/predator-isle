extends RefCounted
## Non-destructive, exportable surface ageing and workmanship. No shader-only tricks.
static var _images:Dictionary={}
static func family(id:String)->String:
	if id in ["steel","iron","spring_steel","tool_steel","steel_cable"]:return "ferrous"
	if id in ["stainless_steel","titanium_alloy","nickel_alloy","nickel_superalloy","tungsten","tungsten_carbide","gold","lead"]:return "stainless"
	if id in ["aluminum","aluminum_alloy"]:return "aluminum"
	if id in ["copper","bronze","brass"]:return "copper"
	if id in ["hardwood","softwood","dense_hardwood","flexible_wood","stick"]:return "wood"
	if id=="bamboo":return "bamboo"
	if id in ["leather","hide","rawhide"]:return "leather"
	if id in ["plant_fiber","woven_rope","cotton","heavy_fabric","wool","fungal_fiber","composite","cloth","canvas","wool_felt","fur","waterproof_fabric","aramid_fabric","primitive_plant_cord","braided_natural_rope","sinew_cord","insect_silk_rope","synthetic_rope","alien_fiber_cord","alien_fibers","fiberglass_composite","carbon_fiber_composite"]:return "fiber"
	if id in ["bone","horn","chitin","alien_tissue","antler","hardened_alien_tissue","alien_biological_materials"]:return "bone"
	if id in ["glass","tempered_glass","quartz"] or id.begins_with("crystal") or id=="processed_crystal":return "glass"
	if id in ["stone","flint","chert","granite","basalt","limestone","ceramic","sandstone","slate","quartzite","obsidian","fired_clay","structural_ceramic","protective_ceramic"]:return "stone"
	return "polymer"
static func _image(name:String)->Image:
	if not _images.has(name):
		var path="res://studio_sources/PredatorIsleItemGenerator/assets/materials/wear/"+name+".png"
		var tex=load(path) as Texture2D if ResourceLoader.exists(path) else null
		var image:Image=tex.get_image() if tex else Image.load_from_file(path)
		if image==null or image.is_empty():return null
		if image.is_compressed():image.decompress()
		image.convert(Image.FORMAT_RGBA8)
		if not name.contains("_normal_"): _blend_periodic_edges(image)
		if _images.size()>=48:_images.erase(_images.keys()[0])
		_images[name]=image
	return _images[name]

# Finish masks must repeat with matching edges; do not mutate source assets.
static func _blend_periodic_edges(image:Image)->void:
	var w:int=image.get_width();var h:int=image.get_height()
	var band:int=mini(12,mini(w,h)/4)
	if band<1:return
	for y in range(h):
		for i in range(band):
			var a:Color=image.get_pixel(i,y);var b:Color=image.get_pixel(w-1-i,y)
			var mix:float=.5*(1.0-smoothstep(0.0,float(band),float(i)))
			image.set_pixel(i,y,a.lerp(b,mix));image.set_pixel(w-1-i,y,b.lerp(a,mix))
	for x in range(w):
		for i in range(band):
			var a:Color=image.get_pixel(x,i);var b:Color=image.get_pixel(x,h-1-i)
			var mix:float=.5*(1.0-smoothstep(0.0,float(band),float(i)))
			image.set_pixel(x,i,a.lerp(b,mix));image.set_pixel(x,h-1-i,b.lerp(a,mix))
static func _overlay(base:Image,name:String,variant:int,strength:float=1.0)->void:
	var original=_image(name)
	if original==null:return
	var overlay:Image=original.duplicate()
	if variant%2==1:overlay.flip_x()
	if variant%3==1:overlay.flip_y()
	# Attenuate the small source mask before scaling to the photographic map.
	# The unmodified scan retains its native resolution and high-frequency detail.
	if strength<1.0:
		for y in range(overlay.get_height()):
			for x in range(overlay.get_width()):
				var pixel:Color=overlay.get_pixel(x,y)
				pixel.a*=clampf(strength,0.0,1.0)
				overlay.set_pixel(x,y,pixel)
	overlay.resize(base.get_width(),base.get_height(),Image.INTERPOLATE_BILINEAR)
	base.blend_rect(overlay,Rect2i(Vector2i.ZERO,overlay.get_size()),Vector2i.ZERO)
# Bound generated finish maps to a small cached PBR working size. Reconstruct
# normal Z from XY so imported two-channel maps blend correctly.
static func _normal_vector(c:Color)->Vector3:
	var xy:=Vector2(c.r*2.0-1.0,c.g*2.0-1.0)
	if xy.length_squared()>.999:xy=xy.normalized()*.999
	return Vector3(xy.x,xy.y,sqrt(maxf(0.0,1.0-xy.length_squared())))

static func _prepared(texture:Texture2D,width:int,height:int,fallback:Color)->Image:
	var img:Image=texture.get_image() if texture else null
	if img==null or img.is_empty():
		img=Image.create(width,height,false,Image.FORMAT_RGBA8);img.fill(fallback);return img
	if img.is_compressed():img.decompress()
	img=img.duplicate();img.clear_mipmaps();img.convert(Image.FORMAT_RGBA8)
	img.resize(width,height,Image.INTERPOLATE_BILINEAR)
	return img

static func _combined_normal(base:Texture2D,detail:Image,amount:float)->Image:
	var w:int=256;var h:int=256
	var a:=_prepared(base,w,h,Color(.5,.5,1))
	var b:Image=detail.duplicate();b.clear_mipmaps();b.resize(w,h,Image.INTERPOLATE_BILINEAR)
	for y in range(h):
		for x in range(w):
			var n:=_normal_vector(a.get_pixel(x,y));var m:=_normal_vector(b.get_pixel(x,y))
			var combined:=Vector3(n.x+m.x*amount,n.y+m.y*amount,n.z*lerpf(1.0,m.z,amount)).normalized()
			a.set_pixel(x,y,Color(combined.x*.5+.5,combined.y*.5+.5,combined.z*.5+.5,1))
	a.generate_mipmaps();return a

static func _combined_roughness(base:Texture2D,detail:Image,amount:float)->Image:
	var w:int=256;var h:int=256
	var a:=_prepared(base,w,h,Color.WHITE)
	var b:Image=detail.duplicate();b.clear_mipmaps();b.resize(w,h,Image.INTERPOLATE_BILINEAR)
	for y in range(h):
		for x in range(w):
			var r:float=lerpf(a.get_pixel(x,y).r,b.get_pixel(x,y).r,amount*.65)
			a.set_pixel(x,y,Color(r,r,r,1))
	a.generate_mipmaps();return a

# Oxide coverage drives roughness and microrelief in the same spatial domain
# as the color/metal mask, instead of leaving brown patches uniformly glossy.
static func _oxide_surface(mat:StandardMaterial3D,metal_mask:Image,_condition:float)->void:
	var size:int=256
	var mask:Image=metal_mask.duplicate();mask.clear_mipmaps();mask.resize(size,size,Image.INTERPOLATE_BILINEAR)
	var rough:=_prepared(mat.roughness_texture,size,size,Color.WHITE)
	var normal:=_prepared(mat.normal_texture,size,size,Color(.5,.5,1))
	var source_roughness:float=mat.roughness
	var preserve:bool=bool(mat.get_meta("preserve_authored_surface_maps",false)) or bool(mat.get_meta("preserve_scan_detail",false))
	for y in range(size):
		for x in range(size):
			var oxidized:float=clampf(1.0-mask.get_pixel(x,y).r,0.0,1.0)
			var r:float=lerpf(rough.get_pixel(x,y).r*source_roughness,.96,oxidized)
			rough.set_pixel(x,y,Color(r,r,r,1))
			if not preserve and oxidized>.005:
				var gx:float=mask.get_pixel((x+1)%size,y).r-mask.get_pixel(posmod(x-1,size),y).r
				var gy:float=mask.get_pixel(x,(y+1)%size).r-mask.get_pixel(x,posmod(y-1,size)).r
				var n:=_normal_vector(normal.get_pixel(x,y))
				var detail:=Vector3(n.x+gx*.55,n.y+gy*.55,n.z).normalized()
				normal.set_pixel(x,y,Color(detail.x*.5+.5,detail.y*.5+.5,detail.z*.5+.5,1))
	rough.generate_mipmaps();mat.roughness_texture=ImageTexture.create_from_image(rough);mat.roughness=1.0
	if not preserve:
		normal.generate_mipmaps();mat.normal_texture=ImageTexture.create_from_image(normal);mat.normal_enabled=true
	mat.set_meta("oxide_roughness_baked",true)

static func apply(mat:StandardMaterial3D,id:String,condition:float,quality:float,seed_value:int)->void:
	var wear:=clampi(roundi((1.0-condition)*20),0,20)
	var craft:=clampi(roundi((1.0-quality)*20),0,20)
	var surface:=family(id)
	if wear==0 and craft==0:return
	# Every nonzero wear/quality bucket remains visible. Photo sources use
	# attenuated overlays rather than skipping the first buckets or replacing
	# their detailed normal maps with low-resolution workmanship noise.
	var scan:bool=bool(mat.get_meta("preserve_scan_detail",false))
	var wear_strength:float=lerpf(.40,1.0,smoothstep(.10,.70,float(wear)/20.0)) if scan else 1.0
	var craft_strength:float=.30 if scan else 1.0
	var base:Image=mat.albedo_texture.get_image() if mat.albedo_texture else Image.create(256,256,false,Image.FORMAT_RGBA8)
	if base==null:return
	var variant:=posmod(731 if quality>=1.0 else seed_value,5)
	if not mat.albedo_texture:base.fill(Color.WHITE)
	if base.is_compressed() and base.decompress()!=OK:return
	base=base.duplicate();base.clear_mipmaps();base.convert(Image.FORMAT_RGBA8)
	# Weathered plant fibres retain their underlying grain.
	if surface in ["wood","bamboo"] and wear>0:
		var amount:=float(wear)/20.0
		base.adjust_bcs(1.0+amount*.28,1.0-amount*.08,1.0-amount*.68)
	if wear>0:_overlay(base,"%s_wear_%02d"%[surface,wear],variant,wear_strength)
	if craft>0:
		var kind:="metal" if mat.metallic>.5 else "organic" if surface in ["wood","bamboo","leather","bone"] else "cloth" if surface=="fiber" else "hard"
		_overlay(base,"%s_craft_%02d"%[kind,craft],variant,craft_strength)
	if craft>0 and mat.metallic>.5 and not bool(mat.get_meta("preserve_authored_surface_maps",false)) and not bool(mat.get_meta("preserve_scan_detail",false)):
		var craft_normal:Image=_image("metal_craft_normal_%02d"%craft)
		var craft_rough:Image=_image("metal_craft_roughness_%02d"%craft)
		if craft_normal!=null:
			var blended:=_combined_normal(mat.normal_texture,craft_normal,float(craft)/20.0)
			mat.normal_texture=ImageTexture.create_from_image(blended);mat.normal_enabled=true;mat.normal_scale=maxf(mat.normal_scale,.33)
		if craft_rough!=null:
			mat.roughness_texture=ImageTexture.create_from_image(_combined_roughness(mat.roughness_texture,craft_rough,float(craft)/20.0))
	base.generate_mipmaps();mat.albedo_texture=ImageTexture.create_from_image(base)
	if wear>0 and surface in ["ferrous","copper"]:
		var source_metal:Image=_image("%s_metal_%02d"%[surface,wear])
		if source_metal!=null:
			var metal:Image=source_metal.duplicate()
			if variant%2==1:metal.flip_x()
			if variant%3==1:metal.flip_y()
			metal.generate_mipmaps();mat.metallic_texture=ImageTexture.create_from_image(metal)
			mat.metallic_texture_channel=BaseMaterial3D.TEXTURE_CHANNEL_RED
			_oxide_surface(mat,metal,condition)
	mat.roughness=clampf(mat.roughness+(1-condition)*.14+(1-quality)*.12,.08,.98)
	mat.normal_scale*=1.0+(1-quality)*.65
	mat.set_meta("wear_family",surface)
	mat.set_meta("condition",condition);mat.set_meta("construction_quality",quality)
