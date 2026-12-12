extends RefCounted
## Original relief artwork, uniform-driven while editing; baked PBR only at export.
static var shader:Shader
static var portable_cache={}
static func apply(node:MeshInstance3D,cfg:Dictionary,p:Dictionary)->void:
 if shader==null:shader=load('res://character_lab/scripts/accessories/engraving.gdshader')
 var mat:ShaderMaterial=node.material_override if node.material_override is ShaderMaterial and node.material_override.shader==shader else ShaderMaterial.new()
 mat.shader=shader
 var surface='metal' if float(cfg.metallic)>.5 else 'cloth' if cfg.type=='Cloth' else 'leather' if cfg.type=='Leather' else 'wood' if cfg.type in ['Wood','Horn'] else 'stone' if cfg.type in ['Stone','Bone'] else 'polymer'
 for pair in [['surface_color',Color(str(cfg.color))],['surface_metallic',float(cfg.metallic)],['surface_roughness',clampf(float(cfg.roughness)+float(cfg.get('wear',0.))*.12,.06,1.)],['micro_strength',.12 if cfg.type in ['Glass','Crystal','Ceramic'] else .35 if surface=='metal' else .65],['engraving_repeat',float(p.engraving_repeat)],['engraving_depth',float(p.engraving_depth)]]:mat.set_shader_parameter(pair[0],pair[1])
 for channel in ['color','normal','roughness']:mat.set_shader_parameter('base_'+channel,load('res://character_lab/assets/accessories/materials/'+surface+'_'+channel+'.png'))
 mat.set_shader_parameter('engraving_texture',load('res://character_lab/assets/accessories/materials/engraving_'+str(p.engraving).to_lower()+'.png'))
 node.material_override=mat
static func _sample(image:Image,u:float,v:float)->Color:
 var x=fposmod(u,1.)*image.get_width()-.5;var y=fposmod(v,1.)*image.get_height()-.5
 var ix=int(floor(x));var iy=int(floor(y));var fx=x-floor(x);var fy=y-floor(y)
 var a=image.get_pixel(posmod(ix,image.get_width()),posmod(iy,image.get_height())).lerp(image.get_pixel(posmod(ix+1,image.get_width()),posmod(iy,image.get_height())),fx)
 var b=image.get_pixel(posmod(ix,image.get_width()),posmod(iy+1,image.get_height())).lerp(image.get_pixel(posmod(ix+1,image.get_width()),posmod(iy+1,image.get_height())),fx)
 return a.lerp(b,fy)
static func portable(source:ShaderMaterial)->StandardMaterial3D:
 var textures=[];var ids=[]
 for name_ in ['base_color','base_normal','base_roughness','engraving_texture']:
  var texture:Texture2D=source.get_shader_parameter(name_);textures.append(texture.get_image());ids.append(texture.resource_path)
 var repeat=float(source.get_shader_parameter('engraving_repeat'));var depth=float(source.get_shader_parameter('engraving_depth'));var micro=float(source.get_shader_parameter('micro_strength'));var roughness=float(source.get_shader_parameter('surface_roughness'))
 var key=str([ids,repeat,depth,micro,roughness]);var maps=[]
 if portable_cache.has(key):maps=portable_cache[key]
 else:
  var width=1024;var height=256
  var color=Image.create(width,height,false,Image.FORMAT_RGB8);var normal=Image.create(width,height,false,Image.FORMAT_RGB8);var rough=Image.create(width,height,false,Image.FORMAT_RGB8)
  for y in height:
   var v=(y+.5)/height;var band=v*2.;var mask=smoothstep(.02,.14,band)*(1.-smoothstep(.86,.98,band))
   for x in width:
    var u=(x+.5)/width;var detail=_sample(textures[3],u*repeat,band);var grain=_sample(textures[1],u,v)
    var n=Vector3((grain.r*2.-1.)*micro+(detail.r*2.-1.)*depth*mask,(grain.g*2.-1.)*micro+(detail.g*2.-1.)*depth*mask,1.).normalized()
    normal.set_pixel(x,y,Color(n.x*.5+.5,n.y*.5+.5,n.z*.5+.5))
    var coverage=detail.a*mask*minf(depth,1.);var base=_sample(textures[0],u,v).srgb_to_linear()*(1.-coverage*.035)
    color.set_pixel(x,y,base.linear_to_srgb());var r=clampf(roughness*_sample(textures[2],u,v).r+coverage*.16,.06,1.);rough.set_pixel(x,y,Color(r,r,r))
  for img in [color,normal,rough]:img.generate_mipmaps();maps.append(ImageTexture.create_from_image(img))
  # Bounded export cache, never a per-drag CPU bake.
  if portable_cache.size()>=24:portable_cache.clear()
  portable_cache[key]=maps
 var mat=StandardMaterial3D.new();mat.albedo_color=source.get_shader_parameter('surface_color');mat.albedo_texture=maps[0];mat.normal_enabled=true;mat.normal_texture=maps[1];mat.normal_scale=1.;mat.roughness=1.;mat.roughness_texture=maps[2];mat.roughness_texture_channel=BaseMaterial3D.TEXTURE_CHANNEL_RED;mat.metallic=float(source.get_shader_parameter('surface_metallic'));mat.metallic_specular=.4
 return mat
