extends RefCounted
const C=preload('res://character_lab/scripts/accessories/components.gd')
static func build(item:Dictionary,fit:Dictionary,parts:Array=[])->Dictionary:
 var out={};var detail=int(item.detail);var steps=[24,36,48][detail];var bone=int(fit.head_binding);var sides=['Left','Right'] if item.symmetrical else [item.side]
 if item.parameters.site=='Septum':sides=['Left']
 for side in sides:
  var p:Dictionary=item.parameters.duplicate();p.merge(item.side_parameters.get(side.to_lower(),{}),true);var sign_=1. if side=='Left' else -1.;var point:Vector3=fit.landmarks[str(p.site)+side];point.x+=sign_*float(p.offset)*.001;var hit:Dictionary=fit.query.intersect_segment(point+Vector3(0,0,.035),point-Vector3(0,0,.035));var normal:Vector3=hit.get('normal',Vector3.BACK).normalized();point=hit.get('position',point)+normal*.0008
  var tangent=Vector3.RIGHT-normal*normal.dot(Vector3.RIGHT);tangent=tangent.normalized();var up=normal.cross(tangent).normalized();var basis=Basis(tangent,up,normal)*Basis(Vector3.BACK,deg_to_rad(float(p.angle)));var radius=float(p.diameter)*.0005;var groups={'Metal':[],'Ornament':[]};var endpoints=[]
  if p.construction=='Facial chain':
   var query=fit.get('visible_query',fit.query);var clearance=float(p.chain_link)*.001*(.5+float(p.chain_gauge)*.01)+.0008
   var start=chain_anchor(fit,query,str(p.site),side,float(p.offset)*.001,clearance);var end=chain_anchor(fit,query,str(p.chain_end),side,0.,clearance)
   # Same-site selections still produce a small intentional adjacent chain,
   # rather than zero-length links or a silently missing component.
   if start.distance_to(end)<.003:end=chain_anchor(fit,query,str(p.chain_end),side,.012,clearance)
   var path=C.bezier(start,start+Vector3(0,-float(p.chain_drop)*.001,float(p.chain_bow)*.001),end+Vector3(0,-float(p.chain_drop)*.001,float(p.chain_bow)*.001),end,48)
   for i in range(1,path.size()-1):
    var sample:Vector3=path[i];var face:Dictionary=query.intersect_segment(sample+Vector3.BACK*.08,sample-Vector3.BACK*.08)
    if not face.is_empty():sample.z=maxf(sample.z,float(face.position.z)+clearance)
    path[i]=sample
   endpoints=[start,end]
   if parts.is_empty() or 'Metal' in parts:groups.Metal.append(C.chain(path,float(p.chain_link)*.001,float(p.chain_link)*.001*float(p.chain_gauge)*.01,bone,detail,false))
  elif p.construction in ['Hoop','Open ring']:
   var path=PackedVector3Array();var coverage=1. if p.construction=='Hoop' else float(p.curvature)
   for i in steps+1:
    var angle=PI*.5+TAU*float(i)/steps*coverage;path.append(point+basis*Vector3(cos(angle)*radius,sin(angle)*radius-radius,0))
   if parts.is_empty() or 'Metal' in parts:groups.Metal.append(C.sweep(path,float(p.thickness)*.0005,bone,'Round',detail))
   if p.construction=='Open ring':endpoints=[path[0],path[-1]]
  elif p.construction in ['Straight bar','Curved bar']:
   var a=point+basis*Vector3(0,-radius,0);var b=point+basis*Vector3(0,radius,0);endpoints=[a,b];var path=C.bezier(a,a+basis*Vector3(0,radius*.66,-radius*.7*float(p.curvature)),b+basis*Vector3(0,-radius*.66,-radius*.7*float(p.curvature)),b,steps) if p.construction=='Curved bar' else PackedVector3Array([a,b])
   if parts.is_empty() or 'Metal' in parts:groups.Metal.append(C.sweep(path,float(p.thickness)*.0005,bone,'Round',detail))
  else:
   endpoints=[point+normal*.001]
   if parts.is_empty() or 'Metal' in parts:groups.Metal.append(C.sweep(PackedVector3Array([point-normal*.003,point+normal*.001]),float(p.thickness)*.0005,bone,'Round',detail))
  if p.ornament and (parts.is_empty() or 'Ornament' in parts):
   var size_=float(p.ornament_size)*.0005
   for end in endpoints:
    var radius_=Vector3.ONE*size_
    if p.ornament_shape=='Disc':radius_.z*=.25
    elif p.ornament_shape=='Spike':radius_=Vector3(size_*.6,size_*.6,size_*1.6)
    var mesh=C.ellipsoid(Vector3.ZERO,radius_,bone,0 if p.ornament_shape in ['Gem','Spike'] else detail);groups.Ornament.append(load('res://character_lab/scripts/accessories/rings.gd')._transform(mesh,Transform3D(basis,end)))
  for key in groups:
   if not parts.is_empty() and not key in parts:continue
   out[key+'_'+side]=C.merge(groups[key]) if not groups[key].is_empty() else null
 return out

static func chain_anchor(fit:Dictionary,query,site:String,side:String,offset:float,clearance:float)->Vector3:
 var sign_=1. if side=='Left' else -1.;var point:Vector3=fit.landmarks[site+side];point.x+=offset*sign_
 var direction=Vector3(sign_,0,.35).normalized() if site=='Ear lobe' else Vector3.BACK
 var hit:Dictionary=query.intersect_segment(point+direction*.045,point-direction*.045)
 if hit.is_empty():return point+direction*clearance
 var normal:Vector3=hit.get('normal',direction).normalized()
 if normal.dot(direction)<0.:normal=-normal
 return hit.position+normal*clearance
