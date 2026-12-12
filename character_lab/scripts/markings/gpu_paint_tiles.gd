extends Node
## Sparse 512px GPU raster prototype; no stroke-time image readback.
const P=preload('res://character_lab/scripts/markings/paint_layers.gd')
signal tiles_ready
var paint_context
var completion_epoch=0
var tiles={}
var atlas:SubViewport
var tile_order:Array=[]
var cleanup_queued=false
var initial_images={}
var pending:Array=[]
var shaders={}
var ready_tiles={}
var tile_copies={}
var dirty_copies={}
var bound_material:ShaderMaterial
var bound_layer=-1
var replace_layer=false
const CODE='''shader_type canvas_item;
render_mode unshaded, blend_mix;
uniform vec3 pa[32];uniform vec3 pb[32];uniform vec3 pc[32];
uniform vec2 ua[32];uniform vec2 ub[32];uniform vec2 uc[32];uniform vec2 tile_origin;
uniform vec3 stroke_path[32];uniform int path_count=0;
uniform vec3 brush_point;uniform vec3 previous_point;uniform vec3 brush_normal;
uniform sampler2D design_texture : filter_linear, repeat_disable;
uniform bool has_design=false;uniform vec3 brush_x;uniform vec3 brush_y;uniform float rotation=0.;uniform float design_aspect=1.;
uniform float side_clip=0.;uniform vec2 design_scale=vec2(1.);uniform bool mirrored=false;uniform int pattern=0;
uniform vec3 brush_color=vec3(1.);uniform float scar_palette_code=.25;
uniform bool scar_stroke=false;uniform float stroke_distance=0.;
uniform float projection_depth=.005;uniform float radius=.01;uniform float hardness=.5;uniform float strength=1.;
varying vec2 atlas_uv;varying flat int triangle_id;
void vertex(){atlas_uv=VERTEX/4096.+tile_origin;triangle_id=int(round(COLOR.a*31.));}
void fragment(){
 int i=clamp(triangle_id,0,31);vec3 pa_=pa[i],pb_=pb[i],pc_=pc[i];vec2 ua_=ua[i],ub_=ub[i],uc_=uc[i];
 float denom=(ub_.y-uc_.y)*(ua_.x-uc_.x)+(uc_.x-ub_.x)*(ua_.y-uc_.y);
 if(abs(denom)<1.e-12){discard;}
 float a=((ub_.y-uc_.y)*(atlas_uv.x-uc_.x)+(uc_.x-ub_.x)*(atlas_uv.y-uc_.y))/denom;
 float b=((uc_.y-ua_.y)*(atlas_uv.x-uc_.x)+(ua_.x-uc_.x)*(atlas_uv.y-uc_.y))/denom;
 vec3 weights=vec3(a,b,1.-a-b);
 vec3 edge_pixels=weights*abs(denom)*4096./max(vec3(length(ub_-uc_),length(uc_-ua_),length(ua_-ub_)),vec3(.0000001));
 if(min(edge_pixels.x,min(edge_pixels.y,edge_pixels.z))<-.8){discard;}
 // Sampling gutter uses the nearest point ON the triangle, never extrapolation.
 weights=max(weights,vec3(0.));weights/=max(dot(weights,vec3(1.)),.000001);
 vec3 p=pa_*weights.x+pb_*weights.y+pc_*weights.z;vec3 line=brush_point-previous_point;
 vec3 center=previous_point+line*clamp(dot(p-previous_point,line)/max(dot(line,line),.0000001),0.,1.);
 float along_distance=length(center-previous_point);
 if(path_count>1){float best=1.e20;float traveled=0.;for(int j=1;j<32;j++){if(j>=path_count)break;vec3 start=stroke_path[j-1];vec3 step_=stroke_path[j]-start;vec3 candidate=start+step_*clamp(dot(p-start,step_)/max(dot(step_,step_),.0000001),0.,1.);float distance_=dot(p-candidate,p-candidate);if(distance_<best){best=distance_;center=candidate;along_distance=traveled+length(candidate-start);}traveled+=length(step_);}}
 vec3 delta=p-center;float plane=dot(delta,brush_normal);float d=length(delta-brush_normal*plane)/radius;
 vec2 q=vec2(dot(delta,brush_x),dot(delta,brush_y))/radius;float cs_=cos(rotation),sn_=sin(rotation);q=vec2(cs_*q.x-sn_*q.y,sn_*q.x+cs_*q.y);
 if(pattern==1)d=max(abs(q.x),abs(q.y));
 if(pattern==4)d=max(abs(q.x),abs(q.y)*5.);
 float shape=1.-smoothstep(clamp(hardness,0.,.999),1.,d);
 if(pattern==2)shape=(1.-smoothstep(.08,.18,abs(d-.72)))*(1.-smoothstep(.95,1.,d));
 if(pattern==3){float angle=mod(atan(q.y,q.x)+1.5707963268,6.2831853072);int sector=int(angle/.6283185307);vec2 a_=vec2(cos(float(sector)*.6283185307),sin(float(sector)*.6283185307))*((sector%2)==0?1.:.42);vec2 b_=vec2(cos(float(sector+1)*.6283185307),sin(float(sector+1)*.6283185307))*((sector%2)==0?.42:1.);vec2 direction=vec2(cos(angle),sin(angle));vec2 edge=b_-a_;float border=abs((a_.x*edge.y-a_.y*edge.x)/max(.000001,abs(direction.x*edge.y-direction.y*edge.x)));shape=1.-smoothstep(border-.02,border+.02,d);}
 float mask=shape*strength*step(abs(plane),projection_depth);
 vec3 rgb=brush_color;
 if(scar_stroke){float along=stroke_distance+along_distance;float phase=along*1200.;float irregular=1.+.055*sin(phase*.37)+.025*sin(phase*1.71);float taper=mix(.32,1.,smoothstep(0.,radius*1.8,along));mask=(1.-smoothstep(min(hardness,.35),1.,d*irregular/taper))*strength*step(abs(plane),projection_depth);rgb=vec3(.5+.5*sin(phase),.5+.5*cos(phase),scar_palette_code);}
 if(has_design){vec2 q=vec2(dot(delta,brush_x),dot(delta,brush_y))/radius;float cs=cos(rotation);float sn=sin(rotation);q=vec2(cs*q.x-sn*q.y,sn*q.x+cs*q.y);q/=design_scale;if(mirrored)q.x=-q.x;q.y*=design_aspect;vec4 design=texture(design_texture,vec2(q.x*.5+.5,.5-q.y*.5));mask=design.a*strength*step(max(abs(q.x),abs(q.y)),1.)*step(abs(plane),projection_depth);rgb=design.rgb;}
 if(side_clip!=0. && p.x*side_clip<0.)mask=0.;
 COLOR=vec4(rgb,mask);
}'''
func _ready():
 # Logical paint resolution remains 4K, but untouched bridge-atlas pixels
 # persist. Do not clear 16.7M pixels and recopy every prior tile for each dab.
 atlas=SubViewport.new();atlas.size=Vector2i(4096,4096);atlas.disable_3d=true;atlas.transparent_bg=true;atlas.render_target_clear_mode=SubViewport.CLEAR_MODE_ONCE;atlas.render_target_update_mode=SubViewport.UPDATE_ONCE;add_child(atlas)
 var shader=Shader.new();shader.code=CODE;shaders.paint=shader
 var erase=Shader.new();erase.code=CODE.replace('blend_mix','blend_mul').replace('COLOR=vec4(rgb,mask);','COLOR=vec4(1.-mask);');shaders.erase=erase
func ensure_tile(tile:int,initial:Image=null)->SubViewport:
 if tiles.has(tile):return tiles[tile]
 if initial==null:initial=initial_images.get(tile)
 var viewport=SubViewport.new();viewport.size=Vector2i(512,512);viewport.disable_3d=true;viewport.transparent_bg=true;viewport.render_target_clear_mode=SubViewport.CLEAR_MODE_ONCE;viewport.render_target_update_mode=SubViewport.UPDATE_DISABLED;add_child(viewport);tiles[tile]=viewport;tile_order.append(tile)
 var copy=TextureRect.new();copy.size=Vector2(512,512);var slot=tile_order.size()-1;copy.position=Vector2(slot%8,slot/8)*512.;copy.texture=viewport.get_texture();var copy_shader=Shader.new();copy_shader.code='shader_type canvas_item;render_mode unshaded, blend_disabled;void fragment(){COLOR=texture(TEXTURE,UV);}';var copy_mat=ShaderMaterial.new();copy_mat.shader=copy_shader;copy.material=copy_mat;atlas.add_child(copy);tile_copies[tile]=copy
 if initial!=null:
  var rect=TextureRect.new();rect.size=Vector2(512,512);rect.texture=ImageTexture.create_from_image(initial);var shader=Shader.new();shader.code='shader_type canvas_item;render_mode blend_premul_alpha;void fragment(){COLOR=texture(TEXTURE,UV);}';var mat=ShaderMaterial.new();mat.shader=shader;rect.material=mat;viewport.add_child(rect);pending.append(rect)
 return viewport
func stamp(arrays:Array,point:Vector3,normal:Vector3,brush:Dictionary)->Dictionary:
 var start=Time.get_ticks_usec();var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL];var uv:PackedVector2Array=arrays[Mesh.ARRAY_TEX_UV];var indices:PackedInt32Array=arrays[Mesh.ARRAY_INDEX]
 P.prepare_surface(arrays,int(brush.geometry_revision) if brush.has('geometry_revision') else hash(vertices),paint_context);var radius=float(brush.get('radius',.01));var previous:Vector3=brush.get('previous_point',point);var support=P.brush_support(normal,brush);var extent:Vector3=support.bounds;var touched={};var count=0;var design_texture=ImageTexture.create_from_image(brush.image) if brush.get('image') is Image else null
 var low_bound=point.min(previous)-extent;var high_bound=point.max(previous)+extent;var path:PackedVector3Array=PackedVector3Array(brush.get('path',[previous,point]));var path_count=mini(32,path.size());path.resize(32)
 for i in path_count:low_bound=low_bound.min(path[i]-extent);high_bound=high_bound.max(path[i]+extent)
 var batches={}
 for face in P.brush_faces(low_bound,high_bound,paint_context):
  var a=indices[face];var b=indices[face+1];var c=indices[face+2]
  var lo=vertices[a].min(vertices[b]).min(vertices[c]);var hi=vertices[a].max(vertices[b]).max(vertices[c]);var blo=low_bound;var bhi=high_bound
  if lo.x>bhi.x or lo.y>bhi.y or lo.z>bhi.z or hi.x<blo.x or hi.y<blo.y or hi.z<blo.z:continue
  if (normals[a]+normals[b]+normals[c]).dot(normal)<-.15:continue
  var low=Vector2i(((uv[a].min(uv[b]).min(uv[c])-Vector2.ONE/4096.)*8.).floor());var high=Vector2i(((uv[a].max(uv[b]).max(uv[c])+Vector2.ONE/4096.)*8.).floor())
  for y in range(maxi(0,low.y),mini(7,high.y)+1):
   for x in range(maxi(0,low.x),mini(7,high.x)+1):
    var tile=y*8+x
    if absf((uv[b]-uv[a]).cross(uv[c]-uv[a]))<1.e-12:continue
    if not batches.has(tile):batches[tile]=[]
    batches[tile].append([a,b,c]);touched[tile]=true;count+=1
 var frame=P.Frames.frame(normal)
 for tile in batches:
  var viewport=ensure_tile(tile);var origin=Vector2(tile%8,tile/8)/8.;var faces:Array=batches[tile]
  dirty_copies[tile]=true;tile_copies[tile].visible=true
  for offset in range(0,faces.size(),32):
   var polygon=Polygon2D.new();var points=PackedVector2Array();var colors=PackedColorArray();var polygons:Array[PackedInt32Array]=[]
   var pas=PackedVector3Array();var pbs=PackedVector3Array();var pcs=PackedVector3Array();var uas=PackedVector2Array();var ubs=PackedVector2Array();var ucs=PackedVector2Array()
   for j in mini(32,faces.size()-offset):
    var ids=faces[offset+j];var a=int(ids[0]);var b=int(ids[1]);var c=int(ids[2]);pas.append(vertices[a]);pbs.append(vertices[b]);pcs.append(vertices[c]);uas.append(uv[a]);ubs.append(uv[b]);ucs.append(uv[c]);var start_index=points.size()
    points.append_array(_padded_triangle(PackedVector2Array([(uv[a]-origin)*4096.,(uv[b]-origin)*4096.,(uv[c]-origin)*4096.])))
    for k in 3:colors.append(Color(1,1,1,float(j)/31.))
    polygons.append(PackedInt32Array([start_index,start_index+1,start_index+2]))
   pas.resize(32);pbs.resize(32);pcs.resize(32);uas.resize(32);ubs.resize(32);ucs.resize(32)
   polygon.polygon=points;polygon.polygons=polygons;polygon.vertex_colors=colors
   var mat=ShaderMaterial.new();mat.shader=shaders.erase if brush.get('erase',false) else shaders.paint
   for item in [['scar_palette_code',float(P.scar_palette_index(brush.get('color',Color('a96558'))))/7. if brush.get('scar_palette',false) else .25],['stroke_path',path],['path_count',path_count],['brush_color',Vector3(brush.get('color',Color.WHITE).r,brush.get('color',Color.WHITE).g,brush.get('color',Color.WHITE).b)],['side_clip',(-1. if point.x<0. or (absf(point.x)<.000001 and brush.get('mirrored',false)) else 1.) if brush.get('mirror',false) else float(brush.get('side_clip',0.))],['pa',pas],['pb',pbs],['pc',pcs],['ua',uas],['ub',ubs],['uc',ucs],['tile_origin',origin],['scar_stroke',brush.get('scar',false)],['stroke_distance',float(brush.get('stroke_distance',0.))],['brush_point',point],['previous_point',previous],['brush_normal',normal],['radius',radius],['rotation',deg_to_rad(float(brush.get('rotation',0.)))],['projection_depth',support.depth],['hardness',float(brush.get('hardness',.5))],['strength',float(brush.get('strength',1.))],['brush_x',frame.x],['brush_y',frame.y],['pattern',maxi(0,['Circle','Square','Ring','Star','Line'].find(brush.get('pattern','Circle')))]]:mat.set_shader_parameter(item[0],item[1])
   if brush.get('image') is Image:
    for item in [['design_scale',Vector2(float(brush.get('scale_x',1.)),float(brush.get('scale_y',1.)))],['mirrored',brush.get('mirrored',false)],['has_design',true],['rotation',deg_to_rad(float(brush.get('rotation',0.)))],['design_aspect',float(brush.image.get_width())/brush.image.get_height()],['design_texture',design_texture]]:mat.set_shader_parameter(item[0],item[1])
   polygon.material=mat;viewport.add_child(polygon);viewport.render_target_update_mode=SubViewport.UPDATE_ONCE;pending.append(polygon)
 atlas.render_target_update_mode=SubViewport.UPDATE_ONCE
 if not cleanup_queued:cleanup_queued=true;_clean_after_draw()
 return {'dispatch_ms':(Time.get_ticks_usec()-start)/1000.,'polygons':count,'tiles':touched.keys()}
func after_frame()->void:
 for node in pending:
  if is_instance_valid(node):node.get_parent().remove_child(node);node.queue_free()
 pending=[]

func _clean_after_draw()->void:
 var epoch=completion_epoch
 await RenderingServer.frame_post_draw
 if epoch!=completion_epoch:return
 var completed=dirty_copies.keys();dirty_copies={};after_frame()
 atlas.render_target_update_mode=SubViewport.UPDATE_ONCE
 await RenderingServer.frame_post_draw
 if epoch!=completion_epoch:return
 for tile in completed:
  ready_tiles[tile]=true
  # New dabs may have arrived during the second frame. Only hide copies whose
  # latest tile contents have reached the atlas; overwrites preserve erasing.
  if not dirty_copies.has(tile):tile_copies[tile].visible=false
 cleanup_queued=false
 if is_instance_valid(bound_material):bind(bound_material,bound_layer)
 tiles_ready.emit()
 if not pending.is_empty():cleanup_queued=true;_clean_after_draw()
func bind(material:ShaderMaterial,layer:int)->void:
 bound_material=material;bound_layer=layer
 var keys=PackedInt32Array();keys.resize(64);keys.fill(-1)
 for i in mini(64,tile_order.size()):
  if ready_tiles.has(tile_order[i]):keys[int(tile_order[i])]=i
 var replacement_ready=not replace_layer or ready_tiles.size()>=tile_order.size()
 material.set_shader_parameter('paint_live_replace',replace_layer and replacement_ready)
 material.set_shader_parameter('paint_live_keys',keys);material.set_shader_parameter('paint_live_layer',layer if replacement_ready else -1);material.set_shader_parameter('paint_live_atlas',atlas.get_texture());material.set_shader_parameter('paint_enabled',true)
func clear_binding(material:ShaderMaterial)->void:bound_material=null;bound_layer=-1;material.set_shader_parameter('paint_live_layer',-1);material.set_shader_parameter('paint_live_replace',false)
func read_images()->Dictionary:
 var result={}
 for tile in tiles:
  var image=tiles[tile].get_texture().get_image()
  if image==null or image.is_empty() or image.get_size()!=Vector2i(512,512):return {}
  image.convert(Image.FORMAT_RGBA8);result[tile]=image
 return result

func warm()->void:
 for erase in [false,true]:
  var viewport=SubViewport.new();viewport.size=Vector2i(16,16);viewport.disable_3d=true;viewport.transparent_bg=true;viewport.render_target_update_mode=SubViewport.UPDATE_ONCE;add_child(viewport)
  var polygon=Polygon2D.new();polygon.polygon=PackedVector2Array([Vector2.ZERO,Vector2(16,0),Vector2(0,16)]);var mat=ShaderMaterial.new();mat.shader=shaders.erase if erase else shaders.paint;var a=PackedVector2Array();var b=PackedVector2Array();var c=PackedVector2Array();a.resize(32);b.resize(32);c.resize(32);b[0]=Vector2(.1,0);c[0]=Vector2(0,.1);mat.set_shader_parameter('ua',a);mat.set_shader_parameter('ub',b);mat.set_shader_parameter('uc',c);polygon.vertex_colors=PackedColorArray([Color(1,1,1,0),Color(1,1,1,0),Color(1,1,1,0)]);polygon.material=mat;viewport.add_child(polygon)
 await RenderingServer.frame_post_draw

func _padded_triangle(points:PackedVector2Array)->PackedVector2Array:
 # Subpixel gutters close UV sampling cracks. Fragment clipping projects the
 # gutter onto the actual triangle, so it cannot extend a brush through space.
 var result=PackedVector2Array();var center=(points[0]+points[1]+points[2])/3.
 for i in 3:
  var p=points[i];var previous=points[(i+2)%3];var following=points[(i+1)%3]
  var n1=Vector2(-(p-previous).y,(p-previous).x).normalized();var n2=Vector2(-(following-p).y,(following-p).x).normalized()
  if n1.dot(center-p)>0.:n1=-n1
  if n2.dot(center-p)>0.:n2=-n2
  var bisector=(n1+n2).normalized();var offset=bisector*(.8/maxf(.1,bisector.dot(n1)))
  result.append(p+offset)
 return result

func finish_now()->Dictionary:
 # Two supported render submissions: tile commands, then persistent atlas copy.
 # No frame-signal spin/wait. Failed readback preserves the Node and stroke.
 completion_epoch+=1;cleanup_queued=false
 var images={}
 if not pending.is_empty() or not dirty_copies.is_empty():
  RenderingServer.force_draw(false,0.)
  images=read_images()
  # Do not destroy the retained raster commands on an uncertain readback.
  # UPDATE_ONCE already prevents successful tile submissions being replayed;
  # retrying the barrier never manually re-enables those viewport draws.
  if images.size()!=tiles.size():return {'ok':false,'error':'The renderer did not return the painted tiles. The stroke is retained; retry finishing before switching tools.'}
  after_frame();atlas.render_target_update_mode=SubViewport.UPDATE_ONCE
  RenderingServer.force_draw(false,0.)
  for tile in tiles:ready_tiles[tile]=true;tile_copies[tile].visible=false
  dirty_copies={};tiles_ready.emit()
 else:images=read_images()
 if images.size()!=tiles.size():return {'ok':false,'error':'The renderer did not return the painted tiles. The stroke is retained; retry finishing before switching tools.'}
 return {'ok':true,'images':images}
