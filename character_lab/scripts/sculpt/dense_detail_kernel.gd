extends RefCounted
const EditLimits=preload("res://character_lab/scripts/sculpt/sculpt_limits.gd")
## Persistent welded-vertex tangent-space layers. Mesh topology and UV seams remain unchanged.
const Frames=preload('res://character_lab/scripts/grooming/groom_guides.gd')
static var data:Dictionary={}
static var representatives=PackedInt32Array()
static var neighbors:Array=[]
static var incident:Array=[]
static var duplicates:Array=[]
static var mirror=PackedInt32Array()
static func defaults()->Dictionary:return {'version':1,'active':0,'layers':[{'name':'Sculpt 1','enabled':true,'opacity':1.,'deltas':{}}]}
static func initialize()->void:
 if not data.is_empty():return
 data=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/dense_sculpt_surface.json'))
 var count=0
 for index in data.normal_vertex_map:count=maxi(count,int(index)+1)
 representatives.resize(count);representatives.fill(-1);mirror.resize(count);mirror.fill(-1)
 for i in count:neighbors.append({});incident.append([]);duplicates.append([])
 for i in data.normal_vertex_map.size():
  var w=int(data.normal_vertex_map[i]);duplicates[w].append(i)
  if representatives[w]<0:representatives[w]=i
 for i in range(0,data.indices.size(),3):
  var a=int(data.normal_vertex_map[int(data.indices[i])]);var b=int(data.normal_vertex_map[int(data.indices[i+1])]);var c=int(data.normal_vertex_map[int(data.indices[i+2])])
  incident[a].append(i);incident[b].append(i);incident[c].append(i)
  neighbors[a][b]=true;neighbors[a][c]=true;neighbors[b][a]=true;neighbors[b][c]=true;neighbors[c][a]=true;neighbors[c][b]=true
 var pairs=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/sculpt_mirror_dense.json'))
 mirror=PackedInt32Array(pairs.mirror)
static func canonical(w:int)->Vector3:
 var p=data.vertices[representatives[w]];return Vector3(p[0],p[1],p[2])
static func limit(w:int)->float:
 # Storage safety ceiling, not brush strength. Large repeated strokes remain useful.
 var p=canonical(w)
 if p.y>1.43:return .10
 if absf(p.x)>.44:return .08
 return .30
static func validate(value)->Dictionary:
 initialize()
 if not value is Dictionary or value.get('version',1)!=1 or not value.get('layers',[]) is Array:return {'ok':false,'error':'Invalid sculpt layers.'}
 if value.layers.size()<1 or value.layers.size()>8:return {'ok':false,'error':'Sculpt requires 1–8 layers.'}
 var active=value.get('active',0)
 if not (active is int or active is float) or not is_finite(float(active)):return {'ok':false,'error':'Invalid active sculpt layer.'}
 var result={'version':1,'active':clampi(int(value.get('active',0)),0,value.layers.size()-1),'layers':[]};var total=0
 for layer in value.layers:
  if not layer is Dictionary or not layer.get('deltas',{}) is Dictionary or not layer.get('enabled',true) is bool:return {'ok':false,'error':'Invalid sculpt layer data.'}
  var opacity=layer.get('opacity',1.)
  if not (opacity is int or opacity is float) or not is_finite(float(opacity)):return {'ok':false,'error':'Invalid sculpt opacity.'}
  var clean={'name':str(layer.get('name','Sculpt')).substr(0,40),'enabled':layer.get('enabled',true),'opacity':clampf(float(opacity),0.,1.),'deltas':{}}
  for key in layer.get('deltas',{}):
   if not str(key).is_valid_int() or int(key)<0 or int(key)>=representatives.size():return {'ok':false,'error':'Invalid sculpt vertex.'}
   var a=layer.deltas[key]
   if not a is Array or a.size()!=3:return {'ok':false,'error':'Invalid sculpt displacement.'}
   for n in a:
    if not (n is int or n is float) or not is_finite(float(n)):return {'ok':false,'error':'Non-finite sculpt displacement.'}
   var v=Vector3(a[0],a[1],a[2]).limit_length(limit(int(key)));clean.deltas[str(key)]=[v.x,v.y,v.z];total+=1
  result.layers.append(clean)
 if total>160000:return {'ok':false,'error':'Sculpt layer storage limit exceeded.'}
 return {'ok':true,'data':result}
static func local_sum(layers:Dictionary)->Dictionary:
 var out={}
 for layer in layers.get('layers',[]):
  if not layer.get('enabled',true):continue
  for key in layer.get('deltas',{}):
   var a=layer.deltas[key];var w=int(key);out[w]=out.get(w,Vector3.ZERO)+Vector3(a[0],a[1],a[2])*float(layer.get('opacity',1.))
 return out
static func enabled(layers:Dictionary)->bool:
 for layer in layers.get('layers',[]):
  if layer.get('enabled',true) and float(layer.get('opacity',1.))>.001 and not layer.get('deltas',{}).is_empty():return true
 return false
static func apply(vertices:PackedVector3Array,normals:PackedVector3Array,layers:Dictionary)->PackedVector3Array:
 if layers.is_empty():return vertices
 initialize();var sums=local_sum(layers)
 if sums.is_empty():return vertices
 var offsets={}
 for w in sums:offsets[w]=Frames.frame(normals[representatives[w]])*sums[w].limit_length(limit(w))
 var result=vertices.duplicate()
 for i in result.size():
  var w=int(data.normal_vertex_map[i])
  if offsets.has(w):result[i]+=offsets[w]

 return result
static func local_faces(affected:Dictionary)->Dictionary:
 var faces={}
 for w in affected:
  for face in incident[int(w)]:faces[face]=true
 return faces
static func update_normals(vertices:PackedVector3Array,previous:PackedVector3Array,affected:Dictionary)->PackedVector3Array:
 var touched={}
 for face in local_faces(affected):
  for corner in 3:touched[int(data.normal_vertex_map[int(data.indices[face+corner])])]=true
 var normals=previous.duplicate()
 for w in touched:
  var normal=Vector3.ZERO
  for face in incident[w]:
   var a=int(data.indices[face]);var b=int(data.indices[face+1]);var c=int(data.indices[face+2]);normal+=(vertices[c]-vertices[a]).cross(vertices[b]-vertices[a])
  normal=normal.normalized()
  for index in duplicates[w]:normals[index]=normal
 return normals
static func geometry_guard(before:PackedVector3Array,affected:Dictionary)->Array:
 var records=[]
 for i in local_faces(affected):
  var a=int(data.indices[i]);var b=int(data.indices[i+1]);var c=int(data.indices[i+2])
  var normal=(before[b]-before[a]).cross(before[c]-before[a]);var area=normal.length()
  if area>=1.e-10:records.append([a,b,c,normal/area,area])
 return records
static func valid_geometry(before:PackedVector3Array,after:PackedVector3Array,affected:Dictionary,prepared:Array=[],reference:PackedVector3Array=PackedVector3Array())->bool:
 var records=geometry_guard(before,affected) if prepared.is_empty() else prepared
 for row in records:
  if not reference.is_empty():
   var a=int(row[0]);var b=int(row[1]);var c=int(row[2])
   if not EditLimits.edge_allowed(reference[a],reference[b],before[a],before[b],after[a],after[b]) or not EditLimits.edge_allowed(reference[b],reference[c],before[b],before[c],after[b],after[c]) or not EditLimits.edge_allowed(reference[c],reference[a],before[c],before[a],after[c],after[a]):return false
  var fresh=(after[int(row[1])]-after[int(row[0])]).cross(after[int(row[2])]-after[int(row[0])]);var area=float(row[4])
  if fresh.length()<area*.2 or fresh.length()>area*4. or fresh.normalized().dot(row[3])<.25:return false
 return true
static func stroke(layers:Dictionary,base:PackedVector3Array,base_normals:PackedVector3Array,current:PackedVector3Array,current_normals:PackedVector3Array,point:Vector3,normal:Vector3,settings:Dictionary,movement:Vector3=Vector3.ZERO)->Dictionary:
 initialize();var active=clampi(int(layers.active),0,layers.layers.size()-1);var layer:Dictionary=layers.layers[active];var original_deltas:Dictionary=layer.deltas;var updates={};var radius=float(settings.get('radius',.04));var strength=float(settings.get('strength',.5));var mode=str(settings.get('brush','Raise'));var hardness=float(settings.get('hardness',.25))
 var candidates={};var seed=-1;var closest=INF;var brush_frame=Frames.frame(normal)
 var from:Vector3=settings.get('_stroke_from',point);var segment=point-from;var segment_squared=segment.length_squared()
 for w in settings.get('_candidates',range(representatives.size())):
  var i=representatives[w]
  var center=from+segment*clampf((current[i]-from).dot(segment)/maxf(segment_squared,.00000001),0.,1.)
  var relative=current[i]-center;var d=relative.length()/radius
  if str(settings.get('shape','Circle'))=='Square':
   var local=brush_frame.inverse()*relative;d=maxf(absf(local.x),maxf(absf(local.y),absf(local.z)))/radius
  if d>=1. or current_normals[i].dot(normal)<=-.05:continue
  candidates[w]=d
  if d<closest:closest=d;seed=w
 var chosen=candidates.keys()
 if bool(settings.get('surface_space',true)) and seed>=0:
  chosen=[];var queue=[seed];var visited={seed:true}
  while not queue.is_empty():
   var w=int(queue.pop_back());chosen.append(w)
   for n in neighbors[w]:
    if candidates.has(n) and not visited.has(n):visited[n]=true;queue.append(n)
 for w in chosen:
  var i=representatives[w];var d=float(candidates[w])
  var weight=1.-smoothstep(hardness,1.,d);weight=pow(weight,float(settings.get('falloff',1.)))
  # Feather around curved silhouettes: a binary normal cutoff left a ring
  # where repeated inflation stopped abruptly on a steep surface.
  weight*=smoothstep(-.05,.40,current_normals[i].dot(normal))
  var old_a=layer.deltas.get(str(w),[0.,0.,0.]);var old=Vector3(old_a[0],old_a[1],old_a[2]);var delta=Vector3.ZERO
  if mode=='Erase':updates[w]=old*(1.-clampf(strength*weight,0.,1.));continue
  var average=Vector3.ZERO
  if mode in ['Smooth','Relax']:
   for n in neighbors[w]:average+=current[representatives[n]]
   average/=maxi(1,neighbors[w].size());delta=(average-current[i])*strength*.3*weight
   if mode=='Relax':delta-=current_normals[i]*delta.dot(current_normals[i])
  elif mode=='Flatten':delta=-normal*(current[i]-point).dot(normal)*strength*.3*weight
  elif mode in ['Pinch','Crease']:
   delta=(point-current[i]);delta-=normal*delta.dot(normal);delta*=strength*.12*weight
   if mode=='Crease':delta-=current_normals[i]*.0015*strength*weight
  elif mode=='Move':delta=movement*strength*weight
  else:delta=current_normals[i].lerp(normal,.35).normalized()*minf(.008,radius*.12)*strength*weight*(-1. if mode=='Lower' else 1.)
  updates[w]=(old+Frames.frame(base_normals[i]).inverse()*delta).limit_length(limit(w))
 if mode in ['Raise','Lower','Move','Crease']:
  var smoothed={};var world_steps={};var old_values={};var inverse_frames={}
  for w in updates:
   var old_a=original_deltas.get(str(w),[0.,0.,0.]);var old=Vector3(old_a[0],old_a[1],old_a[2]);var frame=Frames.frame(base_normals[representatives[w]])
   old_values[w]=old;inverse_frames[w]=frame.inverse();world_steps[w]=frame*(updates[w]-old)
  for w in updates:
   var average=Vector3.ZERO
   for n in neighbors[w]:
    if world_steps.has(n):average+=world_steps[n]
   average/=maxi(1,neighbors[w].size())
   smoothed[w]=(old_values[w]+inverse_frames[w]*(world_steps[w] as Vector3).lerp(average,.25)).limit_length(limit(w))
  updates=smoothed
 updates=EditLimits.coherent_updates(updates,original_deltas,representatives,mirror,data.vertices,base,base_normals,current,point,radius,float(layer.get('opacity',1.)),bool(settings.get('symmetry',true)))
 # Only the affected welded vertices participate in layer composition and
 # safety backtracking. Do not replay every layer over the full dense mesh six
 # times per pointer sample; untouched vertex buffers remain unchanged.
 var inactive={};var frames={};var opacity=float(layer.get('opacity',1.));var candidate=current.duplicate()
 for w in updates:
  var sum_=Vector3.ZERO
  for index in layers.layers.size():
   if index==active:continue
   var other:Dictionary=layers.layers[index]
   if not other.get('enabled',true):continue
   var value=other.deltas.get(str(w),[0.,0.,0.]);sum_+=Vector3(value[0],value[1],value[2])*float(other.get('opacity',1.))
  inactive[w]=sum_;frames[w]=Frames.frame(base_normals[representatives[w]])
 var guard=geometry_guard(current,updates)
 for attempt in 6:
  var factor=pow(.5,attempt);var accepted={}
  for w in updates:
   var old=original_deltas.get(str(w),[0.,0.,0.]);var a=Vector3(old[0],old[1],old[2]).lerp(updates[w],factor);accepted[str(w)]=[a.x,a.y,a.z]
   var offset:Vector3=frames[w]*(inactive[w]+a*opacity).limit_length(limit(w))
   for index in duplicates[w]:candidate[index]=base[index]+offset
  if valid_geometry(current,candidate,updates,guard,base):
   var out=layers.duplicate();out.layers=layers.layers.duplicate();var edited=layer.duplicate();edited.deltas=original_deltas.duplicate();edited.deltas.merge(accepted,true);out.layers[active]=edited
   return {'ok':true,'data':out,'affected':updates.size(),'changed_welds':updates,'attenuation':factor,'vertices':candidate}
 return {'ok':false,'data':layers,'affected':0,'error':'Stroke rejected to protect local triangles.'}
static func region(w:int)->String:
 var p=canonical(w);var x=absf(p.x)
 if p.y>1.43:return 'Head'
 if x>.44:return 'Hands'
 if x>.215 and p.y>.85:return 'Arms'
 if p.y>1.30 and x<.1:return 'Neck'
 if p.y<.14:return 'Feet'
 if p.y<.81:return 'Legs'
 if p.y<1.04:return 'Pelvis'
 return 'Torso'
static func mirror_layer(layer:Dictionary,normals:PackedVector3Array,from_left:bool)->void:
 initialize();var entries=layer.deltas.duplicate(true)
 for key in entries:
  var w=int(key);var p=canonical(w)
  if (p.x>0.)!=from_left or mirror[w]<0:continue
  var values=entries[key];var world=Frames.frame(normals[representatives[w]])*Vector3(values[0],values[1],values[2]);world.x=-world.x;var other=mirror[w];var local=Frames.frame(normals[representatives[other]]).inverse()*world
  layer.deltas[str(other)]=[local.x,local.y,local.z]
