extends RefCounted
const C=preload('res://character_lab/scripts/accessories/components.gd')
const R=preload('res://character_lab/scripts/accessories/rings.gd')
static func hair_query(fit:Dictionary):
 if fit.has('hair_query'):return fit.hair_query
 var faces=PackedVector3Array()
 for arrays in fit.hair_arrays:
  var points:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var ids:PackedInt32Array=arrays[Mesh.ARRAY_INDEX];var colors=arrays[Mesh.ARRAY_COLOR]
  for i in range(0,ids.size(),3):
   if colors!=null and colors.size()==points.size() and maxf(colors[ids[i]].a,maxf(colors[ids[i+1]].a,colors[ids[i+2]].a))<.1:continue
   for k in 3:faces.append(points[ids[i+k]])
 if faces.is_empty():return fit.get('visible_query',fit.query)
 var query=load('res://character_lab/scripts/surface_query.gd').from_faces(faces);fit.hair_query=query;return query
static func build(item:Dictionary,fit:Dictionary,parts:Array=[])->Dictionary:
 var out={};var detail=int(item.detail);var bone=int(fit.head_binding);var query=hair_query(fit);var sides=['Left','Right'] if item.symmetrical else [item.side]
 if item.parameters.construction=='Headband':sides=['Left']
 for side in sides:
  var p:Dictionary=item.parameters.duplicate()
  if item.parameters.construction!='Headband':p.merge(item.side_parameters.get(side.to_lower(),{}),true)
  var sign_=1. if side=='Left' else -1.;var angle=deg_to_rad(float(p.angle));var normal=Vector3(sign_*cos(angle),0,sin(angle));var center:Vector3=fit.center;center.y=float(fit.eye_y)+float(p.height)*.001;var hit=query.intersect_segment(center+normal*.3,center)
  if hit.is_empty():hit=fit.get('visible_query',fit.query).intersect_segment(center+normal*.3,center)
  center=hit.get('position',center+normal*.08)+normal*float(p.clearance)*.001;normal=hit.get('normal',normal).normalized();var tangent=Vector3.UP.cross(normal).normalized();var up=normal.cross(tangent).normalized();var basis=Basis(tangent,up,normal)*Basis(Vector3.BACK,deg_to_rad(float(p.tilt)));var length_=float(p.length)*.001;var width=float(p.width)*.001;var thick=float(p.thickness)*.001;var groups={'Body':[],'Teeth':[],'Ornaments':[],'Ribbon':[]};var shape=str(p.construction)
  if parts.is_empty() or 'Body' in parts:
   if shape=='Headband':
    var rows=[]
    for j in 5:
     var row=PackedVector3Array()
     for i in 49:
      var a=PI*float(i)/48.;var direction=Vector3(cos(a),sin(a),0);var origin:Vector3=fit.center+Vector3(0,.025,(float(j)/4.-.5)*width);origin.y=float(fit.eye_y)+.025;var contact=query.intersect_segment(origin+direction*.3,origin)
      if contact.is_empty():contact=fit.get('visible_query',fit.query).intersect_segment(origin+direction*.3,origin)
      row.append(contact.get('position',origin+direction*.1)+direction*(float(p.clearance)*.001+thick))
     rows.append(row)
    groups.Body.append(C.shell_grid(rows,thick,bone,false,false))
   elif shape=='Hairpin':
    var path=PackedVector3Array()
    for i in 33:
     var t=float(i)/32.;path.append(Vector3(-width*.35+sin(t*TAU*3.)*width*.08,-length_*.5+t*length_,sin(t*PI)*float(p.curvature)*.003))
    for i in 17:
     var a=PI*float(i)/16.;path.append(Vector3(-cos(a)*width*.35,length_*.5+sin(a)*width*.35,0))
    for i in 33:path.append(Vector3(width*.35,length_*.5-float(i)/32.*length_,0))
    groups.Body.append(R._transform(C.sweep(path,thick*.5,bone,'Round',detail),Transform3D(basis,center)))
   elif shape=='Hair ring':
    var path=PackedVector3Array()
    for i in 49:var a=TAU*i/48.;path.append(Vector3(cos(a)*length_*.5,sin(a)*length_*.5,0))
    groups.Body.append(R._transform(C.sweep(path,maxf(thick,width*.15),bone,'Flat',detail),Transform3D(basis,center)))
   elif shape=='Bow':
    for sign2 in [-1.,1.]:
     var rows=[]
     for j in 5:
      var row=PackedVector3Array()
      for i in 33:
       var t=float(i)/32.;var a=TAU*t;var x=sign2*(1.-cos(a))*length_*.25;var y=sin(a)*width*.38+(float(j)/4.-.5)*width*.35;var z=sin(a)*sin(float(j)/4.*PI)*float(p.ribbon_fold)*.001
       row.append(Vector3(x,y,z))
      rows.append(row)
     groups.Body.append(R._transform(C.shell_grid(rows,.0007,bone),Transform3D(basis,center)))
    groups.Body.append(R._transform(C.ellipsoid(Vector3.ZERO,Vector3(width*.13,width*.3,width*.12),bone,detail),Transform3D(basis,center)))
   else:
    var rows=[]
    for j in 5:
     var row=PackedVector3Array()
     for i in 25:
      var t=float(i)/24.;var y=(t-.5)*length_;var z=sin(t*PI)*float(p.curvature)*width*.3;var x=(float(j)/4.-.5)*width*pow(maxf(.05,sin(t*PI)),.15);row.append(Vector3(x,y,z))
     rows.append(row)
    groups.Body.append(R._transform(C.shell_grid(rows,thick,bone,false,false),Transform3D(basis,center)))
  if p.teeth and shape=='Barrette' and (parts.is_empty() or 'Teeth' in parts):
   for i in int(p.teeth_count):
    var y=lerpf(-length_*.4,length_*.4,float(i)/maxf(float(p.teeth_count)-1.,1.));var path=PackedVector3Array([Vector3(-width*.4,y,-thick),Vector3(0,y,-thick*.5),Vector3(width*.4,y,-thick)]);groups.Teeth.append(R._transform(C.sweep(path,.0006,bone,'Round',0),Transform3D(basis,center)))
  if p.ornaments and (parts.is_empty() or 'Ornaments' in parts):
   for i in int(p.ornament_count):
    var y=lerpf(-length_*.35,length_*.35,float(i)/maxf(float(p.ornament_count)-1.,1.));groups.Ornaments.append(R._transform(C.ellipsoid(Vector3(0,y,width*.2),Vector3.ONE*float(p.ornament_size)*.0005,bone,detail),Transform3D(basis,center)))
  if p.ribbon and (parts.is_empty() or 'Ribbon' in parts):
   for sign2 in [-1.,1.]:
    var rows=[]
    for j in 3:
     var row=PackedVector3Array()
     for i in 17:
      var t=float(i)/16.;row.append(Vector3(sign2*width*.25+(float(j)/2.-.5)*width*.35+sin(t*PI)*width*.2,-t*float(p.ribbon_tail)*.001,sin(t*PI*2.)*float(p.ribbon_fold)*.001))
     rows.append(row)
    groups.Ribbon.append(R._transform(C.shell_grid(rows,.0006,bone,false,true),Transform3D(basis,center)))
  for key in groups:
   if not parts.is_empty() and not key in parts:continue
   out[key if shape=='Headband' else key+'_'+side]=C.merge(groups[key]) if not groups[key].is_empty() else null
 return out
