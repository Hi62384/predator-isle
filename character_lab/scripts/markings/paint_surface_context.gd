extends RefCounted
## Per-character/per-item paint state. Never aliases the skin or another UUID.
var paint_key:String=''
var color_texture:Texture2DArray
var pool_lookup=PackedInt32Array()
var pool_images:Array[Image]=[]
var pool_slots={}
var relief_texture:Texture2DArray
var composite:Array[Image]=[]
var relief:Array[Image]=[]
var pigment_multiply={}
var pigment_add={}
var emission_tiles={}
var layer_images:Array=[]
var dirty_layer_tiles:Dictionary={}
var signature=''
var occupied={}
var tile_updates=0
var face_grid={}
var face_grid_revision=-1
var surface_queries:Dictionary={}
static func key(item:Dictionary)->String:return str(item.get('item_uuid',''))+'@uv'+str(int(item.get('uv_layout_version',1)))
static func defaults()->Dictionary:return {'version':1,'active':0,'mirror':true,'layers':[]}
static func new_layer(kind:String='Drawing',name_:String='Drawing 1')->Dictionary:
 if kind not in ['Drawing','Image']:return {}
 var layer:Dictionary=load('res://character_lab/scripts/markings/paint_layers.gd').new_layer(kind,name_);layer.scar_palette=false;return layer
static func validate_placement(value,layout:int=1)->Dictionary:
 if not value is Dictionary or value.get('surface','')!='garment':return {'ok':false,'error':'Garment image placement needs its own surface identity.'}
 var component=value.get('component_id','');var refs=value.get('refs',[])
 if not component is String or component.is_empty() or component.length()>96 or value.get('uv_layout_version',layout)!=layout:return {'ok':false,'error':'Garment image belongs to another component or UV layout.'}
 if not refs is Array or refs.size()!=3:return {'ok':false,'error':'Invalid garment image anchors.'}
 var retained=[]
 for i in refs:
  if not (i is int or i is float) or not is_finite(float(i)) or float(i)!=float(int(i)) or int(i)<0 or int(i)>10000000:return {'ok':false,'error':'Invalid garment image vertex.'}
  retained.append(int(i))
 var check=value.duplicate(true);check.surface='coarse';check.refs=[0,1,2]
 var result:Dictionary=load('res://character_lab/scripts/markings/paint_layers.gd').validate_placement(check)
 if not result.ok:return result
 result.data.surface='garment';result.data.component_id=component;result.data.uv_layout_version=layout;result.data.refs=retained;result.data.side_clip=0.
 return result
static func validate(value,layout:int=1)->Dictionary:
 if not value is Dictionary or not value.get('layers',[]) is Array:return {'ok':false,'error':'Invalid garment paint stack.'}
 var copy:Dictionary=value.duplicate(true);var placements={}
 if not copy.has('layers'):copy.layers=[]
 for i in copy.get('layers',[]).size():
  var layer=copy.layers[i]
  if not layer is Dictionary or str(layer.get('kind','')) not in ['Drawing','Image'] or layer.has('legacy_pigment'):return {'ok':false,'error':'Clothing supports Drawing and Image layers only, not scars or skin pigments.'}
  layer.scar_palette=false
  if layer.has('placement'):
   var placed=validate_placement(layer.placement,layout)
   if not placed.ok:return placed
   placements[i]=placed.data;layer.erase('placement')
 var result:Dictionary=load('res://character_lab/scripts/markings/paint_layers.gd').validate(copy)
 if not result.ok:return result
 for i in placements:result.data.layers[i].placement=placements[i]
 return result

func initialize()->void:load('res://character_lab/scripts/markings/paint_layers.gd').initialize(self)
func sync(settings:Dictionary)->void:load('res://character_lab/scripts/markings/paint_layers.gd').sync(settings,self)
func bind(material:ShaderMaterial,settings:Dictionary)->void:
 sync(settings);load('res://character_lab/scripts/markings/paint_layers.gd').bind_material(material,settings,self)
func begin(settings:Dictionary)->void:load('res://character_lab/scripts/markings/paint_layers.gd').begin(settings,self)
func commit(settings:Dictionary)->void:load('res://character_lab/scripts/markings/paint_layers.gd').commit(settings,self)
func paint(settings:Dictionary,arrays:Array,point:Vector3,normal:Vector3,brush:Dictionary)->Dictionary:
 return load('res://character_lab/scripts/markings/paint_layers.gd').paint(settings,arrays,point,normal,brush,self)
func mark_dirty(active:int,tiles:Array)->void:load('res://character_lab/scripts/markings/paint_layers.gd').mark_dirty(active,tiles,self)
func rebuild_pool()->void:load('res://character_lab/scripts/markings/paint_layers.gd').rebuild_pool(self)
func prepare_bake(settings:Dictionary)->void:load('res://character_lab/scripts/markings/paint_layers.gd').prepare_bake(settings,self)
func sample(uv:Vector2,relief_:bool=false)->Color:return load('res://character_lab/scripts/markings/paint_layers.gd').sample(uv,relief_,self)
func sample_emission(uv:Vector2)->Color:return load('res://character_lab/scripts/markings/paint_layers.gd').sample_emission(uv,self)
func blend(color:Color,uv:Vector2)->Color:return load('res://character_lab/scripts/markings/paint_layers.gd').blend(color,uv,self)
