extends RefCounted
const C=preload('res://character_lab/scripts/accessories/components.gd')
const N=preload('res://character_lab/scripts/accessories/necklace.gd')
static func outer_query(fit:Dictionary):
 if fit.has('clothed_surface_query'):return fit.clothed_surface_query
 var faces=PackedVector3Array();var sources=[fit.get('visible_arrays',fit.arrays)];sources.append_array(fit.get('garment_arrays',[]))
 for arrays in sources:
  var points:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var ids=arrays[Mesh.ARRAY_INDEX]
  if ids==null or ids.is_empty():faces.append_array(points)
  else:
   for i in ids:faces.append(points[i])
 var query=load('res://character_lab/scripts/surface_query.gd').from_faces(faces);fit.clothed_surface_query=query;return query
static func surface(point:Vector3,direction:Vector3,query,clearance:float)->Vector3:
 var hit:Dictionary=query.intersect_segment(point+direction*.12,point-direction*.10)
 return hit.position+direction*clearance if not hit.is_empty() else point+direction*clearance
static func build(item:Dictionary,fit:Dictionary,parts:Array=[])->Dictionary:
 var p:Dictionary=item.parameters;var detail=int(item.detail);var bone=int(fit.neck_binding);var steps=[48,72,96][detail];var query=outer_query(fit);var collar=p.construction=='Decorative collar';var length_=30. if collar else float(p.length_cm);var thick=float(p.thickness)*.001;var clear=float(p.clearance)*.001+thick;var fold=float(p.fold_depth)*.001;var width=float(p.width)*.001
 var path=N.drape({'length_cm':length_,'drop_bias':1.,'neck_height':p.neck_height,'clearance':p.clearance,'thickness':p.thickness},fit);var count=int(p.wraps) if p.construction=='Loop scarf' else 1;var groups={'Wrap':[],'Tails':[],'Trim':[],'Clasp':[]};var edge_paths=[]
 for layer in count:
  var rows=[]
  for j in 9:
   var across=float(j)/8.-.5;var row=[]
   for i in steps+1:
    var t=float(i)/steps;var point=N.sample(path,t);var angle=TAU*t;var radial=point-Vector3(fit.neck_center.x,point.y,fit.neck_center.z);var out=Vector3.BACK if radial.z>=0. else radial.normalized();point.y+=across*width-layer*width*.38
    var relief=fold*(.6+.4*sin(across*PI*2.+angle*int(p.fold_count)))*sin(float(j)/8.*PI)
    var flare=float(p.collar_flare)*absf(across)*width*.25 if collar else 0.
    row.append(surface(point,out,query,clear+layer*thick+relief+flare))
   rows.append(row)
  if parts.is_empty() or 'Wrap' in parts:groups.Wrap.append(C.physical_uv(C.shell_grid(rows,thick,bone,true,true)))
  edge_paths.append(rows[0]);edge_paths.append(rows[-1])
 if p.tails and not collar:
  for sign_ in [-1.,1.]:
   var start=N.sample(path,.04 if sign_>0. else .96);var tail_length=maxf(.025,float(p.tail_length)*.001+sign_*float(p.tail_stagger)*.0005);var rows=[]
   for j in 9:
    var row=[];var u=float(j)/8.-.5
    for i in 33:
     var t=float(i)/32.;var point=start+Vector3(sign_*float(p.tail_spread)*.001*t+u*float(p.tail_width)*.001,-tail_length*t,0);var relief=fold*(.7+.3*sin(u*PI*4.+t*5.))*sin(t*PI)
     row.append(surface(point,Vector3.BACK,query,clear+relief+.001))
    rows.append(row)
   if parts.is_empty() or 'Tails' in parts:groups.Tails.append(C.physical_uv(C.shell_grid(rows,thick,bone,false,true)))
   edge_paths.append(rows[0]);edge_paths.append(rows[-1])
 if p.trim and (parts.is_empty() or 'Trim' in parts):
  for path_ in edge_paths:groups.Trim.append(C.sweep(PackedVector3Array(path_),float(p.trim_width)*.0005,bone,'Round',0))
 if p.clasp and (parts.is_empty() or 'Clasp' in parts):
  var center=surface(path[0],Vector3.BACK,query,clear+fold+.002);var size_=float(p.clasp_size)*.0005;var loop=PackedVector3Array()
  for i in 33:
   var a=TAU*i/32.;loop.append(center+Vector3(signf(cos(a))*pow(absf(cos(a)),.35)*size_,signf(sin(a))*pow(absf(sin(a)),.35)*size_*.65,0))
  groups.Clasp.append(C.sweep(loop,.001,bone,'Round',detail));groups.Clasp.append(C.sweep(PackedVector3Array([center-Vector3(0,size_*.65,0),center+Vector3(0,size_*.65,.001)]),.0007,bone,'Round',detail))
 var result={}
 for part in groups:
  if parts.is_empty() or part in parts:result[part]=C.merge(groups[part]) if not groups[part].is_empty() else null
 return result
