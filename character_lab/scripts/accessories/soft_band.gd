extends RefCounted
## Fitted soft band with explicit dense skin roots and full-width clearance.
## Ordinary shared-skeleton transport remains authoritative; posed clavicle
## folds are not solved by the neutral shell or interpolated weights alone.
const C=preload('res://character_lab/scripts/accessories/components.gd')
const H=preload('res://character_lab/scripts/accessories/head_surface_fit.gd')
const F=preload('res://character_lab/scripts/accessories/fine_fit.gd')
const Q=preload('res://character_lab/scripts/surface_query.gd')
static func _normal(hit:Dictionary,outward:Vector3)->Vector3:
 var normal:Vector3=hit.get('normal',outward).normalized()
 return -normal if normal.dot(outward)<0. else normal
static func _clear_trim(line:PackedVector3Array,radius:float,clearance:float,bone:int,detail:int,fit:Dictionary,ctx:Dictionary)->Dictionary:
 # A round trim extends beyond its centerline both vertically and inward.
 # Low-quality skin can bridge the dense support with a larger chord; fit the
 # actual swept surface cells, moving whole stations so the profile stays round.
 var mesh:ArrayMesh
 for pass_ in 4:
  mesh=C.sweep(line,radius,bone,'Round',detail)
  var arrays=mesh.surface_get_arrays(0);var points:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var uv:PackedVector2Array=arrays[Mesh.ARRAY_TEX_UV];var ids:PackedInt32Array=arrays[Mesh.ARRAY_INDEX];var probes=[]
  for i in points.size():probes.append([points[i],float(uv[i].y)*.05])
  for at in range(0,ids.size(),3):
   var a=ids[at];var b=ids[at+1];var c=ids[at+2]
   probes.append([(points[a]+points[b]+points[c])/3.,float(uv[a].y+uv[b].y+uv[c].y)/60.])
   for pair in [[a,b],[b,c],[c,a]]:probes.append([(points[pair[0]]+points[pair[1]])*.5,float(uv[pair[0]].y+uv[pair[1]].y)*.025])
  var lengths=PackedFloat32Array([0.]);var count=line.size()-1;var delta=PackedVector3Array();delta.resize(count);var largest=0.
  for i in range(1,line.size()):lengths.append(lengths[-1]+line[i].distance_to(line[i-1]))
  for sample in probes:
   var point:Vector3=sample[0];var hit=H.radial_hit(point,fit,ctx,false)
   if hit.is_empty():continue
   var radial=(point-Vector3(fit.center.x,point.y,fit.center.z)).normalized();var n=_normal(hit,radial);var push=clearance-(point-hit.position).dot(n)
   if push<=.00002:continue
   largest=maxf(largest,push);var lo=0;var hi=count
   while hi-lo>1:
    var mid=(lo+hi)/2
    if lengths[mid]<=float(sample[1]):lo=mid
    else:hi=mid
   var move=n*(push+.00005)
   for station in [lo,(lo+1)%count]:
    if move.length_squared()>delta[station].length_squared():delta[station]=move
  if largest<=.00002:return {'mesh':mesh,'line':line}
  for i in count:line[i]+=delta[i]
  line[-1]=line[0]
 return {'mesh':C.sweep(line,radius,bone,'Round',detail),'line':line}
static func build(item:Dictionary,fit:Dictionary,parts:Array=[])->Dictionary:
 if item.family=='Blindfold':return load('res://character_lab/scripts/accessories/blindfold.gd').build(item,fit,parts)
 var p:Dictionary=item.parameters;var bone=int(fit.neck_binding);var center:Vector3=fit.neck_center;center.y+=float(p.height)*.001
 var width=float(p.width)*.001;var thick=float(p.thickness)*.001;var clearance=float(p.clearance)*.001;var query=fit.get('visible_query',fit.query)
 var authored=not fit.get('fine',{}).is_empty();var support_snapshot={};var support_bins={}
 if authored:
  support_snapshot=fit.fine.duplicate();support_snapshot.base=fit.fine.current;support_snapshot.normals=fit.fine.current_normals
  if not fit.fine.has('current_surface_query'):
   var faces=PackedVector3Array()
   for id in fit.fine.indices:faces.append(fit.fine.current[id])
   fit.fine.current_surface_query=Q.from_faces(faces)
  query=fit.fine.current_surface_query
  for index in fit.fine.representatives:
   var key=Vector3i((fit.fine.current[index]/.012).floor())
   if not support_bins.has(key):support_bins[key]=[]
   support_bins[key].append(index)
 var supports=[]
 var steps=[64,80,112][int(item.detail)];var bands=maxi(8,ceili(width/.005));var rows=[];var local=fit.duplicate();local.center=Vector3(center.x,fit.center.y,center.z);var ctx={'skin':query,'hair':null,'supports':[]}
 # Low display quality can bridge the full surface with a different chord.
 # Keep the actual visible skin as an additional shell-clearance support;
 # attachment roots still belong to real full-resolution dense triangles.
 if authored and fit.get('visible_arrays',[]).size()>Mesh.ARRAY_VERTEX and fit.visible_arrays[Mesh.ARRAY_VERTEX].size()!=fit.fine.current.size():ctx.supports.append(fit.get('visible_query',fit.query))
 for j in bands+1:
  var u=float(j)/bands;var origin=center+Vector3.UP*(u-.5)*width;var row=[];var support_row=[]
  for i in steps+1:
   var a=TAU*i/steps;var direction=Vector3(cos(a),0,sin(a));var hit:Dictionary=query.intersect_segment(origin+direction*.35,origin);var point:Vector3=hit.get('position',origin+direction*.055)
   var fold=float(p.fold_depth)*.001*sin(u*PI)*(.6+.4*sin(a*int(p.fold_count)+u*4.))
   # Horizontal clearance nearly vanishes against upward-facing clavicles.
   # Offset in the actual support normal before the full-cell thickness guard.
   row.append(point+_normal(hit,direction)*(clearance+thick+fold))
   var binding={}
   if authored and not hit.is_empty():
    # The conditioned BVH hit can land a few ulps beyond a dense edge.
    # Use the closest point ON that real triangle rather than extrapolated
    # paint barycentrics, then retain explicit nonnegative normalized weights.
    var at=int(hit.face_index)*3;var ids:PackedInt32Array=fit.fine.indices.slice(at,at+3);var vertices:PackedVector3Array=fit.fine.current
    var bary=F._closest_barycentric(hit.position,vertices[ids[0]],vertices[ids[1]],vertices[ids[2]])
    bary=Vector3(maxf(0.,bary.x),maxf(0.,bary.y),maxf(0.,bary.z));bary/=maxf(bary.x+bary.y+bary.z,1.e-20)
    var root=vertices[ids[0]]*bary.x+vertices[ids[1]]*bary.y+vertices[ids[2]]*bary.z
    binding={'refs':ids,'weights':PackedFloat32Array([bary.x,bary.y,bary.z]),'triangle':int(hit.face_index),'position':root,'normal':_normal(hit,direction)}
   support_row.append(binding)
  row[-1]=row[0];support_row[-1]=support_row[0];rows.append(row);supports.append(support_row)
 rows=H.envelope(rows,clearance,thick,local,ctx,false)
 for row in rows:row[-1]=row[0]
 var out={}
 if parts.is_empty() or 'Fabric' in parts:
  out.Fabric=C.physical_uv(H._radial_shell(rows,thick,local,bone,false))
  if authored:
   var map={}
   for j in rows.size():
    for i in rows[j].size():
     var point:Vector3=rows[j][i];var radial=(point-Vector3(center.x,point.y,center.z)).normalized()
     for vertex in [point,point-radial*thick]:map[Vector3i((vertex/.000001).round())]=supports[j][i]
   out.Fabric.set_meta('authored_fine_support',map)
 if parts.is_empty() or 'Trim' in parts:
  var trims=[];var trim_support={}
  if p.trim:
   var radius=float(p.trim_width)*.0005
   for row_id in [0,rows.size()-1]:
    var source=rows[row_id];var line=PackedVector3Array()
    for point in source:
     var hit=H.radial_hit(point,local,ctx,false);var radial=(point-Vector3(center.x,point.y,center.z)).normalized()
     # The trim's inner edge stays at the same clearance as the fabric, even
     # when its radius exceeds the cloth thickness; no detached floating rim.
     line.append(point+_normal(hit,radial)*maxf(0.,radius-thick))
    line[-1]=line[0];var cleared=_clear_trim(line,radius,clearance,bone,int(item.detail),local,ctx);line=cleared.line;var trim:ArrayMesh=cleared.mesh;trims.append(trim)
    if authored:
     var cache={}
     for vertex in trim.surface_get_arrays(0)[Mesh.ARRAY_VERTEX]:
      var nearest=INF;var segment=0;var along=0.
      for i in line.size()-1:
       var edge=line[i+1]-line[i];var t=clampf((vertex-line[i]).dot(edge)/maxf(edge.length_squared(),1.e-20),0.,1.);var distance_=vertex.distance_squared_to(line[i]+edge*t)
       if distance_<nearest:nearest=distance_;segment=i;along=t
      var a:Dictionary=supports[row_id][segment];var b:Dictionary=supports[row_id][segment+1]
      if a.is_empty() or b.is_empty():continue
      var target:Vector3=a.position.lerp(b.position,along);var normal:Vector3=a.normal.lerp(b.normal,along).normalized();var key=hash([segment,snappedf(along,.001)])
      if not cache.has(key):cache[key]=F._binding(target,normal,support_snapshot,support_bins)
      trim_support[Vector3i((vertex/.000001).round())]=cache[key]
  out.Trim=C.merge(trims) if not trims.is_empty() else null
  if out.Trim!=null:
   out.Trim.set_meta('protected_thickness_shell',true)
   if authored:out.Trim.set_meta('authored_fine_support',trim_support)
 return out
