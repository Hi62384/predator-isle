extends RefCounted
## Reconstructed from retained post-v74 design evidence; requires fresh gates.
## Full-width padded band, rigid supported cups, connected forks, curved grille.
const C=preload('res://character_lab/scripts/accessories/components.gd')
const H=preload('res://character_lab/scripts/accessories/head_surface_fit.gd')
static func _side_hit(point:Vector3,side:float,ctx:Dictionary)->Dictionary:
 var best={}
 for query in ([ctx.skin,ctx.hair] if ctx.hair!=null else [ctx.skin]):
  var hit:Dictionary=query.intersect_segment(Vector3(side*.45,point.y,point.z),Vector3(0,point.y,point.z))
  if not hit.is_empty() and (best.is_empty() or hit.position.x*side>best.position.x*side):best=hit
 return best
static func _cup(side:String,item:Dictionary,fit:Dictionary,ctx:Dictionary)->Dictionary:
 var p:Dictionary=item.parameters.duplicate();p.merge(item.side_parameters.get(side.to_lower(),{}),true);p.construction=item.parameters.construction
 var sign_=1. if side=='Left' else -1.;var ear:Vector3=fit.ears[1 if sign_>0 else 0];var height=float(p.cup_height)*.001;var width=float(p.cup_width)*.001;var depth=float(p.cup_depth)*.001;var padding=float(p.padding)*.001
 if p.construction=='Earpiece':height*=.48;width*=.5;depth*=.65
 # A rigid cup must clear the complete cushion footprint, not one ear ray.
 var plane=ear.x*sign_
 for j in 13:
  for k in 13:
   var y=(float(j)/6.-1.);var z=(float(k)/6.-1.)
   if y*y+z*z>1.001:continue
   var hit=_side_hit(ear+Vector3(0,y*height*.5,z*width*.5),sign_,ctx)
   if not hit.is_empty():plane=maxf(plane,hit.position.x*sign_)
 var origin=Vector3(sign_*(plane+float(p.clearance)*.001+padding+depth*.5),ear.y,ear.z)
 return {'p':p,'side':sign_,'origin':origin,'height':height,'width':width,'depth':depth,'padding':padding}
static func _band_hit(point:Vector3,base:float,ctx:Dictionary)->Dictionary:
 var origin=Vector3(0,base,point.z);var direction=(point-origin).normalized();var best={}
 for query in ([ctx.skin,ctx.hair] if ctx.hair!=null else [ctx.skin]):
  var hit:Dictionary=query.intersect_segment(origin+direction*.45,origin)
  if not hit.is_empty() and (best.is_empty() or (hit.position-origin).dot(direction)>(best.position-origin).dot(direction)):best=hit
 return best
static func _band(item:Dictionary,fit:Dictionary,ctx:Dictionary,left:Dictionary,right:Dictionary)->Dictionary:
 var p:Dictionary=item.parameters;var width=float(p.band_width)*.001;var thickness=float(p.band_thickness)*.001;var padding=clampf(float(p.padding)*.00045,.0015,.004);var clearance=float(p.clearance)*.001
 var base=(left.origin.y+left.height*.44+right.origin.y+right.height*.44)*.5;var z=(left.origin.z+right.origin.z)*.5+float(p.band_position)*.001;var rows=[];var across=maxi(4,ceili(width/.003));var steps=[48,64,88][int(item.detail)]
 for j in across+1:
  var row=[];var origin=Vector3(0,base,z+(float(j)/across-.5)*width)
  for i in steps+1:
   var angle=PI*i/steps;var direction=Vector3(cos(angle),sin(angle),0);var hit=_band_hit(origin+direction*.1,base,ctx)
   row.append(hit.get('position',origin+direction*.09)+direction*(clearance+padding+thickness))
  rows.append(row)
 # Support both surfaces and cell interiors of a wide, thick band.
 for pass_ in 4:
  var delta=[];var largest=0.
  for row in rows:var values=PackedFloat32Array();values.resize(row.size());delta.append(values)
  for j in across:
   for i in steps:
    for tri in [[[j,i],[j+1,i],[j+1,i+1]],[[j,i],[j+1,i+1],[j,i+1]]]:
     var a:Vector3=rows[tri[0][0]][tri[0][1]];var b:Vector3=rows[tri[1][0]][tri[1][1]];var c:Vector3=rows[tri[2][0]][tri[2][1]];var push=0.
     for depth in [0.,thickness,thickness+padding]:
      var aa=a-(a-Vector3(0,base,a.z)).normalized()*depth;var bb=b-(b-Vector3(0,base,b.z)).normalized()*depth;var cc=c-(c-Vector3(0,base,c.z)).normalized()*depth
      for point in [(aa+bb+cc)/3.,(aa+bb)*.5,(bb+cc)*.5,(cc+aa)*.5]:
       var hit=_band_hit(point,base,ctx)
       if not hit.is_empty():push=maxf(push,clearance+padding+thickness-depth-(point-hit.position).dot((point-Vector3(0,base,point.z)).normalized()))
     if push>.00001:
      largest=maxf(largest,push)
      for corner in tri:delta[corner[0]][corner[1]]=maxf(delta[corner[0]][corner[1]],push+.0001)
  if largest<=.00001:break
  for j in rows.size():
   for i in rows[j].size():rows[j][i]+=(rows[j][i]-Vector3(0,base,rows[j][i].z)).normalized()*delta[j][i]
 var inner={};var pad_inner={};var pad_rows=[]
 for row in rows:
  var pad_row=[]
  for point in row:
   var direction=(point-Vector3(0,base,point.z)).normalized();var below=point-direction*thickness;inner[point]=below;pad_row.append(below);pad_inner[below]=below-direction*padding
  pad_rows.append(pad_row)
 var bone=int(fit.head_binding)
 return {'Band':H.radial_shell_grids([{'rows':rows,'reverse':true}],thickness,fit,bone,inner),'BandPadding':H.radial_shell_grids([{'rows':pad_rows,'reverse':true}],padding,fit,bone,pad_inner),'Left':rows[across/2][0],'Right':rows[across/2][-1]}
static func build(item:Dictionary,fit:Dictionary,parts:Array=[])->Dictionary:
 var ctx=H.context(fit);var left=_cup('Left',item,fit,ctx);var right=_cup('Right',item,fit,ctx);var band={};var out={};var bone=int(fit.head_binding);var detail=int(item.detail);var headband=item.parameters.construction!='Earpiece'
 if headband:band=_band(item,fit,ctx,left,right)
 for part in ['Band','BandPadding']:
  if parts.is_empty() or part in parts:out[part]=C.physical_uv(band[part]) if headband else null
 for side in (['Left','Right'] if item.symmetrical else [item.side]):
  var cup=left if side=='Left' else right;var p:Dictionary=cup.p;var sign_=float(cup.side);var normal=Vector3.RIGHT*sign_;var origin:Vector3=cup.origin;var height=float(cup.height);var width=float(cup.width);var depth=float(cup.depth);var padding=float(cup.padding);var groups={'Cups':[],'Pads':[],'Yokes':[],'Grille':[],'Microphone':[]}
  if parts.is_empty() or 'Cups' in parts:groups.Cups.append(C.ellipsoid(origin,Vector3(depth*.5,height*.5,width*.5),bone,detail))
  if parts.is_empty() or 'Pads' in parts:
   var ring=PackedVector3Array()
   for i in 65:var a=TAU*i/64.;ring.append(origin-normal*(depth*.5+padding*.5)+Vector3(0,cos(a)*(height-padding)*.5,sin(a)*(width-padding)*.5))
   groups.Pads.append(C.sweep(ring,padding*.5,bone,'Round',detail))
  if headband and (parts.is_empty() or 'Yokes' in parts):
   for direction in [-1.,1.]:
    var start=origin+normal*depth*.15+Vector3(0,height*.02,direction*width*.4);var end:Vector3=band[side];var bridge=end+Vector3(0,0,direction*float(item.parameters.band_width)*.00035);var path=C.bezier(start,start+Vector3(0,height*.48,0),bridge+Vector3(sign_*.004,-.008,0),bridge,16)
    # Fork width lies in the cup plane; radial X is its thin direction.
    groups.Yokes.append(C.strap(path,maxf(.003,float(p.yoke_thickness)*.0025),float(p.yoke_thickness)*.001,bone,Vector3.BACK))
  if parts.is_empty() or 'Grille' in parts:
   for j in int(p.grille_count):
    var t=(float(j)+.5)/int(p.grille_count)*2.-1.;var y=t*height*.35;var span=sqrt(maxf(0.,1.-t*t))*.34*width;var line=PackedVector3Array()
    for k in 13:
     var z=lerpf(-span,span,float(k)/12.);var x=depth*.5*sqrt(maxf(0.,1.-pow(y/(height*.5),2.)-pow(z/(width*.5),2.)))+.0004;line.append(origin+Vector3(sign_*x,y,z))
    groups.Grille.append(C.sweep(line,.00065,bone,'Round',0))
  if item.parameters.construction in ['Mic headset','Earpiece'] and side==item.side and (parts.is_empty() or 'Microphone' in parts):
   var start=origin+Vector3(0,-height*.25,width*.25);var end=Vector3(sign_*float(p.mic_offset)*.001,float(fit.eye_y)-float(p.mic_drop)*.001,float(fit.front)+float(p.mic_reach)*.001);var path=C.bezier(start,start+Vector3(0,-.025,.04),end+Vector3(sign_*.035,0,0),end,24)
   for i in path.size():path[i]=H.fit_radial(path[i],fit,ctx,.0015+float(p.mic_thickness)*.0005,true,false)
   groups.Microphone.append(C.sweep(path,float(p.mic_thickness)*.0005,bone,'Round',detail));groups.Microphone.append(C.ellipsoid(path[-1],Vector3(.008,.005,.005)*float(p.mic_size),bone,detail))
  for part in groups:
   if parts.is_empty() or part in parts:out[part+'_'+side]=C.physical_uv(C.merge(groups[part])) if not groups[part].is_empty() else null
 return out
