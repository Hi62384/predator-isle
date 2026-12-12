extends RefCounted
## Runtime strand-detail material. Scene exports preserve the shader. glTF uses
## the high-frequency diffuse/roughness response as native-resolution PBR maps.
## Derivative-based micro-relief remains a scene-shader feature.
static func atlas_for(asset:String)->String:
 if asset in ['design_curly_locks','design_pony_high','design_pony_low','design_pigtails','design_bun','design_high_bun','design_space_buns','design_half_up']:return 'design_curl_cards'
 return 'design_strands' if asset.begins_with('design_') else asset
static func create(asset:String,row:Dictionary)->ShaderMaterial:
 var mat=ShaderMaterial.new();mat.shader=load('res://character_lab/scripts/grooming/hair_surface.gdshader')
 mat.set_shader_parameter('strand_atlas',load('res://character_lab/assets/grooming/'+atlas_for(asset)+'_texture.png'))
 mat.set_meta('hair_surface_asset',asset);update(mat,row);return mat
static func update(mat:ShaderMaterial,row:Dictionary)->void:
 mat.set_shader_parameter('hair_color',Color(str(row.color)))
 mat.set_shader_parameter('surface_roughness',clampf(float(row.roughness),.25,1.))
 mat.set_shader_parameter('coverage_threshold',.28)
 mat.set_shader_parameter('coverage_density',1.-clampf(float(row.thinning),0.,1.))
static var baked_cache={}
static func _bake_interchange(source:Image,roughness:float,hair:Color,density:float)->Dictionary:
 # Technical shader-to-PBR conversion for GLB, not a change to the licensed
 # source atlas. Preserve its native pixel dimensions and alpha coverage.
 var hair_linear=hair.srgb_to_linear()
 var linear=source.duplicate();linear.convert(Image.FORMAT_RGBA8)
 var broad=linear.duplicate();broad.resize(maxi(1,linear.get_width()/32),maxi(1,linear.get_height()/32),Image.INTERPOLATE_TRILINEAR)
 var width=linear.get_width();var height=linear.get_height();var color=Image.create(width,height,false,Image.FORMAT_RGBA8);var surface=Image.create(width,height,false,Image.FORMAT_L8)
 for y in height:
  var by=(float(y)+.5)*broad.get_height()/height-.5;var y0=clampi(floori(by),0,broad.get_height()-1);var y1=mini(y0+1,broad.get_height()-1)
  for x in width:
   var bx=(float(x)+.5)*broad.get_width()/width-.5;var x0=clampi(floori(bx),0,broad.get_width()-1);var x1=mini(x0+1,broad.get_width()-1)
   var low=broad.get_pixel(x0,y0).lerp(broad.get_pixel(x1,y0),clampf(bx-floorf(bx),0.,1.)).lerp(broad.get_pixel(x0,y1).lerp(broad.get_pixel(x1,y1),clampf(bx-floorf(bx),0.,1.)),clampf(by-floorf(by),0.,1.))
   low=low.srgb_to_linear()
   var raw=linear.get_pixel(x,y).srgb_to_linear();var high=raw.r*.2126+raw.g*.7152+raw.b*.0722;var mean=low.r*.2126+low.g*.7152+low.b*.0722
   var strand=clampf(pow(clampf((high+.006)/(mean+.006),.3,2.2),.52),.5,1.38)
   var encoded=Color(minf(1.,hair_linear.r*strand),minf(1.,hair_linear.g*strand),minf(1.,hair_linear.b*strand),source.get_pixel(x,y).a*(1. if density>.00001 and fposmod(sin(floorf((float(x)+.5)/width*2048.)*12.9898)*43758.5453,1.)<=density else 0.)).linear_to_srgb();color.set_pixel(x,y,encoded)
   var r=clampf(roughness+(1.-strand)*.11,.28,.96);surface.set_pixel(x,y,Color(r,r,r))
 color.generate_mipmaps();surface.generate_mipmaps();return {'color':color,'roughness':surface}
static func portable_baked(root:Node,tree:SceneTree)->void:
 for child in root.get_children():await portable_baked(child,tree)
 if not root is MeshInstance3D or root.mesh==null:return
 for surface in root.mesh.get_surface_count():
  var source=root.mesh.surface_get_material(surface)
  if not source is ShaderMaterial or not source.has_meta('hair_surface_asset'):continue
  var asset=str(source.get_meta('hair_surface_asset'));var roughness=float(source.get_shader_parameter('surface_roughness'));var hair:Color=source.get_shader_parameter('hair_color');var density=float(source.get_shader_parameter('coverage_density'));var atlas_key=atlas_for(asset);var key=atlas_key+':'+str(snappedf(roughness,.001))+':'+hair.to_html()+':'+str(snappedf(density,.001));var baked:Dictionary
  if baked_cache.has(key):baked=baked_cache[key]
  else:
   var image:Image=source.get_shader_parameter('strand_atlas').get_image()
   if image.is_compressed():image.decompress()
   var worker=Thread.new();var error=worker.start(_bake_interchange.bind(image,roughness,hair,density))
   if error==OK:
    while worker.is_alive():await tree.process_frame
    baked=worker.wait_to_finish()
   else:baked=_bake_interchange(image,roughness,hair,density)
   if baked_cache.size()>=8:baked_cache.erase(baked_cache.keys()[0])
   baked_cache[key]=baked
  var mat=StandardMaterial3D.new();mat.albedo_color=Color.WHITE;mat.albedo_texture=ImageTexture.create_from_image(baked.color)
  mat.roughness=1.;mat.roughness_texture=ImageTexture.create_from_image(baked.roughness);mat.roughness_texture_channel=BaseMaterial3D.TEXTURE_CHANNEL_RED;mat.metallic_specular=.22;mat.cull_mode=BaseMaterial3D.CULL_DISABLED;mat.vertex_color_use_as_albedo=true
  mat.transparency=BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR;mat.alpha_scissor_threshold=float(source.get_shader_parameter('coverage_threshold'));root.set_surface_override_material(surface,mat)
