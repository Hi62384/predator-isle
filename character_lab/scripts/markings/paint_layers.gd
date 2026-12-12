extends RefCounted
const ScarTissue=preload("res://character_lab/scripts/markings/scar_tissue.gd")
const SCAR_STYLES=["Fibrous","Suture imprint","Smooth healed","Burn scar","Damaged skin"]
## Sparse non-destructive 4K UV layers; only touched 512px tiles are recomposited/uploaded.
const SIZE=512
const GRID=8
const RES=4096
const Frames=preload('res://character_lab/scripts/grooming/groom_guides.gd')
static var color_texture:Texture2DArray
static var pool_lookup=PackedInt32Array()
static var pool_images:Array[Image]=[]
static var pool_slots={}
static var relief_texture:Texture2DArray
static var composite:Array[Image]=[]
static var relief:Array[Image]=[]
static var pigment_multiply={}
static var pigment_add={}
static var emission_tiles={}
static var layer_images:Array=[]
static var dirty_layer_tiles:Dictionary={}
static var signature=''
static var occupied={}
static var tile_updates=0
static var face_grid={}
static var face_grid_revision=-1
const CELL=.05
# Default skin compatibility fields above are retained. Explicit contexts never
# swap them, so a wardrobe refresh cannot steal an in-flight skin/item pool.
static var _skin_state
static func _state(context):
 if context!=null:return context
 if _skin_state==null:_skin_state=load('res://character_lab/scripts/markings/paint_surface_context.gd').new()
 _skin_state.color_texture=color_texture
 _skin_state.pool_lookup=pool_lookup
 _skin_state.pool_images=pool_images
 _skin_state.pool_slots=pool_slots
 _skin_state.relief_texture=relief_texture
 _skin_state.composite=composite
 _skin_state.relief=relief
 _skin_state.pigment_multiply=pigment_multiply
 _skin_state.pigment_add=pigment_add
 _skin_state.emission_tiles=emission_tiles
 _skin_state.layer_images=layer_images
 _skin_state.dirty_layer_tiles=dirty_layer_tiles
 _skin_state.signature=signature
 _skin_state.occupied=occupied
 _skin_state.tile_updates=tile_updates
 _skin_state.face_grid=face_grid
 _skin_state.face_grid_revision=face_grid_revision
 return _skin_state
static func _flush(state,context)->void:
 if context!=null:return
 color_texture=state.color_texture
 pool_lookup=state.pool_lookup
 pool_images=state.pool_images
 pool_slots=state.pool_slots
 relief_texture=state.relief_texture
 composite=state.composite
 relief=state.relief
 pigment_multiply=state.pigment_multiply
 pigment_add=state.pigment_add
 emission_tiles=state.emission_tiles
 layer_images=state.layer_images
 dirty_layer_tiles=state.dirty_layer_tiles
 signature=state.signature
 occupied=state.occupied
 tile_updates=state.tile_updates
 face_grid=state.face_grid
 face_grid_revision=state.face_grid_revision

static func new_layer(kind:String='Drawing',name_:String='Drawing 1')->Dictionary:
 return {'name':name_,'kind':kind,'enabled':true,'opacity':1.,'color':'#ffffff','brush_color':'#a96558' if kind=='Scar' else '#24303b','scar_palette':kind=='Scar','scar_style':'Fibrous','material_version':1,'depth':-.25 if kind=='Scar' else 0.,'metallic':0.,'emission_color':'#ffffff','emission_strength':0.,'roughness':.65,'healing':.5,'texture':.35,'edge':.5,'image':'','scale_x':1.,'scale_y':1.,'image_size':.05,'rotation':0.,'tiles':{}}
const SCAR_PALETTE=['a96558','a64b45','c87670','dca39b','8e5650','e1b6ad']
static func scar_palette_index(color:Color)->int:
 var best=INF;var selected=0
 for i in SCAR_PALETTE.size():
  var c=Color(SCAR_PALETTE[i]);var d=Vector3(c.r-color.r,c.g-color.g,c.b-color.b).length_squared()
  if d<best:best=d;selected=i
 return selected
static func defaults()->Dictionary:return {'version':1,'active':0,'mirror':true,'layers':[]}
static func png_size(bytes:PackedByteArray)->Vector2i:
 if bytes.size()<24 or bytes[0]!=137 or bytes[1]!=80 or bytes[2]!=78 or bytes[3]!=71:return Vector2i.ZERO
 return Vector2i(bytes[16]*16777216+bytes[17]*65536+bytes[18]*256+bytes[19],bytes[20]*16777216+bytes[21]*65536+bytes[22]*256+bytes[23])
static func validate(value)->Dictionary:
 if not value is Dictionary or value.get('version',1)!=1 or not value.get('layers',[]) is Array:return {'ok':false,'error':'Invalid painted layers.'}
 if value.get('layers',[]).size()>8:return {'ok':false,'error':'Maximum eight painted layers.'}
 var active=value.get('active',0)
 if not (active is int or active is float) or not is_finite(float(active)):return {'ok':false,'error':'Invalid active paint layer.'}
 var result=defaults();result.mirror=bool(value.get('mirror',true));result.active=clampi(int(active),0,maxi(0,value.get('layers',[]).size()-1));var total=0
 for layer in value.get('layers',[]):
  if not layer is Dictionary or not layer.get('tiles',{}) is Dictionary or not layer.get('enabled',true) is bool:return {'ok':false,'error':'Invalid painted layer.'}
  var kind=str(layer.get('kind','Tattoo'))
  if not kind in ['Drawing','Image','Tattoo','Scar','Birthmark','Freckles']:return {'ok':false,'error':'Unknown painted layer kind.'}
  var clean=new_layer(kind,str(layer.get('name',kind)).substr(0,40));clean.enabled=layer.get('enabled',true)
  if not layer.get('color','') is String or not Color.html_is_valid(layer.color):return {'ok':false,'error':'Invalid marking color.'}
  clean.color=layer.color
  clean.brush_color=str(layer.get('brush_color','#24303b'))
  if not Color.html_is_valid(clean.brush_color):return {'ok':false,'error':'Invalid brush color.'}
  clean.scar_palette=bool(layer.get('scar_palette',false));clean.scar_legacy_color=str(layer.get('scar_legacy_color','#a96558'))
  if not Color.html_is_valid(clean.scar_legacy_color):return {'ok':false,'error':'Invalid legacy scar color.'}
  if kind=='Scar' and not clean.scar_palette:clean.color=scar_color(Color(clean.color)).to_html(false)
  if kind in ['Tattoo','Birthmark','Freckles']:
   clean.kind='Drawing';clean.legacy_pigment=kind
  elif layer.has('legacy_pigment'):clean.legacy_pigment=str(layer.legacy_pigment)
  if layer.has('text_source'):
   clean.text_source=str(layer.text_source).substr(0,128);clean.text_color=str(layer.get('text_color','#182029'))
   if not Color.html_is_valid(clean.text_color):return {'ok':false,'error':'Invalid text image color.'}
  clean.image=str(layer.get('image',''))
  if clean.image!='':
   var decoded_image=Image.new();var image_bytes=Marshalls.base64_to_raw(clean.image);var image_size=png_size(image_bytes)
   if image_bytes.size()>25165824 or image_size.x<1 or image_size.y<1 or image_size.x>2048 or image_size.y>2048 or decoded_image.load_png_from_buffer(image_bytes)!=OK:return {'ok':false,'error':'Invalid layer image.'}
  for row in [['texture',.35,0.,1.],['edge',.5,0.,1.],['scale_x',1.,.1,4.],['scale_y',1.,.1,4.],['image_size',.05,.001,.25],['rotation',0.,-180.,180.]]:
   var n=layer.get(row[0],row[1])
   if not (n is float or n is int) or not is_finite(float(n)):return {'ok':false,'error':'Invalid layer shape parameter.'}
   clean[row[0]]=clampf(float(n),row[2],row[3])
  clean.scar_style=str(layer.get('scar_style','Fibrous')) if layer.get('scar_style','Fibrous') in SCAR_STYLES else 'Fibrous'
  clean.emission_color=str(layer.get('emission_color','#ffffff'))
  if not Color.html_is_valid(clean.emission_color):return {'ok':false,'error':'Invalid emission color.'}
  for key in ['opacity','depth','roughness','healing','metallic','emission_strength']:
   var number=layer.get(key,clean[key])
   if not (number is float or number is int) or not is_finite(float(number)):return {'ok':false,'error':'Invalid marking property.'}
   clean[key]=clampf(float(number),-1. if key=='depth' else 0.,8. if key=='emission_strength' else 1.)
  if not layer.has('material_version') and kind!='Scar':clean.depth=0.
  for key in layer.tiles:
   if not str(key).is_valid_int() or int(key)<0 or int(key)>=64 or not layer.tiles[key] is String or layer.tiles[key].length()>2000000:return {'ok':false,'error':'Invalid paint tile.'}
   var bytes=Marshalls.base64_to_raw(layer.tiles[key])
   if png_size(bytes)!=Vector2i(SIZE,SIZE):return {'ok':false,'error':'Paint tiles must be 512px PNG images.'}
   var decoded=Image.new()
   if decoded.load_png_from_buffer(bytes)!=OK:return {'ok':false,'error':'Invalid PNG tile payload.'}
   clean.tiles[str(key)]=layer.tiles[key];total+=1
  if layer.has('placement'):
   var placed=validate_placement(layer.placement)
   if not placed.ok:return placed
   clean.placement=placed.data
  result.layers.append(clean)
 if total>512:return {'ok':false,'error':'Maximum 512 sparse painted tiles across all layers.'}
 return {'ok':true,'data':result}
static func enabled(settings:Dictionary)->bool:
 for layer in settings.get('layers',[]):
  if layer.get('enabled',true) and float(layer.get('opacity',1.))>.001 and not layer.get('tiles',{}).is_empty():return true
 return false
static func image_signature(settings:Dictionary)->String:
 var values=[]
 for layer in settings.get('layers',[]):values.append(layer.get('tiles',{}))
 return str(hash(JSON.stringify(values)))
static func initialize(context=null)->void:
 var state=_state(context)
 _initialize(state)
 _flush(state,context)
static func _initialize(state)->void:
 if state.color_texture!=null:return
 state.composite.resize(64);state.relief.resize(64);state.pool_lookup.resize(512);state.pool_lookup.fill(-1)
 state.color_texture=Texture2DArray.new();var blank=Image.create(SIZE,SIZE,false,Image.FORMAT_RGBA8);blank.generate_mipmaps();state.color_texture.create_from_images([blank])
static func rebuild_pool(context=null)->void:
 var state=_state(context)
 _rebuild_pool(state)
 _flush(state,context)
static func _rebuild_pool(state)->void:
 state.pool_images.clear();state.pool_slots.clear();state.pool_lookup.fill(-1);state.occupied={}
 for i in state.layer_images.size():
  for tile in state.layer_images[i]:
   var image:Image=state.layer_images[i][tile];image.generate_mipmaps();var slot=state.pool_images.size();state.pool_images.append(image);state.pool_lookup[i*64+tile]=slot;state.pool_slots[str(i)+':'+str(tile)]=slot;state.occupied[tile]=true
 if state.pool_images.is_empty():
  var blank=Image.create(SIZE,SIZE,false,Image.FORMAT_RGBA8);blank.generate_mipmaps();state.color_texture.create_from_images([blank])
 else:state.color_texture.create_from_images(state.pool_images)
static func sync(settings:Dictionary,context=null)->void:
 var state=_state(context)
 _sync(state,settings)
 _flush(state,context)
static func _sync(state,settings:Dictionary)->void:
 var sig=image_signature(settings)
 if sig==state.signature:return
 _initialize(state);state.layer_images.clear();state.dirty_layer_tiles.clear()
 for layer in settings.get('layers',[]):
  var tiles={}
  for key in layer.get('tiles',{}):
   var image=Image.new();var error=image.load_png_from_buffer(Marshalls.base64_to_raw(layer.tiles[key]));if error!=OK:continue
   image.convert(Image.FORMAT_RGBA8);tiles[int(key)]=image
  state.layer_images.append(tiles)
 _rebuild_pool(state);state.signature=sig
static func prepare_bake(settings:Dictionary,context=null)->void:
 var state=_state(context)
 _prepare_bake(state,settings)
 _flush(state,context)
static func _prepare_bake(state,settings:Dictionary)->void:
 _sync(state,settings)
 for tile in state.occupied:_recompose(state,settings,tile,Rect2i(0,0,SIZE,SIZE))
static func upload(_tile:int)->void:pass
static func recompose(settings:Dictionary,tile:int,rect:Rect2i,context=null)->void:
 var state=_state(context)
 _recompose(state,settings,tile,rect)
 _flush(state,context)
static func _recompose(state,settings:Dictionary,tile:int,rect:Rect2i)->void:
 # Height .5 must remain exact across empty/painted tiles. Byte relief rounded
 # neutral to128/255 and created derivative rims; float also matches live math.
 var relief_format=Image.FORMAT_RGBAH
 if state.composite[tile]==null:
  state.composite[tile]=Image.create(SIZE,SIZE,false,Image.FORMAT_RGBA8);state.relief[tile]=Image.create(SIZE,SIZE,false,relief_format)
  state.relief[tile].fill(Color(.5,0,0,0))
 if state.relief[tile].get_format()!=relief_format:state.relief[tile].convert(relief_format)
 if not state.emission_tiles.has(tile):state.emission_tiles[tile]=Image.create(SIZE,SIZE,false,Image.FORMAT_RGB8)
 if not state.pigment_multiply.has(tile):
  state.pigment_multiply[tile]=Image.create(SIZE,SIZE,false,Image.FORMAT_RGB8);state.pigment_multiply[tile].fill(Color.WHITE)
  state.pigment_add[tile]=Image.create(SIZE,SIZE,false,Image.FORMAT_RGB8)
 state.composite[tile].clear_mipmaps();state.relief[tile].clear_mipmaps()
 for y in range(rect.position.y,rect.end.y):
  for x in range(rect.position.x,rect.end.x):
   var c=Color(0,0,0,0);var h=.5;var rough=0.;var scar=0.;var multiply=Vector3.ONE;var add=Vector3.ZERO;var metal=0.;var glow=Vector3.ZERO
   for i in settings.get('layers',[]).size():
    var layer=settings.layers[i]
    if not layer.enabled or i>=state.layer_images.size() or not state.layer_images[i].has(tile):continue
    var p:Color=state.layer_images[i][tile].get_pixel(x,y);var a=p.a*float(layer.opacity)
    if a<=.001:continue
    var layer_roughness=float(layer.roughness);var ink=Color(str(layer.color));var rgb=Vector3(p.r*ink.r,p.g*ink.g,p.b*ink.b)/maxf(p.a,.001)
    if layer.kind=='Scar':
     var code=p.b/maxf(p.a,.001);var scar_ink=(Color(str(layer.get('scar_legacy_color','#a96558'))) if absf(code-.25)<.03 else Color(SCAR_PALETTE[clampi(roundi(code*7.),0,5)])) if layer.get('scar_palette',false) else Color.WHITE
     rgb=Vector3(ink.r*scar_ink.r,ink.g*scar_ink.g,ink.b*scar_ink.b)
    if layer.kind=='Scar':
     a*=1.-float(layer.healing)*.45;var shape=pow(clampf(a,0.,1.),lerpf(.65,1.8,float(layer.get('edge',.5))));var uv=Vector2((tile%GRID)*SIZE+x,(tile/GRID)*SIZE+y)/float(RES);var packed=Vector3(p.r,p.g,p.b)/maxf(p.a,.001);var phase=atan2(packed.x-.5,packed.y-.5) if layer.get('scar_palette',false) or packed.z<.6 else uv.x*9100.+sin(uv.y*4300.)*2.;var fibers=1.-float(layer.get('texture',.35))*.42*(.5+.35*sin(phase*2.)+.15*sin(phase*5.));var rim=pow(sin(PI*clampf(a,0.,1.)),2.)*(1.-float(layer.healing)*.7);var relief_value=float(layer.depth)*.4*shape*fibers+absf(float(layer.depth))*.23*rim
     if layer.get('scar_style','Fibrous')=='Smooth healed':relief_value=float(layer.depth)*.4*shape
     if layer.get('scar_style','Fibrous')=='Suture imprint':relief_value+=absf(float(layer.depth))*.10*pow(maxf(0.,cos(phase)),12.)*a*(1.-float(layer.healing)*.8)
     var tissue_style=SCAR_STYLES.find(str(layer.get('scar_style','Fibrous')))
     if tissue_style>=3:
      var field=ScarTissue.sample(uv);var detail=float(layer.get('texture',.35));var healing=float(layer.healing)
      relief_value=ScarTissue.height(tissue_style,float(layer.depth),a,healing,detail,field)
      rgb*=ScarTissue.pigment(detail,healing,field);layer_roughness=ScarTissue.roughness(layer_roughness,detail,healing,field)
     h=h*(1.-a)+(.5+relief_value)*a
    if layer.kind!='Scar':h=lerpf(h,.5+float(layer.get('depth',0.))*.4,a)
    rough=lerpf(rough,layer_roughness,a);metal=lerpf(metal,float(layer.get('metallic',0.)),a);scar=a+scar*(1.-a)
    var ec=Color(str(layer.get('emission_color','#ffffff')));glow=glow.lerp(Vector3(ec.r,ec.g,ec.b)*float(layer.get('emission_strength',0.))/8.,a)
    var coverage=p.a*float(layer.opacity);var healing=float(layer.healing);var mult=Vector3.ONE;var plus=Vector3.ZERO
    if layer.kind=='Tattoo' or layer.get('legacy_pigment','')=='Tattoo':coverage*=.95*(1.-healing*.4);mult=Vector3.ONE.lerp(Vector3.ONE*.08+rgb*.92,coverage)
    elif layer.kind=='Scar':coverage*=.5*(1.-healing*.45);mult=Vector3.ONE.lerp(rgb.lerp(Vector3.ONE*.98,healing),coverage);plus=Vector3(.06,.04,.03).lerp(Vector3.ONE*.025,healing)*coverage
    elif layer.kind in ['Image','Drawing'] and not layer.has('legacy_pigment'):mult=Vector3.ONE*(1.-coverage);plus=rgb*coverage
    else:coverage*=.75;mult=Vector3.ONE*(1.-coverage*.8);plus=rgb*coverage*.8
    multiply*=mult;add=add*mult+plus
    var alpha=a+c.a*(1.-a);var old=Vector3(c.r,c.g,c.b);var color=(rgb*a+old*c.a*(1.-a))/maxf(alpha,.0001);c=Color(color.x,color.y,color.z,alpha)
   state.emission_tiles[tile].set_pixel(x,y,Color(glow.x,glow.y,glow.z))
   state.pigment_multiply[tile].set_pixel(x,y,Color(multiply.x,multiply.y,multiply.z));state.pigment_add[tile].set_pixel(x,y,Color(add.x,add.y,add.z))
   state.composite[tile].set_pixel(x,y,Color(c.r*c.a,c.g*c.a,c.b*c.a,c.a));state.relief[tile].set_pixel(x,y,Color(h,rough/maxf(scar,.001),metal,scar))
 upload(tile)
static func apply(material:ShaderMaterial,settings:Dictionary,context=null)->void:
 var state=_state(context)
 _apply(state,material,settings)
 _flush(state,context)
static func _apply(state,material:ShaderMaterial,settings:Dictionary)->void:
 var active=enabled(settings);material.set_shader_parameter('paint_enabled',active)
 if not active:return
 _sync(state,settings);_bind_material(state,material,settings)
static func begin(settings:Dictionary,context=null)->void:
 var state=_state(context)
 _begin(state,settings)
 _flush(state,context)
static func _begin(state,settings:Dictionary)->void:
 _sync(state,settings)
 while state.layer_images.size()<settings.get('layers',[]).size():state.layer_images.append({})
static func commit(settings:Dictionary,context=null)->void:
 var state=_state(context)
 _commit(state,settings)
 _flush(state,context)
static func _commit(state,settings:Dictionary)->void:
 for i in state.layer_images.size():
  if i>=settings.layers.size():break
  var encoded:Dictionary=settings.layers[i].get('tiles',{})
  # Removal/replacement remains non-destructive through the ordinary history
  # snapshot, but unchanged tiles in other layers need no new PNG encoding.
  for key in encoded.keys():
   if not state.layer_images[i].has(int(key)):encoded.erase(key)
  var dirty:Dictionary=state.dirty_layer_tiles.get(i,{})
  for tile in state.layer_images[i]:
   if dirty.has(tile) or not encoded.has(str(tile)):encoded[str(tile)]=Marshalls.raw_to_base64(state.layer_images[i][tile].save_png_to_buffer())
  settings.layers[i].tiles=encoded
 state.dirty_layer_tiles.clear()
 state.signature=image_signature(settings)
static func mark_dirty(active:int,tiles:Array,context=null)->void:
 var state=_state(context)
 _mark_dirty(state,active,tiles)
 _flush(state,context)
static func _mark_dirty(state,active:int,tiles:Array)->void:
 if not state.dirty_layer_tiles.has(active):state.dirty_layer_tiles[active]={}
 for tile in tiles:state.dirty_layer_tiles[active][int(tile)]=true
static func brush_mask(q:Vector2,pattern:String,hardness:float)->float:
 var d=q.length()
 if pattern=='Square':d=maxf(absf(q.x),absf(q.y))
 elif pattern=='Ring':return (1.-smoothstep(.08,.18,absf(d-.72)))*(1.-smoothstep(.95,1.,d))
 elif pattern=='Star':
  var angle=fposmod(atan2(q.y,q.x)+PI*.5,TAU);var sector=int(angle/(PI/5.));var a=Vector2(cos(sector*PI/5.),sin(sector*PI/5.))*(1. if sector%2==0 else .42);var b=Vector2(cos((sector+1)*PI/5.),sin((sector+1)*PI/5.))*(.42 if sector%2==0 else 1.);var direction=Vector2(cos(angle),sin(angle));var border=absf(a.cross(b-a)/maxf(.000001,absf(direction.cross(b-a))));return 1.-smoothstep(border-.02,border+.02,d)
 elif pattern=='Line':d=maxf(absf(q.x),absf(q.y)*5.)
 return 1.-smoothstep(clampf(hardness,0.,.999),1.,d)
static func prepare_surface(arrays:Array,revision:int,context=null)->void:
 var state=_state(context)
 _prepare_surface(state,arrays,revision)
 _flush(state,context)
static func _prepare_surface(state,arrays:Array,revision:int)->void:
 revision=hash([revision,arrays[Mesh.ARRAY_VERTEX].size(),arrays[Mesh.ARRAY_INDEX].size()])
 if state.face_grid_revision==revision:return
 if state.surface_queries.has(revision):state.face_grid=state.surface_queries[revision];state.face_grid_revision=revision;return
 state.face_grid={};state.face_grid_revision=revision
 var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var indices:PackedInt32Array=arrays[Mesh.ARRAY_INDEX]
 for face in range(0,indices.size(),3):
  var a=vertices[indices[face]];var b=vertices[indices[face+1]];var c=vertices[indices[face+2]]
  var low=Vector3i((a.min(b).min(c)/CELL).floor());var high=Vector3i((a.max(b).max(c)/CELL).floor())
  for x in range(low.x,high.x+1):
   for y in range(low.y,high.y+1):
    for z in range(low.z,high.z+1):
     var cell=Vector3i(x,y,z)
     if not state.face_grid.has(cell):state.face_grid[cell]=[]
     state.face_grid[cell].append(face)
 if state.surface_queries.size()>=32:state.surface_queries.erase(state.surface_queries.keys()[0])
 state.surface_queries[revision]=state.face_grid
static func brush_faces(low:Vector3,high:Vector3,context=null)->Array:
 var state=_state(context)
 var result=_brush_faces(state,low,high)
 _flush(state,context)
 return result
static func _brush_faces(state,low:Vector3,high:Vector3)->Array:
 var a=Vector3i((low/CELL).floor());var b=Vector3i((high/CELL).floor());var selected={}
 for x in range(a.x,b.x+1):
  for y in range(a.y,b.y+1):
   for z in range(a.z,b.z+1):
    for face in state.face_grid.get(Vector3i(x,y,z),[]):selected[face]=true
 return selected.keys()
static func brush_support(normal:Vector3,brush:Dictionary)->Dictionary:
 # Candidate bounds must enclose the rotated footprint AND its projection depth.
 # Clipping remains per pixel; broader candidates never extend painted coverage.
 var radius=float(brush.get('radius',.015));var frame=Frames.frame(normal);var angle=deg_to_rad(float(brush.get('rotation',0.)))
 var axis_x:Vector3=frame.x*cos(angle)-frame.y*sin(angle);var axis_y:Vector3=frame.x*sin(angle)+frame.y*cos(angle)
 var half_x=radius;var half_y=radius;var rectangular=brush.get('pattern','Circle') in ['Square','Line']
 if brush.get('pattern','Circle')=='Line':half_y*=.2
 if brush.get('image') is Image:
  half_x*=float(brush.get('scale_x',1.));half_y*=float(brush.get('scale_y',1.))*float(brush.image.get_height())/brush.image.get_width();rectangular=true
 var depth=maxf(half_x,half_y)*1.25;var bounds=Vector3.ZERO
 for axis in 3:
  bounds[axis]=(absf(axis_x[axis])*half_x+absf(axis_y[axis])*half_y if rectangular else sqrt(pow(axis_x[axis]*half_x,2)+pow(axis_y[axis]*half_y,2)))+absf(normal[axis])*depth
 return {'bounds':bounds,'depth':depth}
static func paint(settings:Dictionary,arrays:Array,point:Vector3,normal:Vector3,brush:Dictionary,context=null)->Dictionary:
 var state=_state(context)
 var result=_paint(state,settings,arrays,point,normal,brush)
 _flush(state,context)
 return result
static func _paint(state,settings:Dictionary,arrays:Array,point:Vector3,normal:Vector3,brush:Dictionary)->Dictionary:
 _initialize(state);var active=int(settings.active)
 if active>=state.layer_images.size():return {'pixels':0,'tiles':0}
 var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL];var uv:PackedVector2Array=arrays[Mesh.ARRAY_TEX_UV];var indices:PackedInt32Array=arrays[Mesh.ARRAY_INDEX]
 var radius=float(brush.get('radius',.015));var basis=Frames.frame(normal);var angle=deg_to_rad(float(brush.get('rotation',0.)));var touched={};var pixels=0;var previous:Vector3=brush.get('previous_point',point);var segment=point-previous;var segment_length=segment.length_squared();var path:Array=brush.get('path',[previous,point])
 _prepare_surface(state,arrays,int(brush.geometry_revision) if brush.has('geometry_revision') else hash(vertices))
 var support=brush_support(normal,brush);var extent:Vector3=support.bounds
 var brush_low=point.min(previous)-extent;var brush_high=point.max(previous)+extent
 for p in path:brush_low=brush_low.min(p-extent);brush_high=brush_high.max(p+extent)
 for face in _brush_faces(state,brush_low,brush_high):
  var a=indices[face];var b=indices[face+1];var c=indices[face+2]
  if (normals[a]+normals[b]+normals[c]).dot(normal)<-.15:continue
  var low=vertices[a].min(vertices[b]).min(vertices[c]);var high=vertices[a].max(vertices[b]).max(vertices[c])
  if low.x>brush_high.x or low.y>brush_high.y or low.z>brush_high.z or high.x<brush_low.x or high.y<brush_low.y or high.z<brush_low.z:continue
  var ua=uv[a]*RES;var ub=uv[b]*RES;var uc=uv[c]*RES;var denom=(ub.y-uc.y)*(ua.x-uc.x)+(uc.x-ub.x)*(ua.y-uc.y)
  if absf(denom)<.00001:continue
  var min_=ua.min(ub).min(uc).floor()-Vector2(2,2);var max_=ua.max(ub).max(uc).ceil()+Vector2(2,2)
  for y in range(maxi(0,int(min_.y)),mini(RES,int(max_.y)+1)):
   for x in range(maxi(0,int(min_.x)),mini(RES,int(max_.x)+1)):
    var px=x+.5;var py=y+.5;var wa=((ub.y-uc.y)*(px-uc.x)+(uc.x-ub.x)*(py-uc.y))/denom;var wb=((uc.y-ua.y)*(px-uc.x)+(ua.x-uc.x)*(py-uc.y))/denom;var wc=1.-wa-wb
    var edge_distance=minf(wa*absf(denom)/maxf(.0001,ub.distance_to(uc)),minf(wb*absf(denom)/maxf(.0001,uc.distance_to(ua)),wc*absf(denom)/maxf(.0001,ua.distance_to(ub))))
    if edge_distance< -.8:continue
    wa=maxf(wa,0.);wb=maxf(wb,0.);wc=maxf(wc,0.);var weight_sum=wa+wb+wc;wa/=weight_sum;wb/=weight_sum;wc/=weight_sum
    var p=vertices[a]*wa+vertices[b]*wb+vertices[c]*wc;var center=previous+segment*clampf((p-previous).dot(segment)/maxf(segment_length,.0000001),0.,1.);var best_distance=INF;var path_distance=0.;var closest_path_distance=0.
    for segment_index in range(1,path.size()):
     var pa:Vector3=path[segment_index-1];var pb:Vector3=path[segment_index];var line=pb-pa;var candidate=pa+line*clampf((p-pa).dot(line)/maxf(line.length_squared(),.0000001),0.,1.);var distance_=p.distance_squared_to(candidate)
     if distance_<best_distance:best_distance=distance_;center=candidate;closest_path_distance=path_distance+candidate.distance_to(pa)
     path_distance+=line.length()
    if brush.get('mirror',false) and p.x*(-1. if point.x<0. or (absf(point.x)<.000001 and brush.get('mirrored',false)) else 1.)<0.:continue
    if not brush.get('mirror',false) and p.x*float(brush.get('side_clip',0.))<0.:continue
    var local=basis.inverse()*(p-center)
    if absf(local.z)>float(support.depth):continue
    var q=Vector2(local.x,local.y).rotated(angle)/radius;var alpha=brush_mask(q,str(brush.get('pattern','Circle')),float(brush.get('hardness',.5)))*float(brush.get('strength',1.))
    if settings.layers[active].kind=='Freckles':
     var cell=Vector2i(x/4,y/4);var value=posmod(cell.x*928371+cell.y*19349663,100)
     if value>12:continue
    var pigment:Color=brush.get('color',Color.WHITE)
    if brush.get('scar',false):
     var along=float(brush.get('stroke_distance',0.))+closest_path_distance;var phase=along*1200.;var irregular=1.+.055*sin(phase*.37)+.025*sin(phase*1.71);var taper=lerpf(.32,1.,smoothstep(0.,radius*1.8,along));alpha=brush_mask(q*irregular/taper,'Circle',minf(float(brush.get('hardness',.15)),.35))*float(brush.get('strength',1.));pigment=Color(.5+.5*sin(phase),.5+.5*cos(phase),float(scar_palette_index(brush.get('color',Color('a96558'))))/7. if brush.get('scar_palette',false) else .25,1.)
    if brush.get('image') is Image:
     q/=Vector2(float(brush.get('scale_x',1.)),float(brush.get('scale_y',1.)))
     if brush.get('mirrored',false):q.x=-q.x
     var stamp:Image=brush.image;q.y*=float(stamp.get_width())/stamp.get_height()
     if absf(q.x)>1. or absf(q.y)>1.:continue
     var st=Vector2(q.x*.5+.5,.5-q.y*.5);pigment=stamp.get_pixel(clampi(int(st.x*stamp.get_width()),0,stamp.get_width()-1),clampi(int(st.y*stamp.get_height()),0,stamp.get_height()-1));alpha=float(brush.get('strength',1.))*pigment.a
    if not is_finite(alpha) or alpha<=.001:continue
    alpha=clampf(alpha,0.,1.)
    var tile=(y/SIZE)*GRID+x/SIZE;var tx=x%SIZE;var ty=y%SIZE
    if not state.layer_images[active].has(tile):state.layer_images[active][tile]=Image.create(SIZE,SIZE,false,Image.FORMAT_RGBA8)
    var image:Image=state.layer_images[active][tile];var old=image.get_pixel(tx,ty)
    var color=old*(1.-alpha)
    if not bool(brush.get('erase',false)):color+=Color(pigment.r*alpha,pigment.g*alpha,pigment.b*alpha,alpha)
    image.set_pixel(tx,ty,color);pixels+=1
    if not touched.has(tile):touched[tile]=Rect2i(tx,ty,1,1)
    else:touched[tile]=touched[tile].merge(Rect2i(tx,ty,1,1))
 if bool(brush.get('defer_upload',false)):return {'pixels':pixels,'tiles':touched.size(),'touched':touched.keys(),'active':active}
 _upload_touched(state,active,touched.keys())
 return {'pixels':pixels,'tiles':touched.size()}
static func upload_touched(active:int,touched:Array,context=null)->void:
 var state=_state(context)
 _upload_touched(state,active,touched)
 _flush(state,context)
static func _upload_touched(state,active:int,touched:Array)->void:
 _mark_dirty(state,active,touched)
 var rebuild=false
 for tile in touched:
  if not state.pool_slots.has(str(active)+':'+str(tile)):rebuild=true
 if rebuild:_rebuild_pool(state)
 else:
  for tile in touched:
   var image:Image=state.layer_images[active][tile];image.generate_mipmaps();state.color_texture.update_layer(image,state.pool_slots[str(active)+':'+str(tile)])
 state.tile_updates+=touched.size()

static func bind_material(material:ShaderMaterial,settings:Dictionary,context=null)->void:
 var state=_state(context)
 _bind_material(state,material,settings)
 _flush(state,context)
static func has_relief(settings:Dictionary)->bool:
 for layer in settings.get('layers',[]):
  if absf(float(layer.get('depth',0.)))>.0001 and layer.get('enabled',true) and float(layer.get('opacity',1.))>.001:return true
 return false
static func _bind_material(state,material:ShaderMaterial,settings:Dictionary)->void:
 material.set_shader_parameter('paint_enabled',not state.occupied.is_empty());material.set_shader_parameter('paint_pool',state.color_texture);material.set_shader_parameter('paint_lookup',state.pool_lookup)
 material.set_shader_parameter('paint_has_scar',has_relief(settings))
 var colors=PackedVector3Array();var properties=PackedVector4Array()
 for i in 8:
  if i<settings.get('layers',[]).size():
   var layer=settings.layers[i];var c=Color(layer.color);colors.append(Vector3(c.r,c.g,c.b));properties.append(Vector4(float(layer.opacity) if layer.enabled else 0.,float(layer.get('depth',0.)),float(layer.roughness),float(layer.healing) if layer.kind=='Scar' else -1.))
  else:colors.append(Vector3.ZERO);properties.append(Vector4(0,0,0,-1))
 var metals=PackedFloat32Array();var emissions=PackedVector4Array()
 for i in 8:
  var layer=settings.layers[i] if i<settings.layers.size() else {};var ec=Color(str(layer.get('emission_color','#ffffff')));metals.append(float(layer.get('metallic',0.)));emissions.append(Vector4(ec.r,ec.g,ec.b,float(layer.get('emission_strength',0.))))
 material.set_shader_parameter('paint_metals',metals);material.set_shader_parameter('paint_emissions',emissions)
 material.set_shader_parameter('paint_colors',colors);material.set_shader_parameter('paint_properties',properties)
 var kinds=PackedInt32Array();var ages=PackedFloat32Array()
 for i in 8:
  kinds.append(kind_index(settings.layers[i]) if i<settings.layers.size() else 0);ages.append(float(settings.layers[i].healing) if i<settings.layers.size() else 0.)
 material.set_shader_parameter('paint_kinds',kinds);material.set_shader_parameter('paint_ages',ages)
 var scar_details=PackedVector2Array()
 for i in 8:scar_details.append(Vector2(float(settings.layers[i].get('texture',.35)),float(settings.layers[i].get('edge',.5))) if i<settings.layers.size() else Vector2.ZERO)
 material.set_shader_parameter('paint_scar_detail',scar_details)
 var styles=PackedInt32Array()
 for i in 8:styles.append(SCAR_STYLES.find(str(settings.layers[i].get('scar_style','Fibrous'))) if i<settings.layers.size() else 0)
 material.set_shader_parameter('paint_scar_styles',styles)
 var uses_tissue=false
 for style in styles:uses_tissue=uses_tissue or style>=3
 material.set_shader_parameter('paint_scar_tissue',ScarTissue.texture() if uses_tissue else null)
 var palette_modes=PackedInt32Array()
 for i in 8:palette_modes.append(1 if i<settings.layers.size() and settings.layers[i].get('scar_palette',false) else 0)
 material.set_shader_parameter('paint_scar_palette',palette_modes)
 var legacy_inks=PackedVector3Array()
 for i in 8:
  var c=Color(str(settings.layers[i].get('scar_legacy_color','#a96558'))) if i<settings.layers.size() else Color.WHITE;legacy_inks.append(Vector3(c.r,c.g,c.b))
 material.set_shader_parameter('paint_scar_legacy_color',legacy_inks)
static func sample(uv:Vector2,scar:bool=false,context=null)->Color:
 var state=_state(context)
 var result=_sample(state,uv,scar)
 _flush(state,context)
 return result
static func _sample(state,uv:Vector2,scar:bool=false)->Color:
 var x=clampi(int(uv.x*RES),0,RES-1);var y=clampi(int(uv.y*RES),0,RES-1);var tile=(y/SIZE)*GRID+x/SIZE
 if not state.occupied.has(tile):return Color(.5,.65,0,0) if scar else Color(0,0,0,0)
 return (state.relief[tile] if scar else state.composite[tile]).get_pixel(x%SIZE,y%SIZE)
static func sample_emission(uv:Vector2,context=null)->Color:
 var state=_state(context)
 var result=_sample_emission(state,uv)
 _flush(state,context)
 return result
static func _sample_emission(state,uv:Vector2)->Color:
 var x=clampi(int(uv.x*RES),0,RES-1);var y=clampi(int(uv.y*RES),0,RES-1);var tile=(y/SIZE)*GRID+x/SIZE
 return state.emission_tiles[tile].get_pixel(x%SIZE,y%SIZE) if state.occupied.has(tile) and state.emission_tiles.has(tile) else Color.BLACK
static func blend(color:Color,uv:Vector2,context=null)->Color:
 var state=_state(context)
 var result=_blend(state,color,uv)
 _flush(state,context)
 return result
static func _blend(state,color:Color,uv:Vector2)->Color:
 var multiply=Vector3.ZERO;var add=Vector3.ZERO
 for offset in [Vector2(-.25,-.25),Vector2(.25,-.25),Vector2(-.25,.25),Vector2(.25,.25)]:
  var point=uv+offset/2048.;var x=clampi(int(point.x*RES),0,RES-1);var y=clampi(int(point.y*RES),0,RES-1);var tile=(y/SIZE)*GRID+x/SIZE
  if not state.occupied.has(tile) or not state.pigment_multiply.has(tile):multiply+=Vector3.ONE*.25;continue
  var m:Color=state.pigment_multiply[tile].get_pixel(x%SIZE,y%SIZE);var a:Color=state.pigment_add[tile].get_pixel(x%SIZE,y%SIZE);multiply+=Vector3(m.r,m.g,m.b)*.25;add+=Vector3(a.r,a.g,a.b)*.25
 var result=Vector3(color.r,color.g,color.b)*multiply+add
 return Color(result.x,result.y,result.z,color.a)

static func validate_placement(value)->Dictionary:
 if not value is Dictionary or value.get('version',1)!=1:return {'ok':false,'error':'Invalid design placement.'}
 var refs=value.get('refs',[]);var weights=value.get('weights',[])
 if not refs is Array or not weights is Array or refs.size()!=3 or weights.size()!=3:return {'ok':false,'error':'Invalid placement anchor.'}
 var clean={'side_clip':clampf(float(value.get('side_clip',0.)),-1.,1.),'version':1,'mirror':bool(value.get('mirror',false)),'refs':[],'weights':[],'pattern':str(value.get('pattern','Circle')),'image':str(value.get('image',''))}
 if not clean.pattern in ['Circle','Square','Ring','Star','Line']:return {'ok':false,'error':'Invalid placement pattern.'}
 if value.has('surface'):
  if not value.surface in ['coarse','dense']:return {'ok':false,'error':'Invalid placement surface.'}
  clean.surface=value.surface
 var vertex_limit=59384 if value.get('surface','coarse')=='dense' else 15804
 var sum_=0.
 for i in 3:
  if not (refs[i] is int or refs[i] is float) or not is_finite(float(refs[i])) or int(refs[i])<0 or int(refs[i])>=vertex_limit:return {'ok':false,'error':'Invalid placement vertex.'}
  if not (weights[i] is int or weights[i] is float) or not is_finite(float(weights[i])) or float(weights[i])<-.001 or float(weights[i])>1.001:return {'ok':false,'error':'Invalid placement weight.'}
  clean.refs.append(int(refs[i]));clean.weights.append(clampf(float(weights[i]),0.,1.));sum_+=clean.weights[i]
 if absf(sum_-1.)>.01:return {'ok':false,'error':'Placement weights must sum to one.'}
 for i in 3:clean.weights[i]/=sum_
 for row in [['radius',.015,.001,.25],['original_radius',.015,.001,.25],['rotation',0.,-180.,180.],['hardness',.5,0.,.95],['strength',1.,.05,1.],['scale_x',1.,.1,4.],['scale_y',1.,.1,4.]]:
  var number=value.get(row[0],row[1])
  if not (number is int or number is float) or not is_finite(float(number)):return {'ok':false,'error':'Invalid placement parameter.'}
  clean[row[0]]=clampf(float(number),row[2],row[3])
 if clean.image!='':
  if clean.image.length()>33554432:return {'ok':false,'error':'Placement image too large.'}
  var bytes=Marshalls.base64_to_raw(clean.image);var size_=png_size(bytes)
  if size_.x<1 or size_.y<1 or size_.x>2048 or size_.y>2048:return {'ok':false,'error':'Invalid placement image dimensions.'}
  var decoded=Image.new()
  if decoded.load_png_from_buffer(bytes)!=OK:return {'ok':false,'error':'Invalid placement PNG.'}
 return {'ok':true,'data':clean}
static func anchor(arrays:Array,hit:Dictionary)->Dictionary:
 var indices:PackedInt32Array=arrays[Mesh.ARRAY_INDEX];var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var face=int(hit.face_index);var refs=[int(indices[face*3]),int(indices[face*3+1]),int(indices[face*3+2])]
 var a=vertices[refs[0]];var v0=vertices[refs[1]]-a;var v1=vertices[refs[2]]-a;var v2=hit.position-a;var denominator=v0.dot(v0)*v1.dot(v1)-v0.dot(v1)*v0.dot(v1)
 var b=(v1.dot(v1)*v2.dot(v0)-v0.dot(v1)*v2.dot(v1))/denominator;var c=(v0.dot(v0)*v2.dot(v1)-v0.dot(v1)*v2.dot(v0))/denominator
 return {'refs':refs,'weights':[1.-b-c,b,c]}
static func placement(arrays:Array,hit:Dictionary,brush:Dictionary)->Dictionary:
 var result=anchor(arrays,hit);result.version=1
 for key in ['radius','rotation','hardness','strength','pattern']:result[key]=brush[key]
 for key in ['scale_x','scale_y','mirror']:result[key]=brush.get(key,false if key=='mirror' else 1.)
 result.side_clip=float(brush.get('side_clip',0.))
 result.original_radius=result.radius;result.image=Marshalls.raw_to_base64(brush.image.save_png_to_buffer()) if brush.get('image') is Image else ''
 return result
static func placement_hit(arrays:Array,placed:Dictionary)->Dictionary:
 var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL];var p=Vector3.ZERO;var n=Vector3.ZERO
 for i in 3:p+=vertices[int(placed.refs[i])]*float(placed.weights[i]);n+=normals[int(placed.refs[i])]*float(placed.weights[i])
 return {'position':p,'normal':n.normalized()}
static func redraw_placement(settings:Dictionary,arrays:Array,context=null)->Dictionary:
 var state=_state(context)
 var result=_redraw_placement(state,settings,arrays)
 _flush(state,context)
 return result
static func _redraw_placement(state,settings:Dictionary,arrays:Array)->Dictionary:
 var active=int(settings.active);var placed=settings.layers[active].placement;var hit=placement_hit(arrays,placed);var brush={}
 for key in ['radius','rotation','hardness','strength','pattern']:brush[key]=placed[key]
 for key in ['scale_x','scale_y','mirror']:brush[key]=placed.get(key,false if key=='mirror' else 1.)
 brush.side_clip=float(placed.get('side_clip',0.))
 if str(placed.get('image',''))!='':
  var image=Image.new();image.load_png_from_buffer(Marshalls.base64_to_raw(placed.image));image.convert(Image.FORMAT_RGBA8);brush.image=image
 _begin(state,settings);state.layer_images[active]={};_rebuild_pool(state);var result=_paint(state,settings,arrays,hit.position,hit.normal,brush);_commit(state,settings);return result

static func scar_color(c:Color)->Color:
 # Restrict new/loaded scar tint to red, pink and muted healed reddish tones.
 var hue=c.h if c.h<.5 else c.h-1.
 return Color.from_hsv(fposmod(clampf(hue,-.025,.045),1.),clampf(c.s,.12,.75),clampf(c.v,.25,.95))
static func kind_index(layer:Dictionary)->int:
 if layer.kind=='Scar':return 1
 if layer.kind=='Image':return 4
 if layer.kind=='Drawing' and not layer.has('legacy_pigment'):return 5
 return {'Tattoo':0,'Birthmark':2,'Freckles':3}.get(layer.get('legacy_pigment',layer.kind),0)
