extends RefCounted
## A continuous front wrap. Requested width is laid around the current face /
## jaw section, never extended into a failed-ray fallback rectangle.
const H=preload('res://character_lab/scripts/accessories/head_surface_fit.gd')
static func point(u:float,v:float,fit:Dictionary,p:Dictionary,ctx:Dictionary,bandana:bool=false)->Vector3:
 var ey=float(fit.eye_y);var width=float(p.width)*.001;var height=float(p.height)*.001;var y=ey-.078+(v-.5)*height-float(p.chin_coverage)*.001*(1.-v)
 var half_width=width*.5*lerpf(float(p.jaw_coverage),1.,v)
 if bandana:
  var drop=float(p.get('front_drop',160.))*.001;var drape=float(p.get('drape',.6))
  y=ey-.043-drop*(1.-v)+pow(1.-u*u,2.)*float(p.upper_edge)*.001*v
  half_width=width*.5*pow(v,lerpf(.85,1.25,drape))
 else:
  # The inferior hem returns upward at the cheeks; it is not a square bib.
  y+=pow(1.-u*u,2.)*lerpf(float(p.lower_edge),float(p.upper_edge),v)*.001
  y+=(height*.23+float(p.chin_coverage)*.0004)*pow(absf(u),1.7)*(1.-v)
 var origin=Vector3(fit.center.x,y,fit.center.z);var front=H.radial_hit(origin+Vector3.BACK*.2,fit,ctx,false)
 var radius=maxf(.025,(front.position-origin).length() if not front.is_empty() else .065)
 var angle=u*minf(1.50,half_width/radius);var direction=Vector3(sin(angle),0,cos(angle));var hit=H.radial_hit(origin+direction*.2,fit,ctx,false)
 var support:Vector3=hit.position if not hit.is_empty() else origin+direction*radius
 # Below the jaw this is hanging cloth, not a tight radial neck cuff.
 # A head-centred ray can otherwise continue into a far shoulder and turn a
 # long triangular front into lateral wings. Keep its authored tapered width.
 if bandana:
  var hanging=1.-smoothstep(ey-.145,ey-.10,y)
  if hanging>0.:
   var xy=Vector2(u*half_width,y);var face=H.front_hit(xy,fit,ctx)
   var z=float(face.position.z) if not face.is_empty() else float(front.position.z) if not front.is_empty() else support.z
   support=support.lerp(Vector3(xy.x,y,z),hanging);direction=direction.lerp(Vector3.BACK,hanging).normalized()
 var edge=pow(maxf(0.,1.-u*u),.7);var nose=exp(-pow(u/.32,2.))*smoothstep(.45,.95,v)
 var relief=float(p.depth)*.001*(.4+.6*edge)+float(p.cheek_contour)*.006*exp(-pow((absf(u)-.62)/.28,2.))*sin(v*PI)+float(p.nose_contour)*nose*.003
 relief-=float(p.side_curve)*pow(absf(u),3.)*.003
 if bandana:
  relief+=float(p.get('drape',.6))*.028*sin(PI*v)
  relief+=sin(u*PI*float(p.pleat_count)+v*.8)*float(p.pleat_depth)*.001*sqrt(maxf(0.,v))*(.35+.65*sin(PI*v))
 elif p.construction=='Pleated cloth':relief+=sin(v*TAU*float(p.pleat_count))*float(p.pleat_depth)*.001*edge*sin(v*PI)
 if p.construction in ['Rigid lower face','Respirator']:
  var plane_radius=(float(fit.front)+float(p.depth)*.001-absf(u)*.035-origin.z)/maxf(direction.z,.18)
  relief=lerpf(relief,maxf(relief,plane_radius-support.distance_to(origin)),.65*edge)
 relief=maxf(relief,float(p.thickness)*.001+.002)
 return support+direction*relief
static func smooth(rows:Array,p:Dictionary,fit:Dictionary,ctx:Dictionary)->Array:
 for pass_ in 3:
  var next=rows.duplicate(true)
  for j in range(1,rows.size()-1):
   for i in range(1,rows[j].size()-1):
    var origin=Vector3(fit.center.x,rows[j][i].y,fit.center.z);var direction=(rows[j][i]-origin).normalized();var average=(rows[j][i-1]+rows[j][i+1]+rows[j-1][i]+rows[j+1][i])*.25
    var point=rows[j][i]+direction*(average-rows[j][i]).dot(direction)*float(p.smoothness)*.6
    next[j][i]=H.fit_radial(point,fit,ctx,float(p.thickness)*.001+.002,true,false)
  rows=next
 return H.envelope(rows,.0015,float(p.thickness)*.001,fit,ctx,false)
