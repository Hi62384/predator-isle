extends RefCounted
## Fitted decorative nail plates, not changes to the underlying hand mesh.
const C=preload('res://character_lab/scripts/accessories/components.gd')
const R=preload('res://character_lab/scripts/accessories/rings.gd')
static func build(item:Dictionary,fit:Dictionary,parts:Array=[])->Dictionary:
 var out={};var detail=int(item.detail);var columns=[12,18,24][detail];var names=['Thumb','Index','Middle','Ring','Little'];var query=fit.get('visible_query',fit.query)
 for side in (['Left','Right'] if item.symmetrical else [item.side]):
  var p:Dictionary=item.parameters.duplicate();p.merge(item.side_parameters.get(side.to_lower(),{}),true);var selected=range(1,6) if p.finger=='All' else [names.find(p.finger)+1]
  var groups={'Plate':[],'Trim':[],'Stones':[]}
  for number in selected:
   var key=str(number)+side.left(1)
   if not fit.fingertips.has(key):continue
   var digit:Dictionary=fit.fingertips[key];var axis:Vector3=(digit.b-digit.a).normalized();var dorsal:Vector3=(digit.normal-axis*axis.dot(digit.normal)).normalized();var lateral=axis.cross(dorsal).normalized();var bone=int(digit.bone);var bed=float(p.length)*.01*digit.a.distance_to(digit.b);var extension=float(p.extension)*.001;var center:Vector3=digit.b-axis*bed*.5
   var radii=[]
   for sign_ in [-1.,1.]:
    var hit:Dictionary=query.intersect_segment(center,center+lateral*sign_*.03)
    if hit.is_empty():hit=query.intersect_segment(center+lateral*sign_*.03,center)
    radii.append(center.distance_to(hit.position) if not hit.is_empty() else .006)
   var natural_width=maxf(.004,radii[0]+radii[1]);var width=natural_width*float(p.width)*.01;var rows=[];var edge=PackedVector3Array();var ridge=[]
   for j in 9:
    var u=float(j)/8.-.5;var row=[]
    for i in columns+1:
     var t=float(i)/columns;var along=-bed*.5+t*(bed+extension);var shape=1.
     if p.profile=='Rounded':shape=pow(maxf(.02,sin(PI*clampf(t,.025,.975))),.18)
     elif p.profile=='Almond':shape=pow(maxf(.02,sin(PI*clampf(t,.025,.975))),.5)
     elif p.profile=='Pointed':shape=lerpf(.9,.04,pow(t,1.4))
     else:shape=lerpf(.82,1.,smoothstep(0.,.2,t))
     var across=u*width*shape;var projected=center+axis*clampf(along,-bed*.5,bed*.5)+lateral*clampf(across,-natural_width*.43,natural_width*.43)
     var hit:Dictionary=query.intersect_segment(projected+dorsal*.03,projected-dorsal*.02)
     var height=(hit.position-projected).dot(dorsal) if not hit.is_empty() else natural_width*.35
     var point=center+axis*along+lateral*across+dorsal*(height+float(p.clearance)*.001+float(p.thickness)*.001+float(p.curvature)*width*.24*(1.-pow(u*2.,2.)))
     # Free edge extends the fitted plate and gently curls, never ray-projects
     # onto a neighboring finger beyond the selected fingertip.
     point-=dorsal*pow(maxf(0.,along-bed*.5)/maxf(extension,.001),2.)*extension*float(p.curvature)*.12
     row.append(point)
    rows.append(row)
   if parts.is_empty() or 'Plate' in parts:groups.Plate.append(C.shell_grid(rows,float(p.thickness)*.001,bone,false,false))
   if p.edge_trim and (parts.is_empty() or 'Trim' in parts):
    edge.append_array(PackedVector3Array(rows[0]));for j in range(1,9):edge.append(rows[j][-1])
    for i in range(columns-1,-1,-1):edge.append(rows[-1][i])
    for j in range(7,-1,-1):edge.append(rows[j][0])
    groups.Trim.append(C.sweep(edge,float(p.trim_thickness)*.0005,bone,'Round',detail))
   if p.gems and (parts.is_empty() or 'Stones' in parts):
    for i in int(p.gem_count):
     var fraction=clampf(.5+(i-(float(p.gem_count)-1.)*.5)*float(p.gem_spacing)*.001/maxf(bed+extension,.001),.12,.88);var index=mini(columns-1,int(fraction*columns));var base:Vector3=rows[4][index].lerp(rows[4][index+1],fraction*columns-index);var size_=float(p.gem_size)*.0005;var orient=Basis(lateral,axis,dorsal).orthonormalized()
     groups.Stones.append(R._transform(C.ellipsoid(Vector3.ZERO,Vector3(size_,size_*(1.5 if p.gem_shape=='Oval' else 1.),size_*.5),bone,0 if p.gem_shape=='Faceted' else detail),Transform3D(orient,base+dorsal*size_*.4)))
  for part in groups:
   if parts.is_empty() or part in parts:out[part+'_'+side]=C.merge(groups[part]) if not groups[part].is_empty() else null
 return out
