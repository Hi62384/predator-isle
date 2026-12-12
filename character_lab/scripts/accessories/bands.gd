extends RefCounted
const C=preload('res://character_lab/scripts/accessories/components.gd')
const E=preload('res://character_lab/scripts/accessories/earrings.gd')
static func build(item:Dictionary,fit:Dictionary,parts:Array=[])->Dictionary:
 var out={};var detail=int(item.detail);var steps=[32,48,64][detail]
 for side in (['Left','Right'] if item.symmetrical else [item.side]):
  var p:Dictionary=item.parameters.duplicate();p.merge(item.side_parameters.get(side.to_lower(),{}),true);var key=str(item.family)+side.left(1)
  if not fit.limbs.has(key):continue
  var limb:Dictionary=fit.limbs[key];var axis:Vector3=(limb.b-limb.a).normalized();var t=lerpf(.72,.97,float(p.position)) if item.family in ['Bracelet','Anklet'] else lerpf(.15,.85,float(p.position));var center:Vector3=limb.a.lerp(limb.b,t);var bone=int(limb.bone);var x=axis.cross(Vector3.UP).normalized()
  if x.length_squared()<.1:x=axis.cross(Vector3.RIGHT).normalized()
  var y=axis.cross(x).normalized();var width=float(p.width)*.001;var thickness=float(p.thickness)*.001;var coverage=1.-float(p.opening) if p.construction=='Open cuff' else 1.;var rows=[];var groups={'Band':[],'Beads':[],'Chain':[],'Ornaments':[],'Clasp':[],'Trim':[]}
  for band in 5:
   var offset=(float(band)/4.-.5)*width;var row=PackedVector3Array()
   for i in steps+1:
    var angle=TAU*(float(i)/steps*coverage+(1.-coverage)*.5);var direction=x*cos(angle)+y*sin(angle);var origin=center+axis*offset;var hit:Dictionary=fit.query.intersect_segment(origin,origin+direction*.16)
    if hit.is_empty():hit=fit.query.intersect_segment(origin+direction*.16,origin)
    var radius=origin.distance_to(hit.position) if not hit.is_empty() else .03;var crown=sin(float(band)/4.*PI)*float(p.crown_curve)*thickness*.5
    row.append(origin+direction*(radius+float(p.fit_allowance)*.001+thickness+crown))
   rows.append(row)
  var path:PackedVector3Array=rows[2]
  if p.construction in ['Solid band','Open cuff','Leather strap','Woven band'] and (parts.is_empty() or 'Band' in parts):groups.Band.append(C.shell_grid(rows,thickness,bone,coverage>.999,true))
  if p.construction=='Beads' and (parts.is_empty() or 'Beads' in parts):
   for i in int(p.bead_count):
    var at=float(i)/float(p.bead_count)*steps;var index=int(at);var point=path[index].lerp(path[index+1],at-index);groups.Beads.append(C.ellipsoid(point,Vector3.ONE*float(p.bead_size)*.0005,bone,0 if p.bead_count>40 else detail))
  if p.construction=='Chain' and (parts.is_empty() or 'Chain' in parts):
   var length_=0.
   for i in range(1,path.size()):length_+=path[i].distance_to(path[i-1])
   var size_=float(p.link_size)*.001;var count=clampi(int(length_/(size_*.75)),12,140)
   for i in count:
    var at=float(i)/count*steps;var index=int(at);var point=path[index].lerp(path[index+1],at-index);var tangent=(path[index+1]-path[index]).normalized();var radial=(point-center).normalized();var cross=radial if i%2 else axis;var ring=PackedVector3Array()
    for j in 11:var angle=TAU*j/10.;ring.append(point+tangent*cos(angle)*size_*.5+cross*sin(angle)*size_*.32)
    groups.Chain.append(C.sweep(ring,minf(float(p.link_thickness)*.0005,size_*.15),bone,'Round',0))
  if p.edge_trim and (parts.is_empty() or 'Trim' in parts):
   for row in [rows[0],rows[-1]]:groups.Trim.append(C.sweep(row,.0008,bone,'Round',0))
  var front=0
  for i in steps:
   if path[i].z>path[front].z:front=i
  if p.clasp and (parts.is_empty() or 'Clasp' in parts):
   var point=path[front];var radial=(point-center).normalized();var tangent=axis.cross(radial).normalized()
   groups.Clasp.append(load('res://character_lab/scripts/accessories/clasps.gd').build(point,tangent,axis,radial,width,float(p.buckle_size)*.001,float(p.get('clasp_thickness',2.))*.001,str(p.get('clasp_style','Classic buckle')),bone,detail))
  if p.ornaments and (parts.is_empty() or 'Ornaments' in parts):
   var count=int(p.ornament_count);var size_=float(p.ornament_size)*.0005
   for i in count:
    var at=fposmod(float(front)/steps+(i-(count-1)*.5)*.08,1.)*steps;var index=int(at);var point=path[index].lerp(path[index+1],at-index);var radius=Vector3.ONE*size_
    if p.ornament_shape=='Oval':radius.y*=1.5
    elif p.ornament_shape=='Plate':radius.z*=.25
    groups.Ornaments.append(C.ellipsoid(point+(point-center).normalized()*size_*.5,radius,bone,0 if p.ornament_shape=='Faceted' else detail))
  for part in groups:
   if not parts.is_empty() and not part in parts:continue
   out[part+'_'+side]=C.merge(groups[part]) if not groups[part].is_empty() else null
 return out
