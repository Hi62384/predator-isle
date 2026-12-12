extends RefCounted
static var authored={}
static func prepare(asset:String,arrays:Array,roots:PackedVector3Array,layer:int)->Dictionary:
 if authored.is_empty():authored=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/accessories/hair_bundle_anchors.json'))
 if not authored.has(asset):return {}
 var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var sections=[]
 for refs in authored[asset].sections:
  var center=Vector3.ZERO;var root=Vector3.ZERO;var points=[];var coverage=0.;var colors=arrays[Mesh.ARRAY_COLOR]
  for id in refs:
   if int(id)>=vertices.size():return {}
   center+=vertices[int(id)];root+=roots[int(id)] if int(id)<roots.size() else vertices[int(id)];points.append(vertices[int(id)]);coverage+=float(colors[int(id)].a) if colors!=null and int(id)<colors.size() else 1.
  center/=refs.size();root/=refs.size();sections.append({'center':center,'root':root,'points':points,'coverage':coverage/refs.size()})
 # Stable centerline: individual card sampling must not steer the ring frame.
 # Smooth centers, then recompute the envelope against every original marker.
 for pass_ in 3:
  var centers=[]
  for i in sections.size():
   centers.append(sections[i].center if i==0 or i==sections.size()-1 else (sections[i-1].center+sections[i].center*2.+sections[i+1].center)*.25)
  for i in sections.size():sections[i].center=centers[i]
 var length_=0.
 for i in sections.size():
  var current:Dictionary=sections[i];var axis=(sections[mini(i+1,sections.size()-1)].center-sections[maxi(i-1,0)].center).normalized();var x=axis.cross(Vector3.BACK).normalized()
  if x.length_squared()<.1:x=axis.cross(Vector3.RIGHT).normalized()
  var y=axis.cross(x).normalized();var rx=.001;var ry=.001
  for point in current.points:rx=maxf(rx,absf((point-current.center).dot(x)));ry=maxf(ry,absf((point-current.center).dot(y)))
  var enclosing=1.
  for point in current.points:
   var delta=point-current.center;enclosing=maxf(enclosing,sqrt(pow(delta.dot(x)/rx,2)+pow(delta.dot(y)/ry,2)))
  rx*=enclosing;ry*=enclosing
  if i>0:length_+=current.center.distance_to(sections[i-1].center)
  current.axis=axis;current.x=x;current.y=y;current.rx=rx;current.ry=ry;current.distance=length_;current.erase('points')
 return {'asset':asset,'layer':layer,'sections':sections,'length':length_}
static func choose(item:Dictionary,fit:Dictionary)->Dictionary:
 var target=str(item.parameters.get('target','Auto'));
 if item.parameters.get('construction','')=='Hair sticks':target='Bun'
 var selected=int(item.parameters.get('hair_layer',0))
 for bundle in fit.get('hair_bundles',[]):
  if selected>0 and int(bundle.layer)!=selected-1:continue
  if bundle.asset=='bun' and target!='Bun':continue
  if (target=='Bun' and bundle.asset=='bun') or target=='Auto' or (target=='Tied ponytail' and bundle.asset=='ponytail') or (target=='Braid' and bundle.asset=='braid'):return bundle
 return {}
static func sample(bundle:Dictionary,t:float)->Dictionary:
 var scaled=clampf(t,0.,1.)*(bundle.sections.size()-1);var index=mini(int(scaled),bundle.sections.size()-2);var blend=scaled-index;var a:Dictionary=bundle.sections[index];var b:Dictionary=bundle.sections[index+1];var out={}
 for key in ['center','root','axis','x','y']:out[key]=a[key].lerp(b[key],blend)
 for key in ['rx','ry','distance','coverage']:out[key]=lerpf(float(a[key]),float(b[key]),blend)
 out.axis=out.axis.normalized();out.x=out.x.normalized();out.y=out.axis.cross(out.x).normalized();return out
static func root_for(point:Vector3,item:Dictionary,fit:Dictionary)->Vector3:
 var bundle=choose(item,fit)
 if bundle.is_empty():return fit.center
 var best=INF;var root:Vector3=bundle.sections[0].root
 for section in bundle.sections:
  var distance_=point.distance_squared_to(section.center)
  if distance_<best:best=distance_;root=section.root
 return root
static func sample_distance(bundle:Dictionary,distance_:float)->Dictionary:
 var index=0
 while index<bundle.sections.size()-2 and bundle.sections[index+1].distance<distance_:index+=1
 var a:Dictionary=bundle.sections[index];var b:Dictionary=bundle.sections[index+1];var t=(distance_-a.distance)/maxf(b.distance-a.distance,.00001)
 return sample(bundle,(index+clampf(t,0.,1.))/(bundle.sections.size()-1))

static func prepare_bun(arrays:Array,roots:PackedVector3Array,layer:int)->Dictionary:
 if authored.is_empty():authored=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/accessories/hair_bundle_anchors.json'))
 var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var colors=arrays[Mesh.ARRAY_COLOR];var points=[];var root=Vector3.ZERO;var count=0
 for index in authored.get('bun',{}).get('vertices',[]):
  var id=int(index)
  if id>=vertices.size() or (colors!=null and id<colors.size() and colors[id].a<.1):continue
  points.append(vertices[id]);root+=roots[id] if id<roots.size() else vertices[id];count+=1
 if count==0:return {}
 var box=AABB(points[0],Vector3.ZERO)
 for point in points:box=box.expand(point)
 root/=count
 # Derived from the actual gathered knot, including local hair sculpt edits.
 var center=box.get_center();center.z=box.position.z+box.size.z*.18
 var section={'center':center,'root':root,'axis':Vector3.DOWN,'x':Vector3.RIGHT,'y':Vector3.BACK,'rx':box.size.x*.5,'ry':box.size.z*.5,'distance':0.,'coverage':1.}
 var other=section.duplicate();other.center+=Vector3.DOWN*.001;other.distance=.001
 return {'asset':'bun','layer':layer,'sections':[section,other],'length':.001,'bounds':box}
