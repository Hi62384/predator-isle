extends RefCounted
## Two continuous fitted patches meet everywhere except the two eye apertures.
## The openings are absent geometry with closed thickness walls, never dark decals.
const C=preload('res://character_lab/scripts/accessories/components.gd')
const H=preload('res://character_lab/scripts/accessories/head_surface_fit.gd')
const Cache=preload('res://character_lab/scripts/accessories/mask_surface_cache.gd')
const SURFACE_KEYS=['construction', 'width', 'height', 'depth', 'thickness', 'nose_contour', 'cheek_contour', 'chin_coverage', 'jaw_coverage', 'upper_edge', 'lower_edge', 'side_curve', 'smoothness', 'eye_width', 'eye_opening', 'eye_height', 'eye_shape', 'eye_tilt']
static func build(item:Dictionary,fit:Dictionary,parts:Array=[])->Dictionary:
 var ticket=Cache.request(fit,'full_face',item,SURFACE_KEYS)
 fit=fit.duplicate();fit.head_surface_context=H.context(fit)
 var p:Dictionary=item.parameters;var detail=int(item.detail);var bone=int(fit.head_binding);var ey=float(fit.eye_y);var half_width=float(p.width)*.0005
 var centers=[];var radii=[]
 for eye in fit.eyes:
  centers.append(Vector2(eye.x,eye.y+float(p.eye_height)*.001));radii.append(Vector2(float(p.eye_width)*.0005,float(p.eye_opening)*.0005));half_width=maxf(half_width,absf(eye.x)+float(p.eye_width)*.0005+.006)
 var steps=[40,56,72][detail];var bands=[8,12,16][detail];var xs=[]
 for i in steps+1:xs.append(lerpf(-half_width,half_width,float(i)/steps))
 # Aperture tips are exact shared vertices: no grid-cell jaggedness or filled sockets.
 for i in centers.size():
  for t in [-1.,-.95,-.8,-.6,-.3,0.,.3,.6,.8,.95,1.]:xs.append(centers[i].x+radii[i].x*t)
 xs.sort();var unique=[]
 for x in xs:
  if unique.is_empty() or absf(x-unique[-1])>.000001:unique.append(x)
 xs=unique
 var grids=[];var outer_paths=[];var inner_paths=[]
 if ticket.value.is_empty():
  for upper in [false,true]:
   var rows=[]
   for j in bands+1:
    var t=float(j)/bands;var row=PackedVector3Array()
    for x in xs:
     var nearest_eye=0 if x<0. else 1;var offset=(x-centers[nearest_eye].x)/radii[nearest_eye].x;var influence=1.-smoothstep(1.,1.65,absf(offset));var seam=ey+(centers[nearest_eye].y-ey+clampf(offset,-1.,1.)*float(p.eye_tilt)*.001)*influence;var opening=0.
     for k in centers.size():
      var u=(x-centers[k].x)/radii[k].x
      if absf(u)<=1.00001:
       var almond=pow(maxf(0.,1.-u*u),lerpf(.5,1.,float(p.eye_shape)));opening=almond*radii[k].y;seam=centers[k].y+u*float(p.eye_tilt)*.001
       break
     var edge_y=seam+(opening if upper else -opening);var normalized=x/half_width;var height=float(p.height)*.001
     var outer_y=ey-.035+height*.5+float(p.upper_edge)*.001*(1.-normalized*normalized) if upper else ey-.035-height*.5-float(p.chin_coverage)*.001+float(p.lower_edge)*.001*(1.-normalized*normalized)
     if p.construction=='Decorative eye mask':outer_y=ey+maxf(.025,height*.25) if upper else ey-maxf(.023,height*.2)
     var y=lerpf(edge_y,outer_y,t);var px=x*lerpf(1.,lerpf(float(p.jaw_coverage),1.,smoothstep(ey-.11,ey-.03,y)),t)
     row.append(_surface(Vector2(px,y),fit,p))
    rows.append(row)
   for pass_ in 3:
    var next=rows.duplicate(true)
    for j in range(1,bands):
     for i in range(1,xs.size()-1):next[j][i].z=lerpf(rows[j][i].z,(rows[j][i-1].z+rows[j][i+1].z+rows[j-1][i].z+rows[j+1][i].z)*.25,float(p.smoothness)*.6)
    rows=next
   for row in rows:
    for i in row.size():
     var floor=H.front_min(row[i],fit,fit.head_surface_context,float(p.thickness)*.001+.002,true)
     if is_finite(floor):row[i].z=maxf(row[i].z,floor)
   rows=H.envelope(rows,.0015,float(p.thickness)*.001,fit,fit.head_surface_context,false)
   grids.append({'rows':rows,'reverse':upper});outer_paths.append(rows[-1]);inner_paths.append(rows[0])
  # Outside actual eye openings the two patches share one bridge seam.
  for i in xs.size():
   var a:Vector3=grids[0].rows[0][i];var b:Vector3=grids[1].rows[0][i]
   if absf(a.y-b.y)<.000001:
    var merged=a if a.z>b.z else b;grids[0].rows[0][i]=merged;grids[1].rows[0][i]=merged
  Cache.store_surface(fit,ticket,{'grids':grids,'outer_paths':outer_paths,'inner_paths':inner_paths})
 else:
  grids=ticket.value.grids;outer_paths=ticket.value.outer_paths;inner_paths=ticket.value.inner_paths
 var out={}
 if parts.is_empty() or 'Body' in parts:out.Body=H.radial_shell_grids(grids,float(p.thickness)*.001,fit,bone)
 var edges=[];var lenses=[];var ornaments=[]
 for k in centers.size():
  var path=PackedVector3Array();var center=centers[k];var radius=radii[k]
  var span=[]
  for i in xs.size():
   if absf(float(xs[i])-center.x)<=radius.x+.000001:span.append(i)
  for i in span:path.append(grids[0].rows[0][i])
  span.reverse()
  for i in span:path.append(grids[1].rows[0][i])
  if not path.is_empty():path.append(path[0])
  if p.edge_binding:edges.append(C.sweep(path,.0012,bone,'Round',detail))
  if p.eye_lenses:
   var lens_center=Vector3.ZERO
   for i in path.size()-1:lens_center+=path[i]
   lens_center/=float(path.size()-1);lenses.append(C.sheet(path,lens_center,float(p.lens_thickness)*.001,float(p.lens_curve)*.001,bone))
 if p.edge_binding:
  var perimeter=PackedVector3Array();perimeter.append_array(outer_paths[0]);var reversed=outer_paths[1].duplicate();reversed.reverse();perimeter.append_array(reversed);perimeter.append(perimeter[0]);edges.append(C.sweep(perimeter,.0012,bone,'Round',detail))
 if p.ornaments:
  for sign_ in [-1.,1.]:
   for i in int(p.ornament_count):
    var t=float(i)/maxf(float(p.ornament_count)-1.,1.);var xy=Vector2(sign_*lerpf(.018,half_width*.78,t),ey+lerpf(.045,.012,t));var point=_surface(xy,fit,p)
    ornaments.append(C.ellipsoid(point+Vector3(0,0,.001),Vector3.ONE*float(p.ornament_size)*.0005,bone,detail))
 if parts.is_empty() or 'Edges' in parts:out.Edges=C.merge(edges) if not edges.is_empty() else null
 if parts.is_empty() or 'Lenses' in parts:out.Lenses=C.merge(lenses) if not lenses.is_empty() else null
 if parts.is_empty() or 'Ornaments' in parts:out.Ornaments=C.merge(ornaments) if not ornaments.is_empty() else null
 if parts.is_empty() or 'Bridge' in parts:
  var path=PackedVector3Array()
  for i in 13:path.append(_surface(Vector2(0,ey+lerpf(-.035,.035,float(i)/12.)),fit,p)+Vector3(0,0,.001))
  out.Bridge=C.sweep(path,.001,bone,'Flat',detail) if p.nose_bridge else null
 if parts.is_empty() or 'Seams' in parts:out.Seams=null
 return out
static func _surface(xy:Vector2,fit:Dictionary,p:Dictionary)->Vector3:
 # Body UV/cage seams can reject an exact center-line ray and return rear skull.
 # Use a tiny frontal neighborhood, never a far-side hit, for the fitted shell.
 var z=-INF
 for offset in [0.,-.0006,.0006]:
  var hit:Dictionary=fit.get('visible_query',fit.query).intersect_segment(Vector3(xy.x+offset,xy.y,.5),Vector3(xy.x+offset,xy.y,float(fit.center.z)+.018))
  if not hit.is_empty():z=maxf(z,float(hit.position.z))
 if not is_finite(z):
  var hit=H.radial_hit(Vector3(xy.x,xy.y,float(fit.front)),fit,fit.head_surface_context,false)
  if not hit.is_empty():xy=Vector2(hit.position.x,hit.position.y);z=hit.position.z
  else:z=float(fit.front)-.02
 var nose=exp(-pow(xy.x/.025,2.))*exp(-pow((xy.y-float(fit.eye_y)+.028)/.04,2.))
 var cheek=exp(-pow((absf(xy.x)-.047)/.025,2.))*exp(-pow((xy.y-float(fit.eye_y)+.035)/.04,2.))
 z+=maxf(float(p.depth)*.001,float(p.thickness)*.001+.002)+float(p.nose_contour)*nose*.003+float(p.cheek_contour)*cheek*.006-float(p.side_curve)*pow(clampf(absf(xy.x)/.09,0.,1.),3.)*.004
 return Vector3(xy.x,xy.y,z)
