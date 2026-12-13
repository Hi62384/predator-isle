class_name PredatorLabCharacterAppearance
extends RefCounted
## UV-stable live PBR uniforms; explicit exports bake portable full-resolution resources.
const PaintLayers=preload('res://character_lab/scripts/markings/paint_layers.gd')
const BodyHairMasks=preload('res://character_lab/scripts/grooming/body_hair_masks.gd')
const LipTint=preload('res://character_lab/scripts/appearance/lip_tint.gd')
static var cpu_bake_count:=0
static var eye_bake_count:=0
static var _texture_tiers:Dictionary={}
static var _cache: Dictionary = {}
static var _eye_cache:Dictionary={}
static var _eye_partitions:Dictionary={}
static var _source: Image
static var _aged: Image
static var _position: Image
static var _position_f:=PackedFloat32Array()
static var _regions:Image
static var _young_normal:Image
static var _age_normal:Image
static var _pigment:Image
const SKIN_RES:=2048
static func get_controls() -> Array[Dictionary]:
	return [
		{'id':'skin.texture_quality','label':'Skin texture quality (editor)','group':'Skin','type':'enum','options':['Full (2K)','Balanced (1K)','Low (512)'],'default':'Full (2K)'},
		_ctrl('skin.tone','Skin tone','Skin',0.0,1.0,0.35),
		{'id':'skin.tint','label':'Skin tint / fictional color','group':'Skin','type':'color','default':'#ffffff'},
		{'id':'skin.lip_tint','label':'Lip tint','group':'Face','type':'color','default':'#a95c62','description':'Upper and lower lip color; preserves fine skin texture and existing surface response.'},
		_ctrl('skin.lip_tint_strength','Lip tint strength','Face',0.0,1.0,0.0),
		_ctrl('skin.undertone','Warm / cool undertone','Skin',-1.0,1.0,0.1),
		_ctrl('skin.saturation','Pigment saturation','Skin',0.3,1.5,1.0),
		_ctrl('skin.roughness','Skin roughness','Skin',0.2,0.95,0.65),
		_ctrl('skin.oiliness','Oiliness','Skin',0.0,1.0,0.15),
		_ctrl('skin.pores','Pore detail','Skin',0.0,1.0,0.35),
		_ctrl('skin.age','Adult age appearance','Skin',0.0,1.0,0.1),
		_ctrl('skin.redness','Redness','Skin',0.0,1.0,0.15),
		_ctrl('skin.pigmentation','Uneven pigmentation','Skin',0.0,1.0,0.2),
		_ctrl('skin.freckles','Freckle density','Skin',0.0,1.0,0.15),
		_ctrl('skin.moles','Moles','Skin',0.0,1.0,0.1),
		_ctrl('skin.dryness','Dryness','Skin',0.0,1.0,0.0),
		_ctrl('markings.tattoo','Geometric tattoo coverage','Markings',0.0,1.0,0.0),
		{'id':'markings.tattoo_color','label':'Tattoo ink','group':'Markings','type':'color','default':'#24303b'},
		_ctrl('markings.scars','Scar intensity','Markings',0.0,1.0,0.0),
		_ctrl('markings.dirt','Dirt','Markings',0.0,1.0,0.0),
		_ctrl('markings.paint','Face paint','Markings',0.0,1.0,0.0),
		_ctrl('markings.contamination','Alien contamination','Markings',0.0,1.0,0.0),
		{'id':'eyes.iris_color','label':'Iris color','group':'Eyes','type':'color','default':'#68482b'},
		{'id':'eyes.heterochromia','label':'Different eye colors','group':'Eyes','type':'bool','default':false},
		{'id':'eyes.secondary_color','label':'Second iris color','group':'Eyes','type':'color','default':'#497784'},
		_ctrl('eyes.iris_size','Iris size','Eyes',0.6,1.65,1.0),
		_ctrl('eyes.pupil_size','Pupil size','Eyes',0.6,1.5,1.0),
		_ctrl('eyes.sclera','Sclera warmth','Eyes',0.0,1.0,0.1),
		{'id':'eyes.mode','label':'Eye appearance','group':'Eyes','type':'enum','options':['Natural','Fantasy iris','Solid color'],'default':'Natural'},
		{'id':'eyes.pupil_shape','label':'Pupil shape','group':'Eyes','type':'enum','options':['Round','Vertical slit','Horizontal slit'],'default':'Round'},
		{'id':'eyes.sclera_color','label':'Sclera tint','group':'Eyes','type':'color','default':'#ffffff'},
		{'id':'eyes.solid_color','label':'Solid eye color','group':'Eyes','type':'color','default':'#79c9ff'},
		{'id':'eyes.pattern_color','label':'Iris pattern color','group':'Eyes','type':'color','default':'#b8edff'},
		_ctrl('eyes.pattern','Fantasy iris pattern','Eyes',0.,1.,0.5),
		_ctrl('eyes.emission','Eye emission','Eyes',0.,12.,0.),
		{'id':'underwear.color','label':'Underwear color','group':'Underwear','type':'color','default':'#303743'}]
static func _ctrl(id:String,label:String,group:String,lo:float,hi:float,d:float)->Dictionary:
	return {'id':id,'label':label,'group':group,'type':'float','min':lo,'max':hi,'step':0.01,'default':d}
static func defaults()->Dictionary:
	var out:Dictionary={}
	for c in get_controls():
		var parts:String=c.id
		var keys:=parts.split('.')
		if not out.has(keys[0]):out[keys[0]]={}
		out[keys[0]][keys[1]]=c.default
	return out
const LimbDetail=preload('res://character_lab/scripts/appearance/limb_detail.gd')
const FaceDetails=preload('res://character_lab/scripts/anatomy/face_details.gd')
static func apply_baked(character:Node3D,config:Dictionary)->void:
	var skin:Dictionary=config.get('skin',{})
	var marks:Dictionary=config.get('markings',{})
	var body_hair=preload('res://character_lab/scripts/grooming/body_hair_regions.gd').normalized_settings(config)
	var paint_layers=config.get('paint_layers',{})
	var limb_weights=LimbDetail.settings(config)
	var face_detail_weights=FaceDetails.settings(config)
	var signature:=JSON.stringify([skin,marks,body_hair,paint_layers,limb_weights,face_detail_weights])
	var mats:Dictionary
	if _cache.has(signature):mats=_cache[signature]
	else:
		mats=_bake(skin,marks,body_hair,paint_layers,limb_weights,face_detail_weights)
		if _cache.size()>=4:_cache.erase(_cache.keys()[0])
		_cache[signature]=mats
	for n in character.find_children('*','MeshInstance3D',true,false):
		var low:String=n.name.to_lower()
		if low=='body' or low=='bodymesh':n.material_override=mats.skin
		elif low in ['eyes','eye','eyesmesh','eyemesh']:_apply_eyes(n,effective_eyes(config))
		elif low.contains('teeth') or low.contains('tongue'):n.material_override=_oral_material(n,low.contains('teeth'))
static func _bake(s:Dictionary,m:Dictionary,body_hair:Dictionary={},paint_layers:Dictionary={},limb_weights:PackedFloat32Array=PackedFloat32Array(),face_weights:PackedFloat32Array=PackedFloat32Array())->Dictionary:
	LimbDetail.initialize()
	var face_relief=FaceDetails.bake(face_weights)
	cpu_bake_count+=1
	if _source==null:
		_source=load('res://character_lab/assets/appearance/skin_young.png').get_image();_source.convert(Image.FORMAT_RGB8)
		_aged=load('res://character_lab/assets/appearance/skin_age.png').get_image();_aged.convert(Image.FORMAT_RGB8)
		_regions=load('res://character_lab/assets/appearance/skin_regions.png').get_image();_regions.convert(Image.FORMAT_RGBA8)
		_young_normal=load('res://character_lab/assets/appearance/skin_young_normal.png').get_image();_young_normal.convert(Image.FORMAT_RGB8)
		_age_normal=load('res://character_lab/assets/appearance/skin_age_normal.png').get_image();_age_normal.convert(Image.FORMAT_RGB8)
		_pigment=load('res://character_lab/assets/appearance/pigment_variation.png').get_image();_pigment.convert(Image.FORMAT_L8)
		if FileAccess.file_exists('res://character_lab/assets/appearance/position_atlas.bin'):
			_position_f=FileAccess.get_file_as_bytes('res://character_lab/assets/appearance/position_atlas.bin').to_float32_array()
	var young:PackedByteArray=_source.get_data();var old:PackedByteArray=_aged.get_data();var zones:PackedByteArray=_regions.get_data()
	var yn:PackedByteArray=_young_normal.get_data();var an:PackedByteArray=_age_normal.get_data();var pigment:PackedByteArray=_pigment.get_data()
	var pixels:=PackedByteArray();pixels.resize(SKIN_RES*SKIN_RES*3)
	var normals:=PackedByteArray();normals.resize(SKIN_RES*SKIN_RES*3)
	var tone:float=clampf(float(s.get('tone',0.35)),0,1)
	# Retain authored RGB relationships (lips, ears, vascular skin) instead of repainting luminance.
	var target:=Color(0.96,0.79,0.67).lerp(Color(0.235,0.145,0.095),pow(tone,0.85))
	var undertone:float=float(s.get('undertone',0.1));target.r+=0.018*undertone;target.b-=0.016*undertone
	var tint:=Color(str(s.get('tint','#ffffff')))
	var lip_tint:=Color(str(s.get('lip_tint','#a95c62')));var lip_strength=clampf(float(s.get('lip_tint_strength',0.)),0.,1.)
	var lip_mask:PackedByteArray=LipTint.mask_bytes() if lip_strength>0. else PackedByteArray()
	var red_gain:float=target.r/0.88*tint.r;var green_gain:float=target.g/0.66*tint.g;var blue_gain:float=target.b/0.52*tint.b
	var age:float=clampf(float(s.get('age',0.1)),0,1)
	var freckles:float=float(s.get('freckles',0.15));var pores:float=float(s.get('pores',0.35))
	var pigment_amount:float=float(s.get('pigmentation',.2));var moles:float=float(s.get('moles',.1))
	var saturation:float=float(s.get('saturation',1.0));var redness:float=float(s.get('redness',0.15))
	var tattoo:float=float(m.get('tattoo',0));var scars:float=float(m.get('scars',0));var dirt:float=float(m.get('dirt',0));var paint:float=float(m.get('paint',0));var contamination:float=float(m.get('contamination',0))
	var has_marks:bool=tattoo+scars+dirt+paint+contamination>0.001
	var ink:=Color(str(m.get('tattoo_color','#24303b')))
	var noise:=FastNoiseLite.new();noise.seed=7411;noise.frequency=3.7
	var has_paint=PaintLayers.enabled(paint_layers)
	var has_paint_relief=PaintLayers.has_relief(paint_layers)
	var paint_state
	var painted_roughness=PackedByteArray();var painted_metallic=PackedByteArray();var painted_emission=PackedByteArray()
	var rough_gain=clampf((1.045-float(s.get('oiliness',.15))*.30+float(s.get('dryness',0.))*.12)*float(s.get('roughness',.65))/.65,.45,1.3)
	var normal_strength=.25+pores*.9+age*.15
	var rough_source=load('res://character_lab/assets/appearance/skin_roughness.png').get_image()
	if rough_source.is_compressed():rough_source.decompress()
	rough_source.convert(Image.FORMAT_L8);rough_source.clear_mipmaps();painted_roughness=rough_source.get_data()
	if has_paint:
		PaintLayers.prepare_bake(paint_layers)
		paint_state=PaintLayers._state(null) # immutable during this synchronous bake; avoid per-pixel global cache copying
		painted_metallic.resize(SKIN_RES*SKIN_RES);painted_emission.resize(SKIN_RES*SKIN_RES*3)
	var hair_settings=BodyHairMasks.bake_settings(body_hair) if preload('res://character_lab/scripts/grooming/body_hair_regions.gd').any_enabled(body_hair) else []
	for pixel in SKIN_RES*SKIN_RES:
		var i:int=pixel*3;var zi:int=pixel*4
		painted_roughness[pixel]=clampi(roundi(clampf(painted_roughness[pixel]/255.*rough_gain,0.,1.)*255.),0,255)
		var r:float=lerpf(young[i],old[i],age)/255.0*red_gain
		var g:float=lerpf(young[i+1],old[i+1],age)/255.0*green_gain
		var b:float=lerpf(young[i+2],old[i+2],age)/255.0*blue_gain
		var freckle:float=zones[zi+2]/255.0*freckles
		if zones[zi+2]>220:freckle+=moles*.3
		var pigment_value:float=1.0+(pigment[pixel]/255.0-.5)*pigment_amount*.35
		r*=pigment_value;g*=pigment_value;b*=pigment_value
		var rosy:float=zones[zi+1]/255.0*redness
		r*=1.0+rosy*0.08;g*=1.0-rosy*0.05;b*=1.0-rosy*0.055
		r*=1-freckle*0.48;g*=1-freckle*0.62;b*=1-freckle*0.65
		var luminance:float=r*0.2126+g*0.7152+b*0.0722
		r=lerpf(luminance,r,saturation);g=lerpf(luminance,g,saturation);b=lerpf(luminance,b,saturation)
		if not lip_mask.is_empty() and lip_mask[pixel]>0:
			var lip_color=LipTint.blend(Color(r,g,b),lip_tint,lip_strength*lip_mask[pixel]/255.);r=lip_color.r;g=lip_color.g;b=lip_color.b
		if has_marks and _position_f.size()==512*512*3:
			var x:int=pixel%SKIN_RES;var y:int=pixel/SKIN_RES
			var pi:int=((y/4)*512+x/4)*3
			var p:=Vector3(_position_f[pi],_position_f[pi+1],_position_f[pi+2])
			var col:=Color(r,g,b)
			var face:float=smoothstep(1.43,1.51,p.y)*smoothstep(0.04,0.09,p.z)
			if tattoo>0:
				var arm:float=smoothstep(0.18,0.28,absf(p.x))*(1-smoothstep(1.43,1.5,p.y))*smoothstep(0.85,0.95,p.y)
				var line:float=1-smoothstep(0.05,0.18,absf(sin(p.y*95+p.x*15)))
				var torso:float=smoothstep(1.05,1.12,p.y)*(1-smoothstep(1.3,1.37,p.y))*(1-smoothstep(0.16,0.22,absf(p.x)))
				col=col.lerp(ink,clampf((arm*line+torso*pow(absf(sin(p.x*80+p.y*40)),12))*tattoo,0,0.88))
			if scars>0:
				var scar:float=exp(-pow((p.x-.04+(p.y-1.5)*.25)/.002,2))*face*(1-smoothstep(1.62,1.68,p.y))
				col=col.lerp(col.lerp(Color(.8,.43,.38),.4),scar*scars*.75)
			if paint>0:
				var stripe:float=smoothstep(.45,.7,absf(sin(p.y*115+p.x*14)))
				col=col.lerp(Color(.13,.17,.15),face*stripe*paint*.85)
			if dirt+contamination>0:
				var n:float=noise.get_noise_3dv(p*30)
				col=col.lerp(Color(.16,.125,.08),maxf(0,n)*dirt*1.2)
				col=col.lerp(Color(.22,.29,.13),smoothstep(.15,.35,n)*contamination)
			r=col.r;g=col.g;b=col.b
		if has_paint:
			var pc=PaintLayers.blend(Color(r,g,b),Vector2((pixel%SKIN_RES+.5)/SKIN_RES,(pixel/SKIN_RES+.5)/SKIN_RES),paint_state);r=pc.r;g=pc.g;b=pc.b
		if not hair_settings.is_empty() and _position_f.size()==512*512*3:
			var hp=BodyHairMasks.position_at(_position_f,pixel%SKIN_RES,pixel/SKIN_RES)
			var hc=BodyHairMasks.blend(Color(r,g,b),hp,hair_settings);r=hc.r;g=hc.g;b=hc.b
		var definition=LimbDetail.strength(pixel,limb_weights);var vascular=LimbDetail.detail[pixel*4+3]/255.*definition;r*=1.-.045*vascular;g*=1.-.018*vascular;b*=1.-.009*vascular
		pixels[i]=int(clampf(r,0,1)*255);pixels[i+1]=int(clampf(g,0,1)*255);pixels[i+2]=int(clampf(b,0,1)*255)
		normals[i]=int(lerpf(yn[i],an[i],age));normals[i+1]=int(lerpf(yn[i+1],an[i+1],age));normals[i+2]=int(lerpf(yn[i+2],an[i+2],age))
		# Signed slope/roughness atlas contract shared with the live shader. Broad
		# tissue roughness is independent of fold edges; no compartment pigment.
		var anatomical_relief=Vector2(LimbDetail.detail[pixel*4]-128.,LimbDetail.detail[pixel*4+1]-128.)/127.*.75*definition
		var tissue_roughness=(LimbDetail.detail[pixel*4+2]-128.)/127.*.06*definition
		painted_roughness[pixel]=clampi(roundi(painted_roughness[pixel]+(tissue_roughness-.015*vascular)*255.),0,255)
		if not face_relief.is_empty():anatomical_relief+=Vector2(face_relief[pixel*2],face_relief[pixel*2+1])
		if has_paint:
			var uv=Vector2((pixel%SKIN_RES+.5)/SKIN_RES,(pixel/SKIN_RES+.5)/SKIN_RES);var scar=PaintLayers.sample(uv,true,paint_state)
			painted_metallic[pixel]=clampi(roundi(scar.b*255.),0,255);var ec=PaintLayers.sample_emission(uv,paint_state);painted_emission[i]=clampi(roundi(ec.r*255.),0,255);painted_emission[i+1]=clampi(roundi(ec.g*255.),0,255);painted_emission[i+2]=clampi(roundi(ec.b*255.),0,255)
			if scar.a>.001:
				if has_paint_relief:
					var dx=PaintLayers.sample(uv+Vector2(1./4096.,0),true,paint_state).r-PaintLayers.sample(uv-Vector2(1./4096.,0),true,paint_state).r
					var dy=PaintLayers.sample(uv+Vector2(0,1./4096.),true,paint_state).r-PaintLayers.sample(uv-Vector2(0,1./4096.),true,paint_state).r
					normals[i]=int(clampf(normals[i]/255.-dx*10./maxf(normal_strength,.25),0.,1.)*255.);normals[i+1]=int(clampf(normals[i+1]/255.-dy*10./maxf(normal_strength,.25),0.,1.)*255.)
				painted_roughness[pixel]=int(clampf(lerpf(painted_roughness[pixel]/255.,scar.g,scar.a),0.,1.)*255.)
		# Compose physical anatomical slopes AFTER the base skin/scar normal.
		# Previously facial relief was written before the source normal assignment
		# and overwritten, while live XY addition could collapse reconstructed Z.
		var nx=clampf(normals[i]/255.,.01,.99)*2.-1.;var ny=clampf(normals[i+1]/255.,.01,.99)*2.-1.
		var nz=sqrt(maxf(0.,1.-nx*nx-ny*ny))
		var tangent_z=maxf(nz,.0001)
		var tangent_normal=Vector3(nx*normal_strength+anatomical_relief.x*tangent_z,ny*normal_strength+anatomical_relief.y*tangent_z,tangent_z).normalized()
		normals[i]=clampi(roundi((tangent_normal.x*.5+.5)*255.),0,255);normals[i+1]=clampi(roundi((tangent_normal.y*.5+.5)*255.),0,255);normals[i+2]=clampi(roundi((tangent_normal.z*.5+.5)*255.),0,255)
	var image:=Image.create_from_data(SKIN_RES,SKIN_RES,false,Image.FORMAT_RGB8,pixels);image.generate_mipmaps()
	var normal:=Image.create_from_data(SKIN_RES,SKIN_RES,false,Image.FORMAT_RGB8,normals);normal.generate_mipmaps(true)
	var mat:=StandardMaterial3D.new();mat.resource_name='AnatomicalSkin_2K_PBR'
	mat.albedo_texture=ImageTexture.create_from_image(image)
	if not painted_metallic.is_empty():
		var metal_image=Image.create_from_data(SKIN_RES,SKIN_RES,false,Image.FORMAT_L8,painted_metallic);metal_image.generate_mipmaps();mat.metallic=1.;mat.metallic_texture=ImageTexture.create_from_image(metal_image);mat.metallic_texture_channel=BaseMaterial3D.TEXTURE_CHANNEL_RED
		var glow_image=Image.create_from_data(SKIN_RES,SKIN_RES,false,Image.FORMAT_RGB8,painted_emission);glow_image.generate_mipmaps();mat.emission_enabled=true;mat.emission=Color.WHITE;mat.emission_energy_multiplier=8.;mat.emission_texture=ImageTexture.create_from_image(glow_image)
	var rough_image=Image.create_from_data(SKIN_RES,SKIN_RES,false,Image.FORMAT_L8,painted_roughness);rough_image.generate_mipmaps();mat.roughness_texture=ImageTexture.create_from_image(rough_image)
	mat.roughness=1.;mat.roughness_texture_channel=BaseMaterial3D.TEXTURE_CHANNEL_RED
	mat.ao_enabled=true;mat.ao_texture=load('res://character_lab/assets/appearance/skin_cavity.png');mat.ao_texture_channel=BaseMaterial3D.TEXTURE_CHANNEL_RED;mat.ao_light_affect=.2
	mat.normal_enabled=true;mat.normal_texture=ImageTexture.create_from_image(normal);mat.normal_scale=1.
	mat.metallic_specular=0.5
	# Compatibility renderer has no usable subsurface pass. Do not fake unsupported SSS or break GLB parity.
	return {'skin':mat}
static func _apply_eyes(eyes:MeshInstance3D,e:Dictionary,live:bool=false,prepared_source:Mesh=null)->void:
	var expression_values={}
	for i in eyes.mesh.get_blend_shape_count():expression_values[str(eyes.mesh.get_blend_shape_name(i))]=eyes.get_blend_shape_value(i)
	var original:Mesh=prepared_source if prepared_source!=null else eyes.mesh
	if prepared_source!=null:eyes.set_meta('appearance_eye_source',prepared_source)
	elif original.get_surface_count()>1 and eyes.has_meta('appearance_eye_source'):
		original=eyes.get_meta('appearance_eye_source')
	else:eyes.set_meta('appearance_eye_source',original)
	if original.get_surface_count()==0:return
	# Build the complete visible pair before assigning the node mesh. A background
	# anatomy result is a raw single-surface source, never a visible fallback.
	var retained_iris:ShaderMaterial=null
	for surface in eyes.mesh.get_surface_count():
		var material=eyes.mesh.surface_get_material(surface)
		if material is ShaderMaterial and material.shader==load('res://character_lab/scripts/appearance/eye_live.gdshader'):retained_iris=material;break
	# Existing model has a genuine outer corneal shell; its original UV alpha distinguishes it.
	var arrays:Array=original.surface_get_arrays(0)
	var indices:PackedInt32Array=arrays[Mesh.ARRAY_INDEX];var uvs:PackedVector2Array=arrays[Mesh.ARRAY_TEX_UV]
	var partition_key=str(uvs.size())+':'+str(indices.size())
	if not _eye_partitions.has(partition_key):
		var atlas:Image=load('res://character_lab/assets/appearance/eye_base.png').get_image();atlas.convert(Image.FORMAT_RGBA8)
		var inner=PackedInt32Array();var cornea=PackedInt32Array()
		for i in range(0,indices.size(),3):
			var uv:Vector2=(uvs[indices[i]]+uvs[indices[i+1]]+uvs[indices[i+2]])/3
			var alpha:float=atlas.get_pixel(clampi(int(uv.x*atlas.get_width()),0,atlas.get_width()-1),clampi(int(uv.y*atlas.get_height()),0,atlas.get_height()-1)).a
			for k in 3:
				if alpha<.1:cornea.append(indices[i+k])
				else:inner.append(indices[i+k])
		_eye_partitions[partition_key]={'inner':inner,'cornea':cornea}
	var inner_indices:PackedInt32Array=_eye_partitions[partition_key].inner
	var cornea_indices:PackedInt32Array=_eye_partitions[partition_key].cornea
	var mesh:=ArrayMesh.new();mesh.blend_shape_mode=Mesh.BLEND_SHAPE_MODE_NORMALIZED
	for i in original.get_blend_shape_count():mesh.add_blend_shape(original.get_blend_shape_name(i))
	var expression_shapes=original.surface_get_blend_shape_arrays(0)
	if inner_indices.size()>0:
		var inner:Array=arrays.duplicate();inner[Mesh.ARRAY_INDEX]=inner_indices
		mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,inner,expression_shapes,{},Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE);mesh.surface_set_material(mesh.get_surface_count()-1,_eye_live(e,retained_iris) if live else _eye_material(e))
	if cornea_indices.size()>0:
		var shell:Array=arrays.duplicate();shell[Mesh.ARRAY_INDEX]=cornea_indices
		mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,shell,expression_shapes,{},Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE)
		var cornea:=StandardMaterial3D.new();cornea.resource_name='Clear_Cornea_PBR';cornea.albedo_color=Color(1,1,1,0.018)
		cornea.transparency=BaseMaterial3D.TRANSPARENCY_ALPHA;cornea.roughness=.09;cornea.metallic_specular=.5
		# A single dielectric corneal interface: no redundant clearcoat highlight.
		cornea.clearcoat_enabled=false
		cornea.cull_mode=BaseMaterial3D.CULL_BACK;cornea.render_priority=1
		mesh.surface_set_material(mesh.get_surface_count()-1,cornea)
	eyes.material_override=null;eyes.mesh=mesh
	eyes.set_meta('appearance_eye_stream_ready',mesh.get_surface_count()==2 and mesh.get_blend_shape_count()==0);eyes.set_meta('appearance_eye_vertex_count',arrays[Mesh.ARRAY_VERTEX].size())
	for i in mesh.get_blend_shape_count():eyes.set_blend_shape_value(i,float(expression_values.get(str(mesh.get_blend_shape_name(i)),0.)))
static func _eye_material(e:Dictionary)->StandardMaterial3D:
	eye_bake_count+=1
	var signature:String=JSON.stringify(e)
	if _eye_cache.has(signature):return _eye_cache[signature]
	var original:Image=load('res://character_lab/assets/appearance/eye_base.png').get_image();original.convert(Image.FORMAT_RGBA8);original.resize(1024,1024,Image.INTERPOLATE_LANCZOS)
	var response:Image=load('res://character_lab/assets/appearance/eye_response.png').get_image();var normal_source:Image=load('res://character_lab/assets/appearance/eye_micro_normal.png').get_image()
	for source in [response,normal_source]:
		if source.is_compressed():source.decompress()
	var emission_map=Image.create(1024,1024,false,Image.FORMAT_RGB8);var max_emission=0.
	for side in ['left','right']:max_emission=maxf(max_emission,float(e.get('sides',{}).get(side,e).get('emission',0.)))
	var image=Image.create(1024,1024,false,Image.FORMAT_RGBA8);var rough=Image.create(1024,1024,false,Image.FORMAT_L8);var normals=Image.create(1024,1024,false,Image.FORMAT_RGB8)
	var tint=Color(str(e.get('iris_color','#68482b')));var secondary=Color(str(e.get('secondary_color','#497784')))
	var iris_size=float(e.get('iris_size',1.));var pupil_size=float(e.get('pupil_size',1.))
	for y in 1024:
		var local:Dictionary=e.get('sides',{}).get('left' if y>=512 else 'right',e)
		iris_size=float(local.get('iris_size',1.));pupil_size=float(local.get('pupil_size',1.))
		var mode=str(local.get('mode','Natural'));var pupil_shape=str(local.get('pupil_shape','Round'));var solid=Color(str(local.get('solid_color','#79c9ff')));var pattern_color=Color(str(local.get('pattern_color','#b8edff')));var sclera_tint=Color(str(local.get('sclera_color','#ffffff')));var eye_emission=float(local.get('emission',0.));var pattern_strength=float(local.get('pattern',.5))
		var selected_tint=Color(str(local.get('iris_color','#68482b')))
		if not e.has('sides') and y>=512 and e.get('heterochromia',false):selected_tint=secondary
		for x in 1024:
			var center=Vector2(724,304) if y<512 else Vector2(300,728);var delta=Vector2(x,y)-center;var radius=delta.length();var boundary=116.*iris_size;var r=radius
			if radius<boundary:
				r=radius/iris_size;var pr=36.*pupil_size;r=r/pupil_size if r<pr else 36.+(r-pr)*80./(116.-pr)
			elif radius<220.:r=lerpf(116.+radius-boundary,radius,smoothstep(boundary,220.,radius))
			if pupil_shape!='Round' and radius<boundary:r=maxf(42.,radius/iris_size)
			var sample=center+delta.normalized()*r;var sx=clampi(roundi(sample.x),0,1023);var sy=clampi(roundi(sample.y),0,1023)
			var c=original.get_pixel(sx,sy);var opacity=c.a;var data=response.get_pixel(sx,sy);var lum=c.r*.2126+c.g*.7152+c.b*.0722
			var pupil=data.b
			if pupil_shape!='Round':
				var axis=delta/iris_size;var pr=36.*pupil_size;var cross=absf(axis.x) if pupil_shape=='Vertical slit' else absf(axis.y);var along=absf(axis.y) if pupil_shape=='Vertical slit' else absf(axis.x)
				pupil=(1.-smoothstep(.96,1.04,cross/(pr*.28)+pow(along/(pr*1.75),2.)))*(1.-smoothstep(boundary-1.,boundary+1.,radius))
			var eye_tint=selected_tint
			var sclera_rgb=c*Color(.91,.95,1.).lerp(Color(1.,.82,.65),clampf(float(local.get('sclera',.1)),0.,1.))*.94*sclera_tint
			c=sclera_rgb.lerp(eye_tint*(.12+lum*2.8),data.g*(1.-pupil)).lerp(Color(.003,.0025,.002),pupil)
			if mode=='Fantasy iris':
				var angle=atan2(delta.y,delta.x);var pattern=pow(.5+.5*sin(angle*18.+sin(angle*7.)*2.+radius*.055),5.)*pattern_strength*data.g*(1.-pupil)
				c=c.lerp(pattern_color,pattern)
			if mode=='Solid color':c=solid
			var emissive=c.clamp()*(1. if mode=='Solid color' else data.g*(1.-pupil))*eye_emission/maxf(max_emission,.001)
			emission_map.set_pixel(x,y,emissive.clamp());c.a=opacity
			image.set_pixel(x,y,c.clamp());rough.set_pixel(x,y,Color(.18,.18,.18) if mode=='Solid color' else Color(data.r,data.r,data.r));normals.set_pixel(x,y,Color(.5,.5,1.) if mode=='Solid color' else normal_source.get_pixel(sx,sy))
	image.generate_mipmaps();rough.generate_mipmaps();normals.generate_mipmaps()
	var mat=StandardMaterial3D.new();mat.resource_name='Layered_Iris_Sclera_1K_PBR';mat.albedo_texture=ImageTexture.create_from_image(image)
	mat.roughness=1.;mat.roughness_texture=ImageTexture.create_from_image(rough);mat.roughness_texture_channel=BaseMaterial3D.TEXTURE_CHANNEL_RED;mat.metallic_specular=.22
	mat.normal_enabled=true;mat.normal_texture=ImageTexture.create_from_image(normals);mat.normal_scale=1.
	if max_emission>0.:
		emission_map.generate_mipmaps();mat.emission_enabled=true;mat.emission=Color.WHITE;mat.emission_texture=ImageTexture.create_from_image(emission_map);mat.emission_energy_multiplier=max_emission
	mat.transparency=BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR;mat.alpha_scissor_threshold=.1
	if _eye_cache.size()>=8:_eye_cache.erase(_eye_cache.keys()[0])
	_eye_cache[signature]=mat
	return mat

# Runtime materials are uniform-driven. CPU texture baking is export-only.
static var _live_position:ImageTexture
static var _live_dirt:ImageTexture
static func _initialize_live_maps()->void:
	if _live_position!=null:return
	var bytes=FileAccess.get_file_as_bytes('res://character_lab/assets/appearance/position_atlas.bin')
	_live_position=ImageTexture.create_from_image(Image.create_from_data(512,512,false,Image.FORMAT_RGBF,bytes))
	var positions=bytes.to_float32_array();var noise=FastNoiseLite.new();noise.seed=7411;noise.frequency=3.7
	var samples=PackedFloat32Array();samples.resize(512*512)
	for i in samples.size():samples[i]=noise.get_noise_3dv(Vector3(positions[i*3],positions[i*3+1],positions[i*3+2])*30.)
	_live_dirt=ImageTexture.create_from_image(Image.create_from_data(512,512,false,Image.FORMAT_RF,samples.to_byte_array()))
static func _skin_texture(name:String,quality:String)->Texture2D:
	var size=1024 if quality=='Balanced (1K)' else (512 if quality=='Low (512)' else 2048)
	var key=name+':'+str(size)
	if _texture_tiers.has(key):return _texture_tiers[key]
	var source:Texture2D=load('res://character_lab/assets/appearance/'+(name if size==2048 else 'tiers/'+name+'_'+str(size))+'.png')
	var image=source.get_image()
	if image.is_compressed():image.decompress()
	image.clear_mipmaps()
	if image.get_width()!=size:image.resize(size,size,Image.INTERPOLATE_LANCZOS)
	image.generate_mipmaps(name.ends_with('_normal'))
	var texture=ImageTexture.create_from_image(image);_texture_tiers[key]=texture
	return texture
static func _skin_live(s:Dictionary,m:Dictionary,existing:ShaderMaterial=null,body_hair:Dictionary={},paint_layers:Dictionary={})->ShaderMaterial:
	var mat=existing
	if mat==null:
		_initialize_live_maps();mat=ShaderMaterial.new();mat.shader=load('res://character_lab/scripts/appearance/skin_live.gdshader');mat.resource_name='Live_Anatomical_Skin_2K'
		mat.set_shader_parameter('position_smooth',_live_position);mat.set_shader_parameter('position_map',_live_position);mat.set_shader_parameter('dirt_map',_live_dirt)
		mat.set_shader_parameter('lip_tint_mask',LipTint.mask())
	var quality=str(s.get('texture_quality','Full (2K)'))
	if mat.get_meta('texture_quality','')!=quality:
		for pair in [['young_map','skin_young'],['aged_map','skin_age'],['young_normal','skin_young_normal'],['aged_normal','skin_age_normal'],['region_map','skin_regions'],['pigment_map','pigment_variation'],['roughness_map','skin_roughness'],['cavity_map','skin_cavity']]:
			mat.set_shader_parameter(pair[0],_skin_texture(pair[1],quality))
		mat.set_meta('texture_quality',quality)
	var tone=clampf(float(s.get('tone',.35)),0.,1.)
	var target=Color(.96,.79,.67).lerp(Color(.235,.145,.095),pow(tone,.85));var undertone=float(s.get('undertone',.1));target.r+=.018*undertone;target.b-=.016*undertone
	var tint=Color(str(s.get('tint','#ffffff')))
	mat.set_shader_parameter('skin_gain',Vector3(target.r/.88*tint.r,target.g/.66*tint.g,target.b/.52*tint.b))
	var lip_tint=Color(str(s.get('lip_tint','#a95c62')))
	mat.set_shader_parameter('lip_tint_color',Vector3(lip_tint.r,lip_tint.g,lip_tint.b));mat.set_shader_parameter('lip_tint_strength',clampf(float(s.get('lip_tint_strength',0.)),0.,1.))
	for key in ['age','freckles','moles','pigmentation','redness','saturation']:mat.set_shader_parameter(key,float(s.get(key,defaults().skin.get(key,0.))))
	for key in ['tattoo','scars','dirt','paint','contamination']:mat.set_shader_parameter(key,float(m.get(key,0.)))
	var ink=Color(str(m.get('tattoo_color','#24303b')));mat.set_shader_parameter('ink',Vector3(ink.r,ink.g,ink.b))
	mat.set_shader_parameter('roughness_gain',clampf((1.045-float(s.get('oiliness',.15))*.30+float(s.get('dryness',0.))*.12)*float(s.get('roughness',.65))/.65,.45,1.3))
	mat.set_shader_parameter('normal_depth',.25+float(s.get('pores',.35))*.9+float(s.get('age',.1))*.15)
	preload('res://character_lab/scripts/grooming/body_hair_masks.gd').apply(mat,body_hair)
	PaintLayers.apply(mat,paint_layers)
	return mat
static func _eye_live(e:Dictionary,existing:ShaderMaterial=null)->ShaderMaterial:
	var mat=existing
	if mat==null:mat=ShaderMaterial.new()
	mat.shader=load('res://character_lab/scripts/appearance/eye_live.gdshader');mat.resource_name='Live_Iris_Sclera'
	# Rebind cached immutable textures even when retaining an existing material.
	mat.set_shader_parameter('eye_map',load('res://character_lab/assets/appearance/eye_base.png'));mat.set_shader_parameter('eye_response',load('res://character_lab/assets/appearance/eye_response.png'));mat.set_shader_parameter('eye_normal',load('res://character_lab/assets/appearance/eye_micro_normal.png'))
	for key in ['iris_color','secondary_color']:
		var c=Color(str(e.get(key,'#68482b' if key=='iris_color' else '#497784')));mat.set_shader_parameter(key,Vector3(c.r,c.g,c.b))
	mat.set_shader_parameter('heterochromia',bool(e.get('heterochromia',false)))
	for key in ['iris_size','pupil_size','sclera']:mat.set_shader_parameter(key,float(e.get(key,.1 if key=='sclera' else 1.)))
	for side in ['left','right']:
		var local:Dictionary=e.get('sides',{}).get(side,e)
		var tint=Color(str(local.get('iris_color','#68482b')))
		if not e.has('sides') and side=='left' and e.get('heterochromia',false):tint=Color(str(e.get('secondary_color','#497784')))
		mat.set_shader_parameter(side+'_iris_color',Vector3(tint.r,tint.g,tint.b))
		mat.set_shader_parameter(side+'_mode',['Natural','Fantasy iris','Solid color'].find(str(local.get('mode','Natural'))))
		mat.set_shader_parameter(side+'_pupil_shape',['Round','Vertical slit','Horizontal slit'].find(str(local.get('pupil_shape','Round'))))
		for color_key in ['solid_color','pattern_color','sclera_color']:
			var color=Color(str(local.get(color_key,{'solid_color':'#79c9ff','pattern_color':'#b8edff','sclera_color':'#ffffff'}[color_key])));mat.set_shader_parameter(side+'_'+color_key,Vector3(color.r,color.g,color.b))
		mat.set_shader_parameter(side+'_emission',float(local.get('emission',0.)));mat.set_shader_parameter(side+'_pattern',float(local.get('pattern',.5)))
		for key in ['iris_size','pupil_size','sclera']:mat.set_shader_parameter(side+'_'+key,float(local.get(key,.1 if key=='sclera' else 1.)))
	return mat
static func apply(character:Node3D,config:Dictionary,update_eyes:bool=true)->void:
	for n in character.find_children('*','MeshInstance3D',true,false):
		var low:String=n.name.to_lower()
		if low in ['body','bodymesh']:n.material_override=_skin_live(config.get('skin',{}),config.get('markings',{}),n.material_override if n.material_override is ShaderMaterial else null,preload('res://character_lab/scripts/grooming/body_hair_regions.gd').normalized_settings(config),config.get('paint_layers',{}));LimbDetail.bind(n.material_override,config);FaceDetails.bind(n.material_override,config)
		elif update_eyes and low in ['eyes','eye','eyesmesh','eyemesh']:_apply_eyes(n,effective_eyes(config),true)
		elif low.contains('teeth') or low.contains('tongue'):
			if not n.material_override:n.material_override=_oral_material(n,low.contains('teeth'))
static func apply_shape_materials(character:Node3D,config:Dictionary,update_eyes:bool)->void:
	# Shape updates retain skin/paint/body-hair uniforms. Their property handlers
	# already update materials; rebinding the atlas on each nose drag is unrelated work.
	if not update_eyes:return
	for key in character.get_meta('anatomy_mesh_map',{}):
		if str(key).to_lower() in ['eyes','eye','eyesmesh','eyemesh']:
			_apply_eyes(character.get_meta('anatomy_mesh_map')[key],effective_eyes(config),true)
static func update_materials(character:Node3D,config:Dictionary,key:String)->void:
	for n in character.find_children('*','MeshInstance3D',true,false):
		var low:String=n.name.to_lower()
		if (key.begins_with('skin.') or key.begins_with('markings.') or key.begins_with('body_hair.') or key.begins_with('paint_layers.')) and low in ['body','bodymesh']:
			n.material_override=_skin_live(config.get('skin',{}),config.get('markings',{}),n.material_override if n.material_override is ShaderMaterial else null,preload('res://character_lab/scripts/grooming/body_hair_regions.gd').normalized_settings(config),config.get('paint_layers',{}));LimbDetail.bind(n.material_override,config);FaceDetails.bind(n.material_override,config)
		elif key.begins_with('eyes.') and low in ['eyes','eye','eyesmesh','eyemesh']:
			for i in n.mesh.get_surface_count():
				var mat=n.mesh.surface_get_material(i)
				if mat is ShaderMaterial:_eye_live(effective_eyes(config),mat)
		elif key=='underwear.color' and n.get_parent().name=='FittedUnderwear':
			if n.material_override is StandardMaterial3D:n.material_override.albedo_color=Color(str(config.underwear.color))
			for i in n.mesh.get_surface_count():
				var mat=n.mesh.surface_get_material(i)
				if mat is StandardMaterial3D:mat.albedo_color=Color(str(config.underwear.color))

static func _oral_material(node:MeshInstance3D,teeth:bool)->StandardMaterial3D:
	# Do not inherit emissive, clearcoat or unshaded settings from imported oral materials.
	var material=StandardMaterial3D.new()
	material.resource_name='Teeth_Gingiva_PBR' if teeth else 'Tongue_PBR'
	material.albedo_texture=load('res://character_lab/assets/appearance/oral_'+('teeth' if teeth else 'tongue')+'.png')
	material.albedo_color=Color(.82,.78,.70) if teeth else Color(.72,.53,.50)
	var tissue='teeth' if teeth else 'tongue'
	material.roughness=1.;material.roughness_texture=load('res://character_lab/assets/appearance/oral_'+tissue+'_roughness.png');material.roughness_texture_channel=BaseMaterial3D.TEXTURE_CHANNEL_RED
	material.normal_enabled=true;material.normal_texture=load('res://character_lab/assets/appearance/oral_'+tissue+'_normal.png');material.normal_scale=1.
	material.metallic=0.;material.metallic_specular=.22 if teeth else .18
	material.clearcoat_enabled=false;material.emission_enabled=false;material.cull_mode=BaseMaterial3D.CULL_BACK
	return material

static func update_muscle_material(character:Node3D,config:Dictionary)->void:
	if not character.has_meta('anatomy'):return
	var body=character.get_meta('anatomy').body
	if body.material_override is ShaderMaterial:
		body.material_override.set_shader_parameter('limb_definition',LimbDetail.settings(config))

static func effective_eyes(config:Dictionary)->Dictionary:
	var out:Dictionary=config.get('eyes',{}).duplicate(true);out.sides={}
	for side in ['left','right']:
		var local=config.get('eyes',{}).duplicate(true)
		if side=='left' and local.get('heterochromia',false):local.iris_color=local.get('secondary_color','#497784')
		for key in config.get('side_overrides',{}):
			if str(key).begins_with('eyes.') and config.side_overrides[key].has(side):local[str(key).trim_prefix('eyes.')]=config.side_overrides[key][side]
		out.sides[side]=local
	return out

static func update_face_details(character:Node3D,config:Dictionary)->void:
	if not character.has_meta('anatomy'):return
	var body=character.get_meta('anatomy').body
	if body.material_override is ShaderMaterial:FaceDetails.bind(body.material_override,config)
