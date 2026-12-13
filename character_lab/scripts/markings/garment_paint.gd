extends Node
## Garment-only adapter for the existing 4K sparse Drawing/Image raster.
## Manager owns the canonical context. Mesh revisions invalidate queries, not art.
const P=preload('res://character_lab/scripts/markings/paint_layers.gd')
const Context=preload('res://character_lab/scripts/markings/paint_surface_context.gd')
var descriptor={}
var item={}
var context
var contexts={}
var queries={}
var transformed={}
var stroke_active=false
var stroke_revision=0
var stroke_layer=-1
var stroke_epoch=0
var replacing=false
var gpu
func context_for(record:Dictionary):
 var key=Context.key(record)
 if not contexts.has(key):var state=Context.new();state.paint_key=key;contexts[key]=state
 return contexts[key]
func bind_target(target:Dictionary,record:Dictionary)->Dictionary:
 if stroke_active:return {'ok':false,'error':'Finish the current garment stroke before changing target.'}
 if str(record.get('item_uuid','')).is_empty() or int(record.get('uv_layout_version',0))<1:return {'ok':false,'error':'Garment identity or UV layout is missing.'}
 if str(target.get('paint_key',Context.key(record)))!=Context.key(record):return {'ok':false,'error':'Garment context identity does not match the selected item.'}
 var seen={}
 for component in target.get('components',[]):
  var id=str(component.get('component_id',''));var a:Array=component.get('arrays',[]);var transform:Transform3D=component.get('transform',Transform3D.IDENTITY)
  if id.is_empty() or seen.has(id) or a.size()!=Mesh.ARRAY_MAX or a[Mesh.ARRAY_VERTEX]==null or a[Mesh.ARRAY_TEX_UV]==null or a[Mesh.ARRAY_INDEX]==null or a[Mesh.ARRAY_TEX_UV].size()!=a[Mesh.ARRAY_VERTEX].size() or absf(transform.basis.determinant())<1.e-12:return {'ok':false,'error':'Garment has invalid component topology, UVs or transform.'}
  seen[id]=true
 var next_context=target.get('paint_context')
 if next_context==null:next_context=context_for(record)
 elif next_context.paint_key!=Context.key(record):return {'ok':false,'error':'Canonical paint context belongs to another item.'}
 descriptor=target;item=record;context=next_context
 contexts[Context.key(record)]=context;queries={};transformed={};context.sync(settings());bind_materials();return {'ok':true}
func settings()->Dictionary:return item.get('paint_layers',{})
func materials()->Array:
 var out=[];var seen={}
 for component in descriptor.get('components',[]):
  var list:Array=component.get('materials',[component.get('material')])
  for material in list:
   if material is ShaderMaterial and not seen.has(material.get_instance_id()):seen[material.get_instance_id()]=true;out.append(material)
 return out
func bind_materials()->void:
 if context==null:return
 for component in descriptor.get('components',[]):
  var transform:Transform3D=component.get('transform',Transform3D.IDENTITY)
  for material in component.get('materials',[component.get('material')]):
   if not material is ShaderMaterial:continue
   context.bind(material,settings());material.set_shader_parameter('paint_mesh_to_character',transform);material.set_shader_parameter('paint_normal_to_character',transform.basis.inverse().transposed())
   if stroke_active and gpu!=null:gpu.bind(material,stroke_layer)
func revision()->int:
 var values=[Context.key(item)]
 for component in descriptor.get('components',[]):values.append([component.component_id,component.get('mesh_revision',0),component.get('transform',Transform3D.IDENTITY)])
 return hash(values)
func _component(id:String)->Dictionary:
 for component in descriptor.get('components',[]):
  if str(component.component_id)==id:return component
 return {}
func _arrays(component:Dictionary)->Array:
 var key=hash([get_instance_id(),Context.key(item),component.component_id,component.get('mesh_revision',0),component.get('transform',Transform3D.IDENTITY)])
 if transformed.has(key):return transformed[key]
 var a:Array=component.arrays.duplicate();var transform:Transform3D=component.get('transform',Transform3D.IDENTITY)
 if transform!=Transform3D.IDENTITY:
  var vertices:PackedVector3Array=a[Mesh.ARRAY_VERTEX].duplicate();var normals:PackedVector3Array=a[Mesh.ARRAY_NORMAL].duplicate();var n=transform.basis.inverse().transposed()
  for i in vertices.size():vertices[i]=transform*vertices[i];normals[i]=(n*normals[i]).normalized()
  a[Mesh.ARRAY_VERTEX]=vertices;a[Mesh.ARRAY_NORMAL]=normals
 if transformed.size()>32:transformed.clear()
 transformed[key]=a;return a
func pick(origin:Vector3,direction:Vector3)->Dictionary:
 var best={};var distance_=INF
 for component in descriptor.get('components',[]):
  if component.get('node') is MeshInstance3D and not component.node.visible:continue
  var key=hash([get_instance_id(),Context.key(item),component.component_id,component.get('mesh_revision',0),component.get('transform',Transform3D.IDENTITY)])
  if not queries.has(key):
   if queries.size()>32:queries.clear()
   queries[key]=load('res://character_lab/scripts/surface_query.gd').for_arrays(_arrays(component),key)
  var hit:Dictionary=queries[key].intersect_ray(origin,direction)
  if hit.is_empty():continue
  var d=origin.distance_squared_to(hit.position)
  if d>=distance_:continue
  var arrays=_arrays(component);var anchor=P.anchor(arrays,hit);var normal=Vector3.ZERO
  for i in 3:normal+=arrays[Mesh.ARRAY_NORMAL][anchor.refs[i]]*anchor.weights[i]
  hit.normal=normal.normalized();hit.component_id=component.component_id;hit.refs=anchor.refs;hit.weights=anchor.weights;hit.geometry_revision=revision();best=hit;distance_=d
 return best
func begin_stroke(replace_layer:bool=false,use_gpu:bool=true)->Dictionary:
 if stroke_active:return {'ok':false,'error':'A garment stroke is already active.'}
 if context==null or settings().get('layers',[]).is_empty():return {'ok':false,'error':'Choose a Drawing or Image layer first.'}
 stroke_layer=int(settings().active)
 if stroke_layer<0 or stroke_layer>=settings().layers.size() or settings().layers[stroke_layer].kind not in ['Drawing','Image']:return {'ok':false,'error':'Garments support Drawing and Image layers only.'}
 context.begin(settings());stroke_active=true;stroke_revision=revision();stroke_epoch+=1;replacing=replace_layer
 if use_gpu and is_inside_tree():
  gpu=load('res://character_lab/scripts/markings/gpu_paint_tiles.gd').new();gpu.paint_context=context;gpu.initial_images={} if replace_layer else context.layer_images[stroke_layer];gpu.replace_layer=replace_layer;add_child(gpu)
  var epoch=stroke_epoch;gpu.tiles_ready.connect(func():
   if stroke_active and epoch==stroke_epoch:bind_materials())
 else:
  if replace_layer:context.layer_images[stroke_layer]={};context.rebuild_pool()
 bind_materials();return {'ok':true}
func stamp(hit:Dictionary,brush:Dictionary)->Dictionary:
 if not stroke_active:return {'ok':false,'error':'No active garment stroke.'}
 if stroke_revision!=revision() or int(hit.get('geometry_revision',stroke_revision))!=stroke_revision:return {'ok':false,'error':'The garment was refitted. Finish this segment and pick the new surface.','stale_geometry':true}
 if hit.is_empty():return {'ok':true,'pixels':0,'tiles':0}
 var b=brush.duplicate();b.scar=false;b.scar_palette=false;b.side_clip=0.;var centers=[{'point':hit.position,'normal':hit.normal,'brush':b}]
 if bool(brush.get('mirror',settings().get('mirror',true))):
  b.mirror=true;var mirror=b.duplicate();mirror.mirrored=true
  if mirror.has('previous_point'):mirror.previous_point=Vector3(-mirror.previous_point.x,mirror.previous_point.y,mirror.previous_point.z)
  if mirror.has('path'):
   var path=[]
   for p in mirror.path:path.append(Vector3(-p.x,p.y,p.z))
   mirror.path=path
  centers.append({'point':Vector3(-hit.position.x,hit.position.y,hit.position.z),'normal':Vector3(-hit.normal.x,hit.normal.y,hit.normal.z),'brush':mirror})
 else:b.mirror=false
 var pixels=0;var tile_count=0
 for center in centers:
  for component in descriptor.get('components',[]):
   var arrays=_arrays(component);var local:Dictionary=center.brush.duplicate();local.geometry_revision=hash([stroke_revision,component.component_id]);var result:Dictionary
   if gpu!=null:result=gpu.stamp(arrays,center.point,center.normal,local)
   else:result=context.paint(settings(),arrays,center.point,center.normal,local)
   pixels+=int(result.get('pixels',0));tile_count+=result.tiles.size() if result.get('tiles') is Array else int(result.get('tiles',0))
 if gpu==null:bind_materials()
 return {'ok':true,'pixels':pixels,'tiles':tile_count}
func finish_stroke_now()->Dictionary:
 if not stroke_active:return {'ok':true}
 if gpu!=null:
  var result:Dictionary=gpu.finish_now()
  if not result.ok:return result
  if replacing:context.layer_images[stroke_layer]={}
  for tile in result.images:context.layer_images[stroke_layer][int(tile)]=result.images[tile]
  context.mark_dirty(stroke_layer,result.images.keys());context.rebuild_pool()
 context.commit(settings());stroke_active=false;stroke_epoch+=1
 if gpu!=null:
  for material in materials():gpu.clear_binding(material)
  gpu.queue_free();gpu=null
 bind_materials();return {'ok':true}
func finish_stroke()->Dictionary:
 if gpu!=null and stroke_active:
  await RenderingServer.frame_post_draw
  await RenderingServer.frame_post_draw
 return finish_stroke_now()
func make_placement(hit:Dictionary,brush:Dictionary)->Dictionary:
 var component=_component(str(hit.get('component_id','')))
 if component.is_empty():return {}
 var placed=P.placement(_arrays(component),hit,brush);placed.surface='garment';placed.component_id=component.component_id;placed.uv_layout_version=int(item.uv_layout_version);placed.side_clip=0.;return placed
func placement_hit(placed:Dictionary)->Dictionary:
 var checked=Context.validate_placement(placed,int(item.get('uv_layout_version',1)))
 if not checked.ok:return {}
 var component=_component(str(placed.component_id))
 if component.is_empty():return {}
 var arrays=_arrays(component)
 for index in placed.refs:if int(index)>=arrays[Mesh.ARRAY_VERTEX].size():return {}
 var hit=P.placement_hit(arrays,placed);hit.component_id=placed.component_id;hit.geometry_revision=revision();return hit
func placement_brush(placed:Dictionary)->Dictionary:
 var brush={}
 for key in ['radius','rotation','hardness','strength','pattern','scale_x','scale_y','mirror']:brush[key]=placed.get(key,1. if key in ['scale_x','scale_y','strength'] else .5 if key=='hardness' else .05 if key=='radius' else false if key=='mirror' else 'Circle' if key=='pattern' else 0.)
 if str(placed.get('image',''))!='':
  var image=Image.new()
  if image.load_png_from_buffer(Marshalls.base64_to_raw(placed.image))==OK:image.convert(Image.FORMAT_RGBA8);brush.image=image
 brush.color=Color.WHITE;return brush
func redraw_placement(placed:Dictionary,use_gpu:bool=true)->Dictionary:
 var hit=placement_hit(placed)
 if hit.is_empty():return {'ok':false,'error':'The saved image anchor is not part of this garment.'}
 var done=finish_stroke_now()
 if not done.ok:return done
 var begun=begin_stroke(true,use_gpu)
 if not begun.ok:return begun
 return stamp(hit,placement_brush(placed))
func preview(hit:Dictionary,brush:Dictionary,hidden_layer:int=-1)->void:
 clear_preview()
 if hit.is_empty() or not brush.get('image') is Image:return
 var frame=P.Frames.frame(hit.normal);var texture=ImageTexture.create_from_image(brush.image)
 for material in materials():
  for pair in [['image_preview_enabled',true],['paint_hidden_layer',hidden_layer],['image_preview_point',hit.position],['image_preview_normal',hit.normal],['image_preview_x',frame.x],['image_preview_y',frame.y],['image_preview_texture',texture],['image_preview_radius',float(brush.get('radius',.05))],['image_preview_rotation',deg_to_rad(float(brush.get('rotation',0.)))],['image_preview_scale',Vector2(float(brush.get('scale_x',1.)),float(brush.get('scale_y',1.)))],['image_preview_aspect',float(brush.image.get_width())/brush.image.get_height()],['image_preview_mirror',brush.get('mirror',false)],['image_preview_side_clip',0.]]:material.set_shader_parameter(pair[0],pair[1])
func clear_preview()->void:
 for material in materials():material.set_shader_parameter('image_preview_enabled',false);material.set_shader_parameter('paint_hidden_layer',-1)
func reset_character()->Dictionary:
 var result=finish_stroke_now()
 if not result.ok:return result
 clear_preview();descriptor={};item={};context=null;contexts={};queries={};transformed={};return {'ok':true}
