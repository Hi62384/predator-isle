extends RefCounted
## Neutral contact translates coherent lip cross-sections, never projects each
## inner-sheet vertex onto an upper triangle. Expressions open the mouth later.
var data:Dictionary
var cache_indices:=PackedInt32Array()
var cache_input:=PackedVector3Array()
var cache_scale:float=-1.
var cache_offsets:Dictionary={}
var translation_weights:Dictionary={}
var profile_x:Dictionary={}
func _init():
 data=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/lip_contact_surface.json'))
 var unique={}
 for row in data.profiles:
  unique[int(row[0])]=true;translation_weights[int(row[0])]=float(row[1])
  profile_x[int(row[0])]=lerpf(float(data.sections[int(row[2])].x),float(data.sections[int(row[3])].x),float(row[4]))
 for section in data.sections:unique[int(section.upper)]=true;unique[int(section.lower)]=true
 for vi in data.get("closure_indices",[]):unique[int(vi)]=true
 cache_indices=PackedInt32Array(unique.keys())
func apply(vertices:PackedVector3Array,head_scale:float=1.)->PackedVector3Array:
 if vertices.size()!=int(data.vertex_count):return vertices
 var local=PackedVector3Array();local.resize(cache_indices.size())
 for k in cache_indices.size():local[k]=vertices[cache_indices[k]]
 if cache_scale==head_scale and cache_input==local:
  if cache_offsets.is_empty():return vertices
  var retained=vertices.duplicate()
  for vi in cache_offsets:retained[vi]+=cache_offsets[vi]
  return retained
 # Translation weights describe lip membership, not an injective closing
 # coordinate: applying opposite weighted Y shifts folded inner/outer sheets.
 # A smooth increasing Y map closes the oral band without reversing its order.
 # Away from the seam it approaches a coherent translation of each lip; the
 # 2% derivative floor keeps the thin interior sheet from collapsing flat.
 var result=vertices.duplicate();cache_offsets={}
 for vi in data.get('closure_indices',cache_indices):
  var p:Vector3=vertices[int(vi)]
  if absf(p.x)>.045*head_scale:continue
  var k=0
  while k<data.sections.size()-2 and p.x>float(data.sections[k+1].x)*head_scale:k+=1
  var a:Dictionary=data.sections[k];var b:Dictionary=data.sections[k+1]
  var t=clampf((p.x-float(a.x)*head_scale)/((float(b.x)-float(a.x))*head_scale),0.,1.)
  var upper=lerpf(vertices[int(a.upper)].y,vertices[int(b.upper)].y,t)
  var lower=lerpf(vertices[int(a.lower)].y,vertices[int(b.lower)].y,t)
  var mid=(upper+lower)*.5;var half=maxf(0.,(upper-lower)*.5);var distance=p.y-mid
  if half<.00003*head_scale or absf(distance)>.04*head_scale:continue
  var extent=minf(half,float(data.maximum_adjustment_m)*head_scale*.5)
  var shift=-extent*.98*tanh(distance/maxf(half,.0001*head_scale))
  shift*=1.-smoothstep(.012*head_scale,.04*head_scale,absf(distance))
  var z_min=minf(lerpf(vertices[int(a.upper)].z,vertices[int(b.upper)].z,t),lerpf(vertices[int(a.lower)].z,vertices[int(b.lower)].z,t))
  var fade=smoothstep(z_min-.035*head_scale,z_min-.015*head_scale,p.z)*(1.-smoothstep(.012*head_scale,.026*head_scale,absf(p.x)))
  var offset=Vector3(0.,shift*fade,0.)
  result[int(vi)]+=offset
  if offset.length_squared()>1.e-18:cache_offsets[int(vi)]=offset
 cache_input=local;cache_scale=head_scale
 return result
func translate_profiles(vertices:PackedVector3Array,_source:PackedVector3Array,_rest:PackedVector3Array,_profiles:Dictionary,_support:Dictionary,_proxy:Dictionary,values:Dictionary,head_scale:float)->PackedVector3Array:
 if vertices.size()!=int(data.vertex_count):return vertices
 var differences=[0.,0.];var totals=[0.,0.]
 for section in data.sections:
  # Each lateral lip profile has its own alignment reference. A global mean
  # caused an edit of one lip half to move the untouched opposite half.
  # The shared centre is blended below, not fed back into both side means.
  var x=float(section.x)
  if absf(x)<.003:continue
  var side=0 if x<0. else 1
  var weight=1.-smoothstep(.006,.016,absf(x))
  differences[side]+=(vertices[int(section.lower)].z-vertices[int(section.upper)].z)*weight;totals[side]+=weight
 if totals[0]<=0. or totals[1]<=0.:return vertices
 var corrections=[]
 for side in 2:corrections.append(clampf((float(differences[side])/float(totals[side])+float(values.get('lip_alignment',0.))*.006*head_scale)*.5,-.008*head_scale,.008*head_scale))
 for i in translation_weights:
  var blend=smoothstep(-.003,.003,float(profile_x.get(i,0.)))
  vertices[i].z+=lerpf(corrections[0],corrections[1],blend)*float(translation_weights[i])
 return vertices
