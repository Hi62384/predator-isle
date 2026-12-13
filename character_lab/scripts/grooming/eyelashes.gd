extends RefCounted
## Rooted curved, tapered triangular fibres with a bounded distance LOD.
static var anchors:Dictionary={}
static func variation(id:int,salt:int)->float:
 var x=sin(float(id*127+salt*311+19)*12.9898)*43758.5453
 return x-floorf(x)
static func line_lengths(line:Dictionary,points:PackedVector3Array)->PackedFloat32Array:
 var out=PackedFloat32Array([0.]);var total=0.
 for i in range(1,line.roots.size()):total+=points[int(line.roots[i])].distance_to(points[int(line.roots[i-1])]);out.append(total)
 return out
static func line_sample(line:Dictionary,lengths:PackedFloat32Array,t:float)->Dictionary:
 var distance=clampf(t,0.,1.)*lengths[-1];var i=0
 while i<lengths.size()-2 and lengths[i+1]<distance:i+=1
 return {'a':int(line.roots[i]),'b':int(line.roots[i+1]),'u':clampf((distance-lengths[i])/maxf(lengths[i+1]-lengths[i],.000001),0.,1.),'index':i}
static func build(parent:Node3D,surface:Dictionary,settings:Dictionary)->void:
 if anchors.is_empty():anchors=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/grooming/eyelash_roots.json'))
 if int(anchors.get("vertex_count",-1))!=surface.vertices.size():return # Fail closed on incompatible topology.
 _tear_meniscus(parent,surface)
 var density=clampf(float(settings.get('density',.7)),0.,6.);var length=clampf(float(settings.get('length_mm',6.)),0.,15.)*.001
 if anchors.is_empty():anchors=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/grooming/eyelash_roots.json'))
 var side_sweep=clampf(float(settings.get('side_sweep',0.)),0.,2.5)
 var lower_multiplier=clampf(float(settings.get('bottom_length',.5)),0.,2.5)
 var profile=str(settings.get('profile','Natural'));var v=PackedVector3Array();var normals=PackedVector3Array();var indices=PackedInt32Array();var lod=PackedInt32Array();var refs=PackedInt32Array();var weights=PackedFloat32Array();var skin_roots=PackedVector3Array()
 var points:PackedVector3Array=surface.vertices;var ns:PackedVector3Array=surface.normals
 for line in anchors.lines:
  var local:Dictionary=settings.get('sides',{}).get('left' if line.side>0 else 'right',settings)
  density=clampf(float(local.get('density',.7)),0.,6.);length=clampf(float(local.get('length_mm',6.)),0.,15.)*.001
  lower_multiplier=clampf(float(local.get('bottom_length',.5)),0.,2.5);side_sweep=clampf(float(local.get('side_sweep',0.)),0.,2.5);profile=str(local.get('profile','Natural'))
  if density<.01 or length<.0001:continue
  if not line.upper and lower_multiplier<=.0001:continue
  var base_count=96 if line.upper else 40;var count=base_count*3;var angle_up=deg_to_rad(clampf(float(local.get('angle',0.)),-50.,65.));var min_x=INF;var max_x=-INF;var lengths=line_lengths(line,points);var salt=(7 if line.upper else 31)+(53 if line.side<0 else 0)
  for index in line.roots:min_x=minf(min_x,absf(points[int(index)].x));max_x=maxf(max_x,absf(points[int(index)].x))
  for lash in count:
   var layer=lash/base_count;var slot=lash%base_count
   var coverage=clampf(density/1.5,0.,1.) if layer==0 else clampf((density-1.5)/2.25-float(layer-1),0.,1.)
   if variation(lash,salt+1)>coverage:continue
   var t=(float(slot)+.5+(variation(lash,salt+2)-.5)*.85+float(layer)*.21)/float(base_count);var sample=line_sample(line,lengths,t);var a=int(sample.a);var b=int(sample.b);var u=float(sample.u)
   var root=points[a].lerp(points[b],u);var normal=ns[a].lerp(ns[b],u).normalized();root+=normal*(.0001+float(layer)*.00007)
   var outer=clampf((absf(root.x)-min_x)/maxf(max_x-min_x,.001),0.,1.);var up=1. if line.upper else -1.
   var shape=.55+.45*sin(outer*PI*.86)
   if profile=='Cat eye':shape=.32+1.03*pow(outer,.85)
   elif profile=='Doll':shape=.35+1.0*pow(sin(outer*PI),1.4)
   var extent=length*shape*(1. if line.upper else lower_multiplier)*(.45+1.05*variation(lash,salt+3));var curl=.95 if profile=='Curled' else .02 if profile=='Straight' else .42
   curl*=.45+1.10*variation(lash,salt+4)
   var fan=(outer-.35)*(1.25 if profile=='Fanned' else .4)+(variation(lash,salt+5)-.5)*.64
   fan+=(variation(lash/3,salt+6)-.5)*.10+side_sweep*pow(outer,.65)*.9
   var outward=(normal*.45+Vector3(float(line.side)*fan,up*(.08+(variation(lash,salt+9)-.5)*.26),.85)).normalized();outward=outward.rotated(Vector3.RIGHT,-angle_up*up).normalized();var start=v.size();var stride=3;var steps=5
   for step in steps:
    var f=float(step)/float(steps-1);var center=root+outward*extent*f+Vector3((variation(lash,salt+10)-.5)*extent*.20*f*f,up*extent*curl*f*f,0)
    var tangent=(outward+Vector3((variation(lash,salt+10)-.5)*.40*f,up*curl*2.*f,0)).normalized();var axis=tangent.cross(Vector3.UP).normalized()
    if axis.length_squared()<.1:axis=Vector3.RIGHT
    var other=tangent.cross(axis).normalized();var radius=.00014*(.85+.30*variation(lash,salt+7))*pow(1.-f,.68+.2*variation(lash,salt+8))+.000006
    for edge in stride:
     var angle=TAU*float(edge)/stride;var n=axis*cos(angle)+other*sin(angle);v.append(center+n*radius);normals.append(n);refs.append_array(PackedInt32Array([a,b,a]));weights.append_array(PackedFloat32Array([1.-u,u,0.]));skin_roots.append(root)
   for step in steps-1:
    for edge in stride:
     var j=start+step*stride+edge;var k=start+step*stride+(edge+1)%stride;var triangles=PackedInt32Array([j,k,k+stride,j,k+stride,j+stride]);indices.append_array(triangles)
     if lash%2==0 or lash==count-1:lod.append_array(triangles)
  # High density adds a bounded, tapered lash-root strip rather than an
  # unbounded number of individual fibres. Its roots use the same lid anchors.
  var root_fill=clampf((density-.75)/5.25,0.,1.)
  if root_fill>0.:
   var base=v.size();var bands=48
   for step in bands:
    var t=float(step)/float(bands-1);var sample=line_sample(line,lengths,t);var a=int(sample.a);var b=int(sample.b);var u=float(sample.u)
    var normal=ns[a].lerp(ns[b],u).normalized();var root=points[a].lerp(points[b],u)+normal*.00012
    var up=1. if line.upper else -1.;var tangent=(points[b]-points[a]).normalized();var across=normal.cross(tangent).normalized()
    if across.y*up<0.:across=-across
    var width=(.00005+.00055*root_fill)*pow(maxf(0.,sin(t*PI)),.55)*( .80+.20*variation(step,salt+12))
    for edge in 2:
     v.append(root+across*width*float(edge));normals.append(normal);refs.append_array(PackedInt32Array([a,b,a]));weights.append_array(PackedFloat32Array([1.-u,u,0.]));skin_roots.append(root)
   for step in bands-1:
    var a=base+step*2;var tris=PackedInt32Array([a,a+1,a+3,a,a+3,a+2]);indices.append_array(tris);lod.append_array(tris)
 if v.is_empty():return
 var arrays=[];arrays.resize(Mesh.ARRAY_MAX);arrays[Mesh.ARRAY_VERTEX]=v;arrays[Mesh.ARRAY_NORMAL]=normals;arrays[Mesh.ARRAY_INDEX]=indices
 var mesh=ArrayMesh.new();mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays,[],{.003:lod})
 var material=StandardMaterial3D.new();material.albedo_color=Color('241c18');material.roughness=.7;material.metallic_specular=.18;material.cull_mode=BaseMaterial3D.CULL_DISABLED;mesh.surface_set_material(0,material)
 var node=MeshInstance3D.new();node.name='Eyelashes';node.mesh=mesh;node.set_meta('groom_lods',{.003:lod});node.set_meta('root_vertex_indices',refs);node.set_meta('root_vertex_weights',weights);node.set_meta('follow_all_expressions',true);node.set_meta('skin_anchor_positions',skin_roots);parent.add_child(node)

static func _tear_meniscus(parent:Node3D,surface:Dictionary)->void:
 # Thin clear fluid at the actual lid rim, independent of cosmetic lash density.
 var points:PackedVector3Array=surface.vertices;var ns:PackedVector3Array=surface.normals
 var vertices=PackedVector3Array();var normals=PackedVector3Array();var indices=PackedInt32Array();var lod=PackedInt32Array();var uv=PackedVector2Array();var refs=PackedInt32Array();var weights=PackedFloat32Array();var skin_roots=PackedVector3Array()
 var steps=32;var sides=6
 for line in anchors.lines:
  if line.roots.size()<2:continue
  var lengths=line_lengths(line,points)
  var span=points[int(line.roots[0])].distance_to(points[int(line.roots[-1])]);var size_=clampf(span/.031,.55,1.6);var start=vertices.size()
  for step in steps:
   var t=float(step)/float(steps-1);var sampled=line_sample(line,lengths,t);var sample=int(sampled.index);var a=int(sampled.a);var b=int(sampled.b);var u=float(sampled.u)
   var root=points[a].lerp(points[b],u);var normal=ns[a].lerp(ns[b],u).normalized()
   var previous=int(line.roots[maxi(0,int(sample)-1)]);var next=int(line.roots[mini(line.roots.size()-1,int(sample)+1)]);var tangent=(points[next]-points[previous]).normalized()
   var across=tangent.cross(normal).normalized()
   if across.length_squared()<.1:across=Vector3.UP
   normal=across.cross(tangent).normalized()
   var toward_opening=Vector3(0,-1. if line.upper else 1.,0);var center=root+normal*.00007*size_+toward_opening*.00012*size_
   var radius=(.000007+.00012*sqrt(maxf(0.,sin(t*PI))))*size_
   for corner in sides:
    var angle=TAU*float(corner)/float(sides);var n=(normal*cos(angle)*2.+across*sin(angle)).normalized()
    vertices.append(center+normal*cos(angle)*radius*.5+across*sin(angle)*radius);normals.append(n);uv.append(Vector2(t,float(corner)/float(sides)));refs.append_array(PackedInt32Array([a,b,a]));weights.append_array(PackedFloat32Array([1.-u,u,0.]));skin_roots.append(root)
  for step in steps-1:
   for corner in sides:
    var a=start+step*sides+corner;var b=start+step*sides+(corner+1)%sides
    indices.append_array(PackedInt32Array([a,b,b+sides,a,b+sides,a+sides]))
  for step in range(0,steps-1,2):
   var next=mini(step+2,steps-1)
   for corner in sides:
    var a=start+step*sides+corner;var b=start+step*sides+(corner+1)%sides;var c=start+next*sides+corner;var d=start+next*sides+(corner+1)%sides
    lod.append_array(PackedInt32Array([a,b,d,a,d,c]))
 if vertices.is_empty():return
 var arrays=[];arrays.resize(Mesh.ARRAY_MAX);arrays[Mesh.ARRAY_VERTEX]=vertices;arrays[Mesh.ARRAY_NORMAL]=normals;arrays[Mesh.ARRAY_TEX_UV]=uv;arrays[Mesh.ARRAY_INDEX]=indices
 var mesh=ArrayMesh.new();mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays,[],{.003:lod},Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE)
 var material=StandardMaterial3D.new();material.resource_name='Eyelid_Tear_Meniscus';material.albedo_color=Color(.62,.66,.68,.035);material.transparency=BaseMaterial3D.TRANSPARENCY_ALPHA;material.roughness=.12;material.metallic_specular=.32;material.cull_mode=BaseMaterial3D.CULL_DISABLED;material.render_priority=2;mesh.surface_set_material(0,material)
 var node=MeshInstance3D.new();node.name='EyelidTearFilm';node.mesh=mesh;node.cast_shadow=GeometryInstance3D.SHADOW_CASTING_SETTING_OFF;node.set_meta('groom_lods',{.003:lod});node.set_meta('root_vertex_indices',refs);node.set_meta('root_vertex_weights',weights);node.set_meta('follow_all_expressions',true);node.set_meta('skin_anchor_positions',skin_roots);parent.add_child(node)
