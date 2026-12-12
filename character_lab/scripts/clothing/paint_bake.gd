extends RefCounted
## Portable PBR conversion. Live editing never calls this 4K export baker.
const Context=preload('res://character_lab/scripts/markings/paint_surface_context.gd')
const P=preload('res://character_lab/scripts/markings/paint_layers.gd')
static func _parameter(material:ShaderMaterial,name:String,fallback):
 var value=material.get_shader_parameter(name);return fallback if value==null else value
static func _image(material:ShaderMaterial,name:String,fallback:Color)->Image:
 var texture=_parameter(material,name,null);var image:Image=texture.get_image() if texture is Texture2D else null
 if image==null or image.is_empty():image=Image.create(1,1,false,Image.FORMAT_RGBA8);image.fill(fallback)
 else:image=image.duplicate();image.decompress();image.convert(Image.FORMAT_RGBA8);image.clear_mipmaps()
 return image
static func _repeat(source:Image,scale_:float,resolution:int)->Image:
 # Catalog fabric frequencies are integral (12/24), so native repeated blits
 # followed by one native resize preserve the exact global UV phase.
 var count=maxi(1,roundi(scale_));var width=source.get_width()*count;var height=source.get_height()*count
 var output=Image.create(width,height,false,Image.FORMAT_RGBA8)
 for y in count:
  for x in count:output.blit_rect(source,Rect2i(Vector2i.ZERO,source.get_size()),Vector2i(x*source.get_width(),y*source.get_height()))
 output.resize(resolution,resolution,Image.INTERPOLATE_BILINEAR);return output
static func _texture(image:Image)->ImageTexture:
 image.generate_mipmaps();return ImageTexture.create_from_image(image)
static func _base(material:ShaderMaterial)->StandardMaterial3D:
 var out=StandardMaterial3D.new();out.resource_name='Garment_PBR';out.cull_mode=BaseMaterial3D.CULL_DISABLED;out.albedo_color=_parameter(material,'garment_color',Color.WHITE);out.albedo_texture=_parameter(material,'fabric_albedo',null);out.uv1_scale=Vector3.ONE*float(_parameter(material,'fabric_uv_scale',24.));out.metallic=float(_parameter(material,'garment_metallic',0.));out.roughness=1.
 var rough=_image(material,'fabric_roughness',Color(.65,.65,.65));var amount=float(_parameter(material,'garment_roughness',.65))/.65
 for y in rough.get_height():
  for x in rough.get_width():var value=clampf(rough.get_pixel(x,y).r*amount,.03,1.);rough.set_pixel(x,y,Color(value,value,value))
 out.roughness_texture=_texture(rough);out.roughness_texture_channel=BaseMaterial3D.TEXTURE_CHANNEL_RED;out.normal_enabled=true;out.normal_texture=_parameter(material,'fabric_normal',null);out.normal_scale=float(_parameter(material,'fabric_normal_strength',.65));return out
static func _relief_fields(context,settings:Dictionary)->Dictionary:
 # Keep the neutral height exactly .5. The shared RGBA8 composite rounds it
 # to128/255 and would create an artificial seam against an absent tile.
 # Garments allow Drawing/Image only; this is the same ordered float height
 # mixing as paint_sample, without re-quantizing height before derivatives.
 var enabled=false
 for layer in settings.layers:
  if layer.enabled and float(layer.opacity)>.001 and absf(float(layer.get('depth',0.)))>.0001:enabled=true;break
 if not enabled:return {}
 var fields={}
 for tile in context.occupied:
  var heights=PackedFloat32Array();heights.resize(512*512);heights.fill(.5)
  var deformed=false
  for i in settings.layers.size():
   var layer:Dictionary=settings.layers[i]
   if not layer.enabled or float(layer.opacity)<.001 or i>=context.layer_images.size() or not context.layer_images[i].has(tile):continue
   var depth=float(layer.get('depth',0.))
   if depth==0. and not deformed:continue
   deformed=deformed or depth!=0.
   var pixels:PackedByteArray=context.layer_images[i][tile].get_data();var opacity=float(layer.opacity)/255.;var target=.5+depth*.4
   for pixel in heights.size():
    var alpha=int(pixels[pixel*4+3])
    if alpha>0:heights[pixel]=lerpf(heights[pixel],target,float(alpha)*opacity)
  fields[int(tile)]=heights
 return fields
static func _relief_height(fields:Dictionary,uv:Vector2)->float:
 var x=clampi(int(uv.x*4096.),0,4095);var y=clampi(int(uv.y*4096.),0,4095);var tile=(y/512)*8+x/512
 return fields[tile][(y%512)*512+x%512] if fields.has(tile) else .5
static func _normal_regions(occupied:Dictionary,resolution:int)->Dictionary:
 # Union padded row intervals once. Adjacent occupied tiles must not apply
 # normal relief twice, and a one-texel fringe can extend into an empty tile.
 var rows={};var padding=maxi(1,ceili(float(resolution)/4096.))
 for tile in occupied:
  var x0=maxi(0,floori(float(int(tile)%8)*resolution/8.)-padding);var x1=mini(resolution,ceili(float(int(tile)%8+1)*resolution/8.)+padding)
  var y0=maxi(0,floori(float(int(tile)/8)*resolution/8.)-padding);var y1=mini(resolution,ceili(float(int(tile)/8+1)*resolution/8.)+padding)
  for y in range(y0,y1):
   if not rows.has(y):rows[y]=[]
   rows[y].append(Vector2i(x0,x1))
 for y in rows:
  var intervals:Array=rows[y];intervals.sort_custom(func(a,b):return a.x<b.x);var merged=[]
  for interval in intervals:
   if not merged.is_empty() and interval.x<=merged[-1].y:merged[-1].y=maxi(merged[-1].y,interval.y)
   else:merged.append(interval)
  rows[y]=merged
 return rows
static func _apply_relief(normal:Image,context,settings:Dictionary,resolution:int)->void:
 var heights=_relief_fields(context,settings)
 if heights.is_empty():return
 var rows=_normal_regions(context.occupied,resolution)
 for y in rows:
  for interval in rows[y]:
   for x in range(interval.x,interval.y):
    var uv=(Vector2(x,y)+Vector2(.5,.5))/float(resolution)
    var dx=_relief_height(heights,uv+Vector2(1./4096.,0.))-_relief_height(heights,uv-Vector2(1./4096.,0.));var dy=_relief_height(heights,uv+Vector2(0.,1./4096.))-_relief_height(heights,uv-Vector2(0.,1./4096.))
    if dx==0. and dy==0.:continue
    var n=normal.get_pixel(x,y);var slope=Vector3((n.r*2.-1.)/maxf(.05,n.b*2.-1.)-dx*20.,(n.g*2.-1.)/maxf(.05,n.b*2.-1.)-dy*20.,1.).normalized();normal.set_pixel(x,y,Color(slope.x*.5+.5,slope.y*.5+.5,slope.z*.5+.5))
static func bake(material:ShaderMaterial,item:Dictionary,context=null,resolution:int=4096)->Dictionary:
 var settings:Dictionary=item.get('paint_layers',Context.defaults());var checked=Context.validate(settings,int(item.get('uv_layout_version',1)))
 if not checked.ok:return checked
 var out=_base(material)
 if not P.enabled(settings):return {'ok':true,'material':out,'painted':false}
 if context==null:context=Context.new();context.paint_key=Context.key(item)
 context.prepare_bake(settings)
 var color:Color=_parameter(material,'garment_color',Color.WHITE);var linear=color.srgb_to_linear();var albedo=_image(material,'fabric_albedo',Color.WHITE);var normal=_image(material,'fabric_normal',Color(.5,.5,1.));var rough=_image(material,'fabric_roughness',Color(.65,.65,.65));var scale_=float(_parameter(material,'fabric_uv_scale',24.));var normal_strength=float(_parameter(material,'fabric_normal_strength',.65));var roughness=float(_parameter(material,'garment_roughness',.65));var metal=float(_parameter(material,'garment_metallic',0.))
 for y in albedo.get_height():
  for x in albedo.get_width():var pixel=albedo.get_pixel(x,y).srgb_to_linear();var product=Color(pixel.r*linear.r,pixel.g*linear.g,pixel.b*linear.b).linear_to_srgb();albedo.set_pixel(x,y,product)
 for y in normal.get_height():
  for x in normal.get_width():var pixel=normal.get_pixel(x,y);var v=Vector3((pixel.r*2.-1.)*normal_strength,(pixel.g*2.-1.)*normal_strength,maxf(.05,pixel.b*2.-1.)).normalized();normal.set_pixel(x,y,Color(v.x*.5+.5,v.y*.5+.5,v.z*.5+.5))
 for y in rough.get_height():
  for x in rough.get_width():var value=clampf(roughness*rough.get_pixel(x,y).r/.65,.03,1.);rough.set_pixel(x,y,Color(value,value,value))
 albedo=_repeat(albedo,scale_,resolution);normal=_repeat(normal,scale_,resolution);rough=_repeat(rough,scale_,resolution)
 var metallic=Image.create(resolution,resolution,false,Image.FORMAT_RGBA8);metallic.fill(Color(metal,metal,metal));var emission=Image.create(resolution,resolution,false,Image.FORMAT_RGBA8);emission.fill(Color.BLACK)
 var painted_rects={}
 for tile in context.occupied:
  var low=Vector2i(floori(float(int(tile)%8)*resolution/8.),floori(float(int(tile)/8)*resolution/8.));var high=Vector2i(ceili(float(int(tile)%8+1)*resolution/8.),ceili(float(int(tile)/8+1)*resolution/8.));painted_rects[tile]=Rect2i(low,high-low)
 for tile in painted_rects:
  var rect:Rect2i=painted_rects[tile]
  for y in range(rect.position.y,mini(resolution,rect.end.y)):
   for x in range(rect.position.x,mini(resolution,rect.end.x)):
    var uv=(Vector2(x,y)+Vector2(.5,.5))/float(resolution);var c=context.sample(uv);var relief=context.sample(uv,true)
    if c.a<=.001:continue
    var base=albedo.get_pixel(x,y);albedo.set_pixel(x,y,Color(base.r*(1.-c.a)+c.r,base.g*(1.-c.a)+c.g,base.b*(1.-c.a)+c.b,1.))
    var rough_value=lerpf(rough.get_pixel(x,y).r,relief.g,relief.a);rough.set_pixel(x,y,Color(rough_value,rough_value,rough_value));var metal_value=metal*(1.-relief.a)+relief.b;metallic.set_pixel(x,y,Color(metal_value,metal_value,metal_value))
    # Emission mixes linear radiance, not gamma-encoded RGB; normalize at 8x
    # and encode the texture as sRGB for portable StandardMaterial/glTF use.
    var px=clampi(int(uv.x*4096.),0,4095);var py=clampi(int(uv.y*4096.),0,4095);var tile_id=(py/512)*8+px/512;var glow=Vector3.ZERO
    for i in settings.layers.size():
     var layer:Dictionary=settings.layers[i]
     if not layer.enabled or i>=context.layer_images.size() or not context.layer_images[i].has(tile_id):continue
     var a=float(context.layer_images[i][tile_id].get_pixel(px%512,py%512).a)*float(layer.opacity);var ec=Color(str(layer.get('emission_color','#ffffff')));var intensity=float(layer.get('emission_strength',0.));glow=glow.lerp(Vector3(pow(ec.r,2.2),pow(ec.g,2.2),pow(ec.b,2.2))*intensity/8.,a)
    emission.set_pixel(x,y,Color(glow.x,glow.y,glow.z).linear_to_srgb())
 _apply_relief(normal,context,settings,resolution)
 out.resource_name='Garment_Artwork_4K_PBR';out.albedo_color=Color.WHITE;out.uv1_scale=Vector3.ONE;out.albedo_texture=_texture(albedo);out.normal_enabled=true;out.normal_scale=1.;out.normal_texture=_texture(normal);out.roughness=1.;out.roughness_texture=_texture(rough);out.metallic=1.;out.metallic_texture=_texture(metallic);out.metallic_texture_channel=BaseMaterial3D.TEXTURE_CHANNEL_RED;out.emission_enabled=true;out.emission=Color.WHITE;out.emission_energy_multiplier=8.;out.emission_texture=_texture(emission)
 return {'ok':true,'material':out,'painted':true,'resolution':resolution}
static func portable(root:Node,config:Dictionary)->Dictionary:
 var records={}
 for slot in config.get('clothing',{}).get('slots',{}).values():
  for item in slot.get('items',{}).values():records[str(item.item_uuid)]=item
 var cache={};var contexts={};var converted=0
 for node in root.find_children('*','MeshInstance3D',true,false):
  if not node.has_meta('clothing_item_id'):continue
  var uuid=str(node.get_meta('clothing_item_id'))
  if not records.has(uuid):return {'ok':false,'error':'Export garment has no retained item record: '+uuid}
  var item:Dictionary=records[uuid];var material=node.material_override
  if not material is ShaderMaterial:continue
  var key=uuid+':'+str(material.get_instance_id())
  if not cache.has(key):
   if not contexts.has(uuid):var context=Context.new();context.paint_key=Context.key(item);contexts[uuid]=context
   var result=bake(material,item,contexts[uuid])
   if not result.ok:return result
   cache[key]=result.material
  node.material_override=cache[key];converted+=1
 return {'ok':true,'converted':converted,'unique_materials':cache.size()}
