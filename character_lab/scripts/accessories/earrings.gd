extends RefCounted
const C=preload('res://character_lab/scripts/accessories/components.gd')
static func loop(center:Vector3,rx:float,ry:float,angle:float,coverage:float,steps:int)->PackedVector3Array:
 var result=PackedVector3Array();var basis=Basis(Vector3.UP,angle)
 for i in steps+1:
  var t=-PI*.5+TAU*coverage*float(i)/steps
  result.append(center+basis*Vector3(cos(t)*rx,sin(t)*ry,0))
 return result
static func build(item:Dictionary,fit:Dictionary,parts:Array=[])->Dictionary:
 var out={};var detail=int(item.detail);var steps=[20,32,48][detail];var bone=int(fit.head_binding)
 var sides=[-1.,1.] if item.symmetrical else [1. if item.side=='Left' else -1.]
 for sign_ in sides:
  var p:Dictionary=item.parameters.duplicate();p.merge(item.side_parameters.get('left' if sign_>0 else 'right',{}),true)
  var anchor:Vector3=fit.ear_lobes[0 if sign_<0 else 1]+Vector3(sign_*.002,float(p.ear_height)*.001,.002)
  var kind=str(p.earring_type);var radius=float(p.diameter)*.0005;var thickness=float(p.thickness)*.0005;var angle=deg_to_rad(float(p.orientation))*sign_;var groups={'Frame':[],'Links':[],'Ornaments':[],'Backing':[]}
  var want_frame=parts.is_empty() or 'Frame' in parts
  if want_frame and kind in ['Hoop','Huggie','Cuff','Tunnel']:
   var center=anchor-Vector3(0,radius if kind in ['Hoop','Huggie'] else 0.,0)
   var rotation=angle+(PI*.5 if kind in ['Cuff','Tunnel'] else 0.)
   groups.Frame.append(C.sweep(loop(center,radius*float(p.width),radius,rotation,float(p.curvature),steps),thickness,bone,str(p.profile),detail))
  elif want_frame and kind=='Industrial':
   var end=anchor+Vector3(sign_*radius*.8,radius*1.5,-radius*.3)
   groups.Frame.append(C.sweep(PackedVector3Array([anchor,end]),thickness,bone,'Round',detail))
   for point in [anchor,end]:groups.Frame.append(C.ellipsoid(point,Vector3.ONE*thickness*2.3,bone,detail))
  elif want_frame and kind=='Drop':groups.Frame.append(C.sweep(loop(anchor-Vector3(0,.002,0),.002,.003,angle,.82,steps/2),thickness,bone,'Round',detail))
  var drop=float(p.drop_length)*.001 if kind=='Drop' else 0.
  if p.links and drop>0. and (parts.is_empty() or 'Links' in parts):
   var count=int(p.link_count);var spacing=drop/count;var width=float(p.link_width)*.0005
   for j in count:
    var center=anchor-Vector3(0,(j+.5)*spacing,0)
    groups.Links.append(C.sweep(loop(center,width,maxf(width,spacing*.65),angle+(PI*.5 if j%2 else 0.),1.,steps/2),minf(thickness,width*.3),bone,'Round',detail))
  elif drop>0. and (parts.is_empty() or 'Links' in parts):groups.Links.append(C.sweep(PackedVector3Array([anchor,anchor-Vector3(0,drop,0)]),thickness*.65,bone,'Round',detail))
  if (p.ornaments or kind=='Stud') and (parts.is_empty() or 'Ornaments' in parts):
   var size_=float(p.ornament_size)*.0005;var count=int(p.ornament_count)
   for j in count:
    var center=anchor-Vector3(0,drop,0)+Vector3((j-(count-1)*.5)*size_*2.3,0,.002);var shape=str(p.ornament_shape);var radius_=Vector3.ONE*size_
    if shape=='Drop':radius_=Vector3(size_*.65,size_*1.5,size_*.5)
    elif shape=='Disc':radius_=Vector3(size_,size_,size_*.18)
    elif shape=='Bar':radius_=Vector3(size_*.22,size_*1.6,size_*.22)
    groups.Ornaments.append(C.ellipsoid(center,radius_,bone,0 if shape=='Faceted' else detail))
  if p.backing and (parts.is_empty() or 'Backing' in parts):
   groups.Backing.append(C.sweep(PackedVector3Array([anchor,anchor+Vector3(0,0,-.008)]),.00045,bone,'Round',detail))
   groups.Backing.append(C.ellipsoid(anchor+Vector3(0,0,-.007),Vector3(.0018,.0018,.0008),bone,detail))
  for key in groups:
   if not parts.is_empty() and not key in parts:continue
   out[key+('_Left' if sign_>0 else '_Right')]=C.merge(groups[key]) if not groups[key].is_empty() else null
 return out
