extends RefCounted
const C=preload('res://character_lab/scripts/accessories/components.gd')
static func build(item:Dictionary,fit:Dictionary,parts:Array=[])->Dictionary:
 var p:Dictionary=item.parameters;var detail=int(item.detail);var cols=[32,48,64][detail];var bands=[12,18,24][detail];var bone=int(fit.head_binding);var groups={'Crown':[],'Brim':[],'Band':[],'Seams':[],'Button':[]}
 var origin:Vector3=fit.center;origin.y=float(fit.eye_y)+.035;var rx=float(fit.hair_rx)*float(p.crown_width)*.01+float(p.fit_clearance)*.001;var rz=float(fit.hair_rz)+float(p.fit_clearance)*.001;var height=maxf(.02,float(p.crown_height)*.001);origin.y=maxf(origin.y,float(fit.hair_top)+.005-height);var rotation=Basis(Vector3.RIGHT,deg_to_rad(float(p.tilt)))
 var rows=[]
 for j in bands+1:
  var t=float(j)/bands;var row=PackedVector3Array();var radius=1.-float(p.crown_taper)*t
  if p.crown_shape=='Dome' or p.construction in ['Cap','Beanie']:radius*=sqrt(maxf(0.,1.-pow(t,2.*float(p.roundness))))
  else:radius*=1.-smoothstep(.78,1.,t)
  radius+=sin(t*PI)*float(p.crown_curve)*.15
  for i in cols+1:
   var a=TAU*i/cols;var x=cos(a)*rx*radius;var z=sin(a)*rz*radius;var y=t*height
   if p.crown_shape=='Pinched':x*=1.-.22*pow(maxf(0.,sin(a)),4.)*sin(t*PI)
   if p.crown_shape=='Creased':y-=.016*exp(-pow(x/maxf(rx*.22,.001),2.))*smoothstep(.65,1.,t)
   if p.construction=='Beanie':
    var fold=sin(a*12.+t*3.)*float(p.fold_depth)*.001*sin(t*PI);x+=cos(a)*fold;z+=sin(a)*fold
   row.append(origin+rotation*Vector3(x,y,z))
  rows.append(row)
 if parts.is_empty() or 'Crown' in parts:groups.Crown.append(C.shell_grid(rows,.0015,bone))
 if p.brim and (parts.is_empty() or 'Brim' in parts):
  var brim=[]
  for j in 7:
   var t=float(j)/6.;var row=PackedVector3Array()
   for i in cols+1:
    var a=TAU*i/cols;var front=sin(a);var extension=float(p.brim_width)*.001*(1.+float(p.front_bias)*front)
    if p.construction=='Cap':extension*=pow(maxf(0.,front),.55)
    var radius=t*extension;var y=tan(deg_to_rad(float(p.brim_angle)))*radius+float(p.brim_curve)*radius*t*pow(absf(cos(a)),2.)
    row.append(origin+rotation*Vector3(cos(a)*(rx+radius),y,sin(a)*(rz+radius)))
   brim.append(row)
  groups.Brim.append(C.shell_grid(brim,float(p.brim_thickness)*.001,bone,true,true))
 if p.band and (parts.is_empty() or 'Band' in parts):
  var strip=[]
  for t in [0.,.5,1.]:
   var row=PackedVector3Array();var y=(float(p.band_height)+t*float(p.band_width))*.001;var at=clampf(y/height*bands,0.,bands-.001);var index=int(at)
   for i in cols+1:
    var point:Vector3=rows[index][i].lerp(rows[index+1][i],at-index);var dir=(point-origin);dir.y=0.;row.append(point+dir.normalized()*.0018)
   strip.append(row)
  groups.Band.append(C.shell_grid(strip,.001,bone))
 if p.seams and (parts.is_empty() or 'Seams' in parts):
  for seam in int(p.panel_count):
   var path=PackedVector3Array();var index=int(float(seam)/float(p.panel_count)*cols)
   for row in rows:path.append(row[index]+(row[index]-origin).normalized()*.0008)
   groups.Seams.append(C.sweep(path,float(p.seam_strength)*.0005,bone,'Round',0))
 if p.button and (parts.is_empty() or 'Button' in parts):groups.Button.append(C.ellipsoid(origin+rotation*Vector3(0,height+.002,0),Vector3(.005,.002,.005),bone,detail))
 var out={}
 for key in groups:
  if not parts.is_empty() and not key in parts:continue
  out[key]=C.merge(groups[key]) if not groups[key].is_empty() else null
 return out
