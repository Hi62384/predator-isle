extends RefCounted
const C=preload('res://character_lab/scripts/accessories/components.gd')
const E=preload('res://character_lab/scripts/accessories/earrings.gd')
const H=preload('res://character_lab/scripts/accessories/head_surface_fit.gd')
const Cache=preload('res://character_lab/scripts/accessories/mask_surface_cache.gd')
const SURFACE_KEYS=['construction', 'width', 'height', 'depth', 'thickness', 'nose_contour', 'cheek_contour', 'chin_coverage', 'jaw_coverage', 'upper_edge', 'lower_edge', 'side_curve', 'smoothness', 'pleat_count', 'pleat_depth', 'panel_style', 'panel_width', 'panel_height', 'panel_position']
const F=preload('res://character_lab/scripts/accessories/fitted_mask_surface.gd')
static func build(item:Dictionary,fit:Dictionary,parts:Array=[])->Dictionary:
 var p:Dictionary=item.parameters
 if p.construction=='Bandana':return load('res://character_lab/scripts/accessories/bandana_mask.gd').build(item,fit,parts)
 if p.construction in ['Full face rigid','Decorative eye mask']:
  var lower=item.duplicate(true);lower.parameters.construction='Rigid lower face'
  var shared=[]
  for part in ['Straps','Buckles','Filters','Vents']:
   if parts.is_empty() or part in parts:shared.append(part)
  var out=build(lower,fit,shared) if not shared.is_empty() else {}
  out.merge(load('res://character_lab/scripts/accessories/full_face_mask.gd').build(item,fit,parts),true);return out
 var detail=int(item.detail);var cols=[24,36,48][detail];var bands=[14,22,30][detail];var bone=int(fit.head_binding);var groups={'Panel':[],'PanelFrame':[],'Body':[],'Straps':[],'Edges':[],'Seams':[],'Buckles':[],'Filters':[],'Vents':[],'Bridge':[]};var rows=[];var ey=float(fit.eye_y);var center_y=ey-.078;var width=float(p.width)*.001;var height=float(p.height)*.001
 var panel=p.get('panel_style','None')!='None';var us=[];var vs=[];var ctx=H.context(fit)
 var ticket=Cache.request(fit,'regular',item,SURFACE_KEYS)
 if ticket.value.is_empty():
  if panel:
   var limits=load('res://character_lab/scripts/accessories/mask_panel.gd').limits(p);us=load('res://character_lab/scripts/accessories/mask_panel.gd').coordinates(cols,1.,-1.,[limits.x,limits.y]);vs=load('res://character_lab/scripts/accessories/mask_panel.gd').coordinates(bands,0.,1.,[limits.z,limits.w]);cols=us.size()-1;bands=vs.size()-1
  else:
   for i in cols+1:us.append(1.-float(i)/cols*2.)
   for j in bands+1:vs.append(float(j)/bands)
  for j in bands+1:
   var v=float(vs[j]);var row=PackedVector3Array()
   for i in cols+1:
    row.append(F.point(float(us[i]),v,fit,p,ctx))
   rows.append(row)
  rows=F.smooth(rows,p,fit,ctx)
  Cache.store_surface(fit,ticket,{'rows':rows,'us':us,'vs':vs,'cols':cols,'bands':bands})
 else:
  rows=ticket.value.rows;us=ticket.value.us;vs=ticket.value.vs;cols=ticket.value.cols;bands=ticket.value.bands
 if panel and (parts.is_empty() or 'Body' in parts or 'Panel' in parts or 'PanelFrame' in parts):
  var module=load('res://character_lab/scripts/accessories/mask_panel.gd').build(rows,us,vs,p,bone,detail)
  for key in ['Body','Panel','PanelFrame']:
   if parts.is_empty() or key in parts:groups[key].append(module[key])
 elif parts.is_empty() or 'Body' in parts:groups.Body.append(H._radial_shell(rows,float(p.thickness)*.001,fit,bone,false))
 var perimeter=PackedVector3Array()
 for point in rows[0]:perimeter.append(point)
 for j in range(1,bands+1):perimeter.append(rows[j][-1])
 for i in range(cols-1,-1,-1):perimeter.append(rows[-1][i])
 for j in range(bands-1,-1,-1):perimeter.append(rows[j][0])
 if p.edge_binding and (parts.is_empty() or 'Edges' in parts):groups.Edges.append(C.sweep(perimeter,.0012,bone,'Round',detail))
 if p.seam and (parts.is_empty() or 'Seams' in parts):
  var sections=[rows]
  if panel:
   var limits=load('res://character_lab/scripts/accessories/mask_panel.gd').limits(p);sections=[rows.slice(0,vs.find(limits.z)+1),rows.slice(vs.find(limits.w))]
  for section in sections:
   var path=PackedVector3Array()
   for row in section:path.append(row[cols/2]+Vector3(0,0,.0006))
   if path.size()>1:groups.Seams.append(C.sweep(path,.00045,bone,'Round',detail))
 if p.nose_bridge and (parts.is_empty() or 'Bridge' in parts):groups.Bridge.append(C.sweep(rows[-1].slice(int(cols*.3),int(cols*.7)+1),.0009,bone,'Flat',detail))
 for sign_ in [-1.,1.]:
  var index=cols if sign_<0 else 0;var anchor:Vector3=H.rim_anchor(perimeter,rows[int(bands*.62)][index].y+float(p.strap_height)*.001,sign_);var ear:Vector3=fit.ears[0 if sign_<0 else 1];var spacing=float(p.strap_spacing)*.001
  if p.straps and (parts.is_empty() or 'Straps' in parts):
   if p.fastening=='Ear loops':
    var a=H.rim_anchor(perimeter,anchor.y+spacing*.5,sign_);var b=H.rim_anchor(perimeter,anchor.y-spacing*.5,sign_);var slack=1.-float(p.strap_tension)
    var path=C.bezier(a,ear+Vector3(sign_*(.004+slack*.008),.005,-.008-slack*.012),ear+Vector3(sign_*(.004+slack*.008),-.018-slack*.025,-.01-slack*.012),b,48)
    var ribbon=H.ribbon(path,float(p.strap_width)*.001,float(p.strap_thickness)*.001,.0015,fit,ctx,bone,0.,true);groups.Straps.append(ribbon.mesh);ctx.supports.append(load('res://character_lab/scripts/surface_query.gd').from_faces(ribbon.mesh.get_faces()))
   elif sign_>0:
    var levels=[-1.,1.] if p.fastening=='Double straps' else [0.]
    for layer in levels.size():
     var level=float(levels[layer]);var a=H.rim_anchor(perimeter,anchor.y+level*spacing*.5,1.);var b=H.rim_anchor(perimeter,anchor.y+level*spacing*.5,-1.)
     var path=H.strap_path(a,b,fit,ctx,-(1.-float(p.strap_tension))*.015,80)
     var ribbon=H.ribbon(path,float(p.strap_width)*.001,float(p.strap_thickness)*.001,.0015,fit,ctx,bone);groups.Straps.append(ribbon.mesh);ctx.supports.append(load('res://character_lab/scripts/surface_query.gd').from_faces(ribbon.mesh.get_faces()))
  if p.buckles and (parts.is_empty() or 'Buckles' in parts):groups.Buckles.append(C.sweep(E.loop(anchor+Vector3(sign_*.008,0,-.006),float(p.buckle_size)*.0005,float(p.buckle_size)*.00065,0,1.,20),.001,bone,'Squared',detail))
  var filter_x=sign_*float(p.filter_spacing)*.0005;var hit:Dictionary=fit.get('visible_query',fit.query).intersect_segment(Vector3(filter_x,center_y,.5),Vector3(filter_x,center_y,-.05));var front=float(hit.get('position',Vector3(0,0,fit.front)).z)+float(p.depth)*.001+.008;var center=Vector3(filter_x,center_y,front);var radius=float(p.filter_size)*.0005
  if p.filters and (parts.is_empty() or 'Filters' in parts):
   var rings=[]
   for z in [0.,float(p.filter_depth)*.001]:
    var row=PackedVector3Array()
    for i in 33:row.append(center+Vector3(cos(TAU*i/32.)*radius,sin(TAU*i/32.)*radius,z))
    rings.append(row)
   groups.Filters.append(C.shell_grid(rings,.0015,bone,true,true));groups.Filters.append(C.sheet(rings[-1],center+Vector3(0,0,float(p.filter_depth)*.001),.0015,.001,bone))
  if p.vents and (parts.is_empty() or 'Vents' in parts):
   for i in int(p.vent_count):
    var y=lerpf(-radius*.7,radius*.7,float(i)/maxf(float(p.vent_count)-1.,1.));var half=sqrt(maxf(.00001,radius*radius-y*y))*.78;var z=front+float(p.filter_depth)*.001+.0015
    groups.Vents.append(C.sweep(PackedVector3Array([Vector3(filter_x-half,center_y+y,z),Vector3(filter_x+half,center_y+y,z)]),.00065,bone,'Flat',0))
 var out={}
 for key in groups:
  if not parts.is_empty() and not key in parts:continue
  out[key]=C.merge(groups[key]) if not groups[key].is_empty() else null
 return out
