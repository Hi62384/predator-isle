extends RefCounted
## Face-covering cowboy bandana, selected inside the existing Mask constructor.
## One tapered cloth front with an attached rear band, knot and hanging ties.
const C=preload('res://character_lab/scripts/accessories/components.gd')
const H=preload('res://character_lab/scripts/accessories/head_surface_fit.gd')
const Cache=preload('res://character_lab/scripts/accessories/mask_surface_cache.gd')
const SURFACE_KEYS=['construction', 'width', 'front_drop', 'drape', 'depth', 'thickness', 'nose_contour', 'cheek_contour', 'upper_edge', 'side_curve', 'smoothness', 'pleat_count', 'pleat_depth']
const F=preload('res://character_lab/scripts/accessories/fitted_mask_surface.gd')
static func build(item:Dictionary,fit:Dictionary,parts:Array=[])->Dictionary:
 var p:Dictionary=item.parameters;var detail=int(item.detail);var cols=[30,42,56][detail];var bands=[22,30,40][detail];var bone=int(fit.head_binding);var ctx=H.context(fit);var rows=[]
 var groups={'Body':[],'Straps':[],'Edges':[],'Seams':[],'Bridge':[],'Buckles':[],'Filters':[],'Vents':[],'Panel':[],'PanelFrame':[],'Lenses':[],'Ornaments':[]}
 var ticket=Cache.request(fit,'bandana',item,SURFACE_KEYS)
 if ticket.value.is_empty():
  for j in bands+1:
   var row=PackedVector3Array()
   for i in cols+1:row.append(F.point(1.-float(i)/cols*2.,float(j)/bands,fit,p,ctx,true))
   rows.append(row)
  rows=F.smooth(rows,p,fit,ctx)
  Cache.store_surface(fit,ticket,{'rows':rows})
 else:rows=ticket.value.rows
 if parts.is_empty() or 'Body' in parts:groups.Body.append(H._radial_shell(rows,float(p.thickness)*.001,fit,bone,false))
 var perimeter=PackedVector3Array()
 for j in bands+1:perimeter.append(rows[j][0])
 for i in range(1,cols+1):perimeter.append(rows[-1][i])
 for j in range(bands-1,-1,-1):perimeter.append(rows[j][-1])
 if p.edge_binding and (parts.is_empty() or 'Edges' in parts):groups.Edges.append(C.sweep(perimeter,.0009,bone,'Round',detail))
 if p.seam and (parts.is_empty() or 'Seams' in parts):
  var seam=PackedVector3Array()
  for j in range(1,bands+1):seam.append(rows[j][cols/2]+Vector3.BACK*.0006)
  groups.Seams.append(C.sweep(seam,.00035,bone,'Round',detail))
 if p.get('rear_tie',true) and (parts.is_empty() or 'Straps' in parts):
  var width=float(p.get('tie_width',22.))*.001;var tie_ticket=Cache.request(fit,'bandana_tie',item,SURFACE_KEYS+['tie_width']);var ribbon={}
  if tie_ticket.value.is_empty():
   var a:Vector3=rows[-1][0];var b:Vector3=rows[-1][-1];var path=H.strap_path(a,b,fit,ctx,-.008,96)
   ribbon=H.ribbon(path,width,float(p.thickness)*.001,.002,fit,ctx,bone)
   var tangent:Vector3=ribbon.path[1]-ribbon.path[0];var wide:Vector3=ribbon.rows[-1][0]-ribbon.rows[0][0];var radial:Vector3=ribbon.path[0]-Vector3(fit.center.x,ribbon.path[0].y,fit.center.z)
   Cache.store_surface(fit,tie_ticket,{'rows':ribbon.rows,'path':ribbon.path,'reverse':tangent.cross(wide).dot(radial)>0.})
  else:
   # Tie length changes only the hanging ends. Reuse the protected full-width
   # rear band support, then construct fresh geometry with current binding.
   ribbon={'path':tie_ticket.value.path,'mesh':H._radial_shell(tie_ticket.value.rows,float(p.thickness)*.001,fit,bone,tie_ticket.value.reverse)}
  groups.Straps.append(ribbon.mesh)
  var at:Vector3=ribbon.path[ribbon.path.size()/2];var radial=(at-Vector3(fit.center.x,at.y,fit.center.z)).normalized();var knot=at+radial*(width*.13+.001)
  groups.Straps.append(C.ellipsoid(knot,Vector3(width*.43,width*.28,width*.23),bone,detail))
  var length_=float(p.get('tie_length',90.))*.001
  for sign_ in [-1.,1.]:
   var tail_rows=[]
   for j in 15:
    var t=float(j)/14.;var center=knot+Vector3(sign_*width*.23+sign_*length_*.24*t,-length_*t,0)+radial*(.003+sin(PI*t)*.009)
    var row=PackedVector3Array()
    for i in 5:
     var u=float(i)/4.*2.-1.;var point=center+Vector3.RIGHT*u*width*.36*lerpf(.8,1.,t);point.y-=absf(u)*width*.18*t
     point=H.fit_radial(point,fit,ctx,float(p.thickness)*.001+.002,true);row.append(point)
    tail_rows.append(row)
   groups.Straps.append(H._radial_shell(tail_rows,float(p.thickness)*.001,fit,bone,true))
 var out={}
 for key in groups:
  if parts.is_empty() or key in parts:out[key]=C.merge(groups[key]) if not groups[key].is_empty() else null
 return out
