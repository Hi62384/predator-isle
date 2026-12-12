extends RefCounted
## Low-poly authored hair-card presets with independent non-destructive mesh layers.
static var topology={}
static var skin_anchors={}
static var typed_anchors={}
static var adjacency_cache={}
static var incident_cache={}
static var shape_support={}
static var normal_welds={}
static func initialize()->void:
 if topology.is_empty():topology=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/grooming/hair_edit_topology.json'));skin_anchors=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/grooming/hair_skin_anchors.json'))
 if shape_support.is_empty():shape_support=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/grooming/hair_shape_support.json'))
const Designs=preload('res://character_lab/scripts/grooming/hair_designs.gd')
static var PRESETS=['Cropped','Swept crop','Lifted crop','Bob','Shoulder length','Long','Ponytail','Bun','Tied ponytail','Braid','Coily']+Designs.names()
static func asset_for(preset:String)->String:
 if Designs.RECIPES.has(preset):return str(Designs.RECIPES[preset].asset)
 return 'crop' if preset in PRESETS.slice(0,3) else 'ponytail' if preset=='Tied ponytail' else 'braid' if preset=='Braid' else 'coily' if preset=='Coily' else 'long'
static func layer(preset:String='Cropped')->Dictionary:
 var row={'name':preset,'preset':preset,'enabled':true,'length':.32 if preset=='Braid' else .28 if preset in ['Long','Tied ponytail'] else .07 if preset=='Coily' else .18 if preset=='Shoulder length' else .23 if preset=='Ponytail' else .08 if preset=='Bob' else .055,'volume':0.,'sweep':0.,'curl':0.,'part':0.,'hairline':0.,'thinning':0.,'roughness':.58 if asset_for(preset)=='long' else .9,'color':'#513524','deltas':{},'coverage':{}}
 for key in Designs.fields():row[key]=0.
 for key in Designs.recipe(preset):
  if row.has(key):row[key]=Designs.recipe(preset)[key]
 return row
static func defaults()->Dictionary:return {'version':2,'enabled':true,'active':0,'layers':[layer()]}
static func for_reference(recipe:Dictionary)->Dictionary:
 # Recipes predating mesh layers must not inherit an unrelated default crop.
 if recipe.has('hair_mesh_layers'):return recipe.hair_mesh_layers.duplicate(true)
 var out=defaults();var hair:Dictionary=recipe.get('hair',{});var style=str(hair.get('style','Photo crop (fixed)'))
 var mapping={'Crop':'Cropped','Photo crop (fixed)':'Cropped','Long':'Long','Ponytail':'Tied ponytail','Braids':'Braid','Coily':'Coily','Afro':'Coily','Bun':'Bun'}
 if not mapping.has(style):out.enabled=false;return out
 var row=layer(mapping[style]);row.color=str(hair.get('color',row.color))
 if hair.has('roughness'):row.roughness=hair.roughness
 if hair.has('length') and style in ['Long','Ponytail','Braids','Coily','Afro']:row.length=hair.length
 if hair.has('density'):row.thinning=clampf(1.-float(hair.density),0.,1.)
 out.layers=[row];return out

static func validate(value)->Dictionary:
 initialize()
 if not value is Dictionary:return {'ok':false,'error':'Invalid hair mesh layers.'}
 var version=value.get('version',1)
 if not (version is int or version is float) or not (version==1 or version==2) or not value.get('layers',[]) is Array:return {'ok':false,'error':'Invalid hair mesh layers.'}
 if value.layers.size()>6:return {'ok':false,'error':'Hair supports at most six mesh layers.'}
 var out={'version':2,'enabled':bool(value.get('enabled',false)),'active':clampi(int(value.get('active',0)),0,maxi(0,value.layers.size()-1)),'layers':[]}
 for row in value.layers:
  if not row is Dictionary or not row.get('preset','Cropped') in PRESETS:return {'ok':false,'error':'Unknown hair mesh preset.'}
  var item=layer(row.preset);item.name=str(row.get('name',row.preset)).substr(0,40);item.enabled=bool(row.get('enabled',true))
  for field in ['length','volume','sweep','curl','part','hairline','thinning','roughness']+Designs.fields():
   var n=row.get(field,item[field])
   if not (n is int or n is float) or not is_finite(float(n)):return {'ok':false,'error':'Invalid hair layer parameter.'}
   item[field]=clampf(float(n),.02,.21 if asset_for(row.preset)=='coily' else .65) if field=='length' else clampf(float(n),-1.,1.) if field in ['volume','sweep','part','asymmetry','tail_spread'] else clampf(float(n),0.,1.)
  if not row.get('color',item.color) is String or not Color.html_is_valid(row.get('color',item.color)):return {'ok':false,'error':'Invalid hair layer color.'}
  item.color=row.get('color',item.color);var asset=asset_for(row.preset);var count=topology[asset].refs.size()
  for field in ['deltas','coverage']:
   if not row.get(field,{}) is Dictionary:return {'ok':false,'error':'Invalid hair sculpt storage.'}
   for key in row.get(field,{}):
    if not str(key).is_valid_int() or int(key)<0 or int(key)>=count:return {'ok':false,'error':'Invalid hair sculpt vertex.'}
    var v=row[field][key]
    if field=='deltas':
     if not v is Array or v.size()!=3:return {'ok':false,'error':'Invalid hair displacement.'}
     for n in v:
      if not (n is int or n is float) or not is_finite(float(n)):return {'ok':false,'error':'Invalid hair displacement.'}
     var delta=Vector3(v[0],v[1],v[2]).limit_length(.3);item.deltas[str(key)]=[delta.x,delta.y,delta.z]
    else:
     if not (v is int or v is float) or not is_finite(float(v)):return {'ok':false,'error':'Invalid hair coverage.'}
     item.coverage[str(key)]=clampf(float(v),0.,1.)
  if value.get('version',1)==1:
   var old_deltas=item.deltas.duplicate(true);var old_coverage=item.coverage.duplicate(true)
   for i in range(topology[asset].base_count,count):
    var delta=Vector3.ZERO;var alpha=0.;var changed=false;var painted=false
    for ref in topology[asset].refs[i]:
     var d=old_deltas.get(str(ref),[0.,0.,0.]);delta+=Vector3(d[0],d[1],d[2]);alpha+=old_coverage.get(str(ref),1.);changed=changed or old_deltas.has(str(ref));painted=painted or old_coverage.has(str(ref))
    delta/=topology[asset].refs[i].size();alpha/=topology[asset].refs[i].size()
    if changed:item.deltas[str(i)]=[delta.x,delta.y,delta.z]
    if painted:item.coverage[str(i)]=alpha
  out.layers.append(item)
 return {'ok':true,'data':out}
static func prepare_layer(source:PackedVector3Array,cfg:Dictionary,row:Dictionary)->Dictionary:
 initialize();var builder=load("res://character_lab/scripts/grooming/groom_builder.gd")
 var base=asset_for(row.preset);var settings=cfg.duplicate();settings.length=row.length;settings.volume=.45;settings.color=Color(row.color);settings.roughness=row.roughness;settings.density=1.-row.thinning
 var proxy:Dictionary=cfg.get('_authored_proxy',{})
 if proxy.is_empty():proxy=builder.authored_proxy(base)
 var source_tags:Array=proxy.get('tags',[])
 var geometry=builder._authored_geometry(base,source,settings)
 if geometry.is_empty():return {}
 var arrays:Array=geometry.arrays;var original_indices:PackedInt32Array=arrays[Mesh.ARRAY_INDEX].duplicate();var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var top=-INF;var bottom=INF
 for p in vertices:top=maxf(top,p.y);bottom=minf(bottom,p.y)
 var back=float(cfg.get('head_bounds',AABB(Vector3(0,0,-.04),Vector3.ZERO)).position.z);var anchor=top-.12;var span=maxf(anchor-bottom,.04)
 for i in vertices.size():
  var p=vertices[i];var root_freedom=float(shape_support.get(base,{}).get('freedom',[])[i]) if shape_support.has(base) else smoothstep(.003,.025,p.distance_to(geometry.roots[i]));var below=maxf(0.,anchor-p.y);var t=clampf(below/span,0.,1.);var gathered=smoothstep(0.,.07,below)
  if base=='crop':
   var lift=smoothstep(top-.12,top-.012,p.y)*root_freedom;var extra=float(row.length)-.055
   # Longer crop follows a swept arc, not a thin vertical cone. The perimeter
   # stays rooted while the whole crown participates in the length field.
   var angle=clampf(extra/.12,0.,1.6)
   p.y+=(.12*sin(angle) if extra>0. else extra*.7)*lift
   p.z-=(.12*(1.-cos(angle))+maxf(0.,extra-.192))*lift
   p.x+=(row.sweep+(.5 if row.preset=='Swept crop' else 0.))*.012*lift
   if row.preset=='Lifted crop':p.y+=.025*lift
  elif base=='coily':
   var root=geometry.roots[i];p=root+(p-root)*clampf(row.length/.07,.3,3.)
  elif base in ['ponytail','braid']:
   var tail_anchor=top-.11;var influence=smoothstep(back+.01,back-.035,p.z)*smoothstep(tail_anchor,tail_anchor-.035,p.y);var reference=.28 if base=='ponytail' else .32;p.y=lerpf(p.y,tail_anchor+(p.y-tail_anchor)*row.length/reference,influence)
  elif row.preset=='Ponytail':
   p.x=lerpf(p.x,p.x*.42,gathered);p.z=lerpf(p.z,back-.018-.025*sin(t*PI)+p.z*.20,gathered);p.y+=sin(t*PI)*.015
  elif row.preset=='Bun':
   var angle=t*TAU;var azimuth=clampf(p.x/.12,-1.,1.)*PI;var radius=.042+clampf(p.z/.15,-1.,1.)*.008;var knot=Vector3(sin(angle)*radius*cos(azimuth),top-.10+cos(angle)*radius*.85,back-.025+sin(angle)*radius*sin(azimuth));p=p.lerp(knot,gathered)
  # Root-preserving volume: never scale the scalp perimeter away from the head.
  var radial=Vector3(p.x,0.,p.z-(back+.065)).normalized()
  p+=radial*float(row.volume)*.028*root_freedom
  var sweep_extent=smoothstep(0.,.12,below)
  if Designs.recipe(str(row.preset)).get('type','') in ['knot','rows']:sweep_extent=1.
  p.x+=row.sweep*.025*sweep_extent*root_freedom
  var root:Vector3=geometry.roots[i];var span_length=p.distance_to(root);var free=smoothstep(.005,.05,span_length)*root_freedom
  var curl=float(row.get('curl',0.));var phase=(root.x*43.+root.z*31.);var frequency=span_length*80.
  p+=Vector3(sin(frequency+phase)-sin(phase),0.,cos(frequency+phase)-cos(phase))*curl*.009*free
  var part=float(row.get('part',0.))*.055;var crown=smoothstep(top-.10,top-.025,p.y)
  p.x+=signf(p.x-part)*.005*crown*absf(float(row.get('part',0.)))*root_freedom
  p=Designs.position(p,geometry.roots[i],root_freedom,row,top,back,int(source_tags[i]) if i<source_tags.size() else 0)
  vertices[i]=p
 if base.begins_with('design_'):
  original_indices=PackedInt32Array(builder.authored_proxy(base).get('lod_indices',[]))
  for k in range(0,original_indices.size(),3):var swap=original_indices[k+1];original_indices[k+1]=original_indices[k+2];original_indices[k+2]=swap
 var refined=refine(vertices,arrays[Mesh.ARRAY_TEX_UV],geometry.roots,base);vertices=refined.vertices;arrays[Mesh.ARRAY_TEX_UV]=refined.uv;arrays[Mesh.ARRAY_INDEX]=refined.indices;geometry.roots=refined.roots
 var base_vertices=vertices.duplicate();var colors=PackedColorArray();colors.resize(vertices.size());colors.fill(Color.WHITE)
 var hairline=float(row.get('hairline',0.));var part=float(row.get('part',0.))*.055
 for i in vertices.size():
  var root:Vector3=geometry.roots[i];var front=smoothstep(back+.07,back+.14,root.z)
  var recession=hairline*.045*front*(.5+.5*smoothstep(.015,.06,absf(root.x)))
  colors[i].a*=smoothstep(top-.085+recession,top-.060+recession,root.y) if hairline>.001 and front>.2 else 1.
  if absf(float(row.get('part',0.)))>.02 and root.y>top-.065:
   colors[i].a*=smoothstep(.0008,.0045,absf(root.x-part))
 for i in colors.size():colors[i].a*=Designs.coverage(geometry.roots[i],row)
 var shape_coverage=colors.duplicate()
 # Legacy brush deltas/coverage stay serialized but are no longer applied.
 arrays[Mesh.ARRAY_VERTEX]=vertices;arrays[Mesh.ARRAY_NORMAL]=smooth_seam_normals(base,normals(vertices,arrays[Mesh.ARRAY_INDEX]));arrays[Mesh.ARRAY_COLOR]=colors;arrays[Mesh.ARRAY_TANGENT]=null;arrays[Mesh.ARRAY_BONES]=null;arrays[Mesh.ARRAY_WEIGHTS]=null
 return {"arrays":arrays,"roots":geometry.roots,"base_vertices":base_vertices,"asset":base,"settings":settings,"lod_indices":original_indices,"shape_coverage":shape_coverage}

static func install_prepared(head:Node3D,index:int,row:Dictionary,data:Dictionary)->MeshInstance3D:
 if data.is_empty():return null
 var node=MeshInstance3D.new();node.name='HairMeshLayer'+str(index);node.set_meta('hair_lod_indices',data.get('lod_indices',PackedInt32Array()));node.set_meta('groom_lods',{1.5:data.lod_indices} if data.has('lod_indices') else {});node.set_meta('hair_mesh_layer',index);node.set_meta('hair_asset',data.asset);node.set_meta('hair_preset',str(row.preset));node.set_meta('skin_anchor_positions',data.roots);apply_skin_anchors(node,data.asset,'refined')
 var arrays:Array=data.arrays;incident_faces(data.asset,arrays[Mesh.ARRAY_VERTEX].size(),arrays[Mesh.ARRAY_INDEX]);var mesh=ArrayMesh.new();mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays,[],{1.5:data.lod_indices} if data.has('lod_indices') else {},Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE);var builder=load('res://character_lab/scripts/grooming/groom_builder.gd');var mat=load('res://character_lab/scripts/grooming/hair_surface.gd').create(data.asset,row)
 if mat is StandardMaterial3D:mat.vertex_color_use_as_albedo=true
 mesh.surface_set_material(0,mat);node.mesh=mesh;node.set_meta('hair_layer_base',data.base_vertices);node.set_meta('hair_layer_control_base',data.base_vertices);node.set_meta('hair_layer_arrays',arrays);node.set_meta('hair_layer_neighbors',asset_neighbors(data.asset));node.set_meta('hair_layer_revision',0);node.set_meta('hair_shape_coverage',data.shape_coverage);update_material(node,row);head.add_child(node)
 return node

static func build(head:Node3D,source:PackedVector3Array,cfg:Dictionary)->void:
 initialize()
 for index in cfg.mesh_layers.layers.size():
  if cfg.has('only_mesh_layer') and int(cfg.only_mesh_layer)!=index:continue
  var row=cfg.mesh_layers.layers[index]
  if row.enabled:install_prepared(head,index,row,prepare_layer(source,cfg,row))
static func normals(vertices:PackedVector3Array,indices:PackedInt32Array)->PackedVector3Array:
 var out=PackedVector3Array();out.resize(vertices.size())
 for face in range(0,indices.size(),3):
  var a=indices[face];var b=indices[face+1];var c=indices[face+2];var n=(vertices[c]-vertices[a]).cross(vertices[b]-vertices[a]);out[a]+=n;out[b]+=n;out[c]+=n
 for i in out.size():out[i]=out[i].normalized()
 return out
static func seam_groups(asset:String)->Array:
 if not shape_support.has(asset):return []
 if not normal_welds.has(asset):
  var groups={};var mapping:Array=shape_support[asset].normal_map
  for i in mapping.size():
   var key=int(mapping[i])
   if not groups.has(key):groups[key]=[]
   groups[key].append(i)
  normal_welds[asset]=groups.values()
 return normal_welds[asset]
static func smooth_seam_normals(asset:String,values:PackedVector3Array,changed:Dictionary={})->PackedVector3Array:
 for group in seam_groups(asset):
  if group.size()<2:continue
  var relevant=changed.is_empty()
  for i in group:relevant=relevant or changed.has(i)
  if not relevant:continue
  var n=Vector3.ZERO
  for i in group:n+=values[i]
  n=n.normalized()
  for i in group:values[i]=n;if not changed.is_empty():changed[i]=true
 return values
static func asset_neighbors(asset:String)->Array:
 if not adjacency_cache.has(asset):adjacency_cache[asset]=neighbors(topology[asset].refs.size(),PackedInt32Array(topology[asset].indices))
 return adjacency_cache[asset]
static func neighbors(count:int,indices:PackedInt32Array)->Array:
 var out=[]
 for i in count:out.append({})
 for face in range(0,indices.size(),3):
  var a=indices[face];var b=indices[face+1];var c=indices[face+2];out[a][b]=true;out[a][c]=true;out[b][a]=true;out[b][c]=true;out[c][a]=true;out[c][b]=true
 return out
static func incident_faces(asset:String,count:int,indices:PackedInt32Array)->Array:
 if not incident_cache.has(asset):
  if incident_cache.size()>=32:incident_cache.erase(incident_cache.keys()[0])
  var rows=[]
  for i in count:rows.append([])
  for face in range(0,indices.size(),3):
   for corner in 3:rows[indices[face+corner]].append(face)
  incident_cache[asset]=rows
 return incident_cache[asset]
static func local_normals(asset:String,vertices:PackedVector3Array,previous:PackedVector3Array,indices:PackedInt32Array,affected:Dictionary)->Dictionary:
 var incident=incident_faces(asset,vertices.size(),indices);var touched={}
 for i in affected:
  for face in incident[int(i)]:
   for corner in 3:touched[int(indices[face+corner])]=true
 var result=previous.duplicate()
 for i in touched:
  var normal=Vector3.ZERO
  for face in incident[i]:
   var a=indices[face];var b=indices[face+1];var c=indices[face+2];normal+=(vertices[c]-vertices[a]).cross(vertices[b]-vertices[a])
  result[i]=normal.normalized()
 result=smooth_seam_normals(asset,result,touched)
 return {'normals':result,'changed':touched}
static func find(root:Node,index:int)->MeshInstance3D:
 if root==null:return null
 if root is MeshInstance3D and root.get_meta('hair_mesh_layer',-1)==index:return root
 for child in root.get_children():
  var result=find(child,index)
  if result!=null:return result
 return null
static func upload_coverage(node:MeshInstance3D,colors:PackedColorArray,changed:Dictionary)->bool:
 var mesh:ArrayMesh=node.mesh;var format=mesh.surface_get_format(0)
 if (format & Mesh.ARRAY_FORMAT_COLOR)==0:return false
 var stride=RenderingServer.mesh_surface_get_format_attribute_stride(format,colors.size());var offset=RenderingServer.mesh_surface_get_format_offset(format,colors.size(),Mesh.ARRAY_COLOR)
 if stride<4 or offset<0:return false
 var rid=mesh.get_rid().get_id();var buffer:PackedByteArray
 if node.get_meta('hair_attribute_rid',-1)==rid:buffer=node.get_meta('hair_attribute_buffer')
 else:
  buffer=RenderingServer.mesh_get_surface(mesh.get_rid(),0).get('attribute_data',PackedByteArray())
  if buffer.size()<colors.size()*stride:return false
 if changed.is_empty():return true
 var ordered=changed.keys();ordered.sort();var ranges=[];var first=int(ordered[0]);var last=first
 for index in ordered:
  if index-last>8:ranges.append(Vector2i(first,last));first=index
  last=index
  var at=offset+int(index)*stride;var color:Color=colors[index]
  buffer[at]=int(clampf(color.r*255.,0.,255.));buffer[at+1]=int(clampf(color.g*255.,0.,255.));buffer[at+2]=int(clampf(color.b*255.,0.,255.));buffer[at+3]=int(clampf(color.a*255.,0.,255.))
 ranges.append(Vector2i(first,last))
 for pair in ranges:mesh.surface_update_attribute_region(0,pair.x*stride,buffer.slice(pair.x*stride,(pair.y+1)*stride))
 node.set_meta('hair_attribute_rid',rid);node.set_meta('hair_attribute_buffer',buffer);return true
static func stroke(node:MeshInstance3D,row:Dictionary,point:Vector3,normal:Vector3,settings:Dictionary,movement:Vector3)->Dictionary:
 var started=Time.get_ticks_usec();var arrays:Array=node.get_meta('hair_layer_arrays').duplicate();var base:PackedVector3Array=node.get_meta('hair_layer_base');var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX].duplicate();var old=vertices.duplicate();var normals_:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL];var radius=float(settings.get('radius',.04));var strength=float(settings.get('strength',.5));var mode=str(settings.get('brush','Expand'));var affected={};var adjacent:Array=node.get_meta('hair_layer_neighbors')
 for i in vertices.size():
  var local_normal=normal;var local_movement=movement
  var distance_=vertices[i].distance_to(point)
  if settings.get('symmetry',true):
   var mirrored=Vector3(-point.x,point.y,point.z);var other=vertices[i].distance_to(mirrored)
   if other<distance_:distance_=other;local_normal.x=-local_normal.x;local_movement.x=-local_movement.x
  elif (vertices[i].x>.0005 if settings.get('side','Left')=='Right' else vertices[i].x<-.0005):continue
  if distance_>=radius:continue
  var weight=1.-smoothstep(0.,radius,distance_);var delta=Vector3.ZERO
  var asset_name=str(node.get_meta('hair_asset'))
  if mode not in ['Thin','Fill'] and shape_support.has(asset_name):weight*=float(shape_support[asset_name].refined_freedom[i])
  if mode=='Move':delta=local_movement*strength*weight
  elif mode=='Smooth':
   var average=Vector3.ZERO
   for j in adjacent[i]:average+=old[j]
   if not adjacent[i].is_empty():delta=(average/adjacent[i].size()-old[i])*strength*.3*weight
  elif mode=='Reset':delta=(base[i]-old[i])*clampf(strength*weight,0.,1.)
  elif mode in ['Thin','Fill']:
   var alpha=float(row.coverage.get(str(i),1.));row.coverage[str(i)]=clampf(alpha+(.15 if mode=='Fill' else -.15)*strength*weight,0.,1.);affected[i]=true;continue
  else:delta=local_normal*.002*strength*weight*(-1. if mode=='Contract' else 1.)
  vertices[i]=base[i]+(old[i]+delta-base[i]).limit_length(.3);var d=vertices[i]-base[i];row.deltas[str(i)]=[d.x,d.y,d.z];affected[i]=true
 if affected.is_empty():return {'affected':0,'ms':(Time.get_ticks_usec()-started)/1000.}
 var asset=str(node.get_meta('hair_asset'));var D=load('res://character_lab/scripts/sculpt/dense_surface.gd')
 arrays[Mesh.ARRAY_VERTEX]=vertices
 if mode in ['Thin','Fill']:
  var colors:PackedColorArray=arrays[Mesh.ARRAY_COLOR].duplicate()
  var shape_coverage:PackedColorArray=node.get_meta('hair_shape_coverage',PackedColorArray())
  for key in row.coverage:colors[int(key)].a=row.coverage[key]*(shape_coverage[int(key)].a if shape_coverage.size()==colors.size() else 1.)
  arrays[Mesh.ARRAY_COLOR]=colors
  if not upload_coverage(node,colors,affected):
   var mesh=ArrayMesh.new();mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays,[],{1.5:node.get_meta('hair_lod_indices')} if node.has_meta('hair_lod_indices') and not node.get_meta('hair_lod_indices').is_empty() else {},Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE);mesh.surface_set_material(0,node.mesh.surface_get_material(0));node.mesh=mesh
 else:
  var update=local_normals(asset,vertices,normals_,arrays[Mesh.ARRAY_INDEX],affected);arrays[Mesh.ARRAY_NORMAL]=update.normals
  D.upload_positions(node.mesh,vertices,affected);D.upload_normals(node.mesh,update.normals,update.changed);D.invalidate_skin_cache(node)
  var bounds: AABB=node.custom_aabb if node.custom_aabb.has_volume() else node.mesh.get_aabb()
  for i in affected:bounds=bounds.expand(vertices[i])
  node.custom_aabb=bounds.grow(.0001)
 var attachment:Array=node.get_meta('skin_attachment_base_arrays',arrays).duplicate()
 if mode in ['Thin','Fill']:
  attachment[Mesh.ARRAY_COLOR]=arrays[Mesh.ARRAY_COLOR]
 else:
  var unfit:PackedVector3Array=node.get_meta('hair_layer_control_base').duplicate()
  for key in row.deltas:
   var d=row.deltas[key];unfit[int(key)]+=Vector3(d[0],d[1],d[2])
  var update=local_normals(asset,unfit,attachment[Mesh.ARRAY_NORMAL],arrays[Mesh.ARRAY_INDEX],affected)
  attachment[Mesh.ARRAY_VERTEX]=unfit;attachment[Mesh.ARRAY_NORMAL]=update.normals
 node.set_meta('skin_attachment_base_arrays',attachment)
 node.set_meta('hair_layer_arrays',arrays)
 node.set_meta('live_attachment_vertices',vertices)
 if not mode in ['Thin','Fill']:
  node.set_meta('hair_layer_revision',int(node.get_meta('hair_layer_revision'))+1)
  if node.has_meta('hair_pick_grid'):node.get_meta('hair_pick_grid').update(vertices,affected)
 return {'affected':affected.size(),'ms':(Time.get_ticks_usec()-started)/1000.}

static func refine(vertices:PackedVector3Array,uv:PackedVector2Array,roots:PackedVector3Array,asset:String)->Dictionary:
 var v=PackedVector3Array();var u=PackedVector2Array();var r=PackedVector3Array()
 for index_ in topology[asset].refs.size():
  var refs=topology[asset].refs[index_]
  var p=Vector3.ZERO;var tex=Vector2.ZERO;var anchor=Vector3.ZERO
  for index in refs:p+=vertices[int(index)];tex+=uv[int(index)];anchor+=roots[int(index)]
  p/=refs.size()
  if shape_support.has(asset):
   p=Vector3.ZERO
   for entry in shape_support[asset].stencils[index_]:p+=vertices[int(entry[0])]*float(entry[1])
  v.append(p);u.append(tex/refs.size());r.append(anchor/refs.size())
 var ids=PackedInt32Array(topology[asset].indices)
 for i in range(0,ids.size(),3):var temp=ids[i+1];ids[i+1]=ids[i+2];ids[i+2]=temp
 return {'vertices':v,'uv':u,'roots':r,'indices':ids}

static func apply_skin_anchors(node:MeshInstance3D,asset:String,level:String)->void:
 initialize();var key=asset+':'+level
 if not typed_anchors.has(key):
  var data=skin_anchors[asset][level];var refs=[];var weights=[]
  for row in data.refs:refs.append(PackedInt32Array(row))
  for row in data.weights:weights.append(PackedFloat32Array(row))
  typed_anchors[key]={'refs':refs,'weights':weights}
 node.set_meta('skin_attachment_refs',typed_anchors[key].refs);node.set_meta('skin_attachment_weights',typed_anchors[key].weights)

static func update_material(node:MeshInstance3D,row:Dictionary)->void:
 if node==null or node.mesh==null:return
 node.visible=bool(row.get("enabled",true)) and float(row.thinning)<.999
 var mat=node.mesh.surface_get_material(0);var color=Color(row.color)
 if mat is ShaderMaterial:
  load('res://character_lab/scripts/grooming/hair_surface.gd').update(mat,row);return
 mat.albedo_color=load('res://character_lab/scripts/grooming/groom_builder.gd').authored_tint(color)
 mat.roughness=clampf(float(row.roughness),.25,1.)
 mat.alpha_scissor_threshold=clampf(.28+row.thinning*.6,.05,.95)
 mat.alpha_antialiasing_edge=minf(.15,mat.alpha_scissor_threshold*.65)
