extends RefCounted
## One rooted chest composition: rib frame, pectoral bed, then breast envelope.
## All coordinates are authored on the shipped source/display correspondence.
## No global scale, whole-torso fairing, detached masses or runtime mesh searches.
static var frame:Dictionary={}
static var pectorals:Dictionary={}

static func dependency(values:Dictionary)->Array:
 var torso:Dictionary=values.get('_curves',{}).get('torso',{})
 var core:Dictionary=torso.get('core',{})
 var tissue:Array=torso.get('tissue',[])
 var definition=float(torso.get('local_tissue',{}).get('Chest',tissue[4] if tissue.size()>4 else 0.))
 return [float(core.get('chest',0.)),float(core.get('chest_width',0.)),clampf(definition,0.,1.),clampf(float(core.get('fat',0.)),0.,1.),float(values.get('_breast_size',core.get('breast_size',0.))),float(values.get('_breast_firmness',core.get('breast_firmness',0.))),float(values.get('_breast_height',core.get('breast_height',0.))),float(values.get('_breast_separation',core.get('breast_separation',0.))),float(values.get('_breast_side_size',core.get('breast_side_size',0.)))]

static func _wall(coefficients:Array,u:float,v:float)->float:
 return coefficients[0]+coefficients[1]*u+coefficients[2]*v+coefficients[3]*u*u+coefficients[4]*u*v+coefficients[5]*v*v

static func apply(source:PackedVector3Array,rest:PackedVector3Array,values:Dictionary)->PackedVector3Array:
 var settings=dependency(values)
 var chest=float(settings[0]);var rib=float(settings[1]);var definition=float(settings[2])*pow(1.-float(settings[3]),2.)
 var cup=clampf(float(settings[4]),-1.,1.);var firmness=clampf(float(settings[5]),-1.,1.)
 var height=clampf(float(settings[6]),-.7,.7);var separation=clampf(float(settings[7]),-1.,1.);var side_size=clampf(float(settings[8]),-1.,1.)
 var breast_active=absf(cup)+absf(firmness)+absf(height)+absf(separation)+absf(side_size)>.000001
 if is_zero_approx(chest) and is_zero_approx(rib) and definition<.000001 and not breast_active:return source
 if frame.is_empty():frame=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/chest_frame.json'))
 if not is_zero_approx(rib):
  # Thoracic breadth fades before the axillary arm membership. It cannot drag
  # the deltoid, shoulder spacing, neck or posterior depth along with it.
  for row in frame.rib_records:
   var vi=int(row[0]);source[vi].x+=signf(rest[vi].x)*rib*.038*float(row[1])
 var breast_base=source.duplicate()
 if not is_zero_approx(chest) or definition>.000001:
  if pectorals.is_empty():pectorals=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/pectoral_shapes.json'))
  var mass=maxf(chest,0.)*1.35
  var relief=definition*sqrt(1.+mass)
  for row in pectorals.records:
   var soft=Vector3(row[1],row[2],row[3]);var detailed=Vector3(row[4],row[5],row[6])
   source[int(row[0])]+=soft*mass+(detailed-soft)*relief
   if chest<0.:source[int(row[0])]+=Vector3(row[7],row[8],row[9])*(-chest)*2.
 if not breast_active:return source
 # Breast anatomy is rooted in the rib wall BEFORE pec relief. Firmness of
 # little or absent breast tissue must not erase an independently defined pec.
 # Substantial breast tissue can naturally cover the underlying muscle sheet.
 var walls:Array=[];var depths:Array=[]
 for side_index in 2:
  var data:Dictionary=frame.wall[side_index];var coefficients:Array=[]
  for j in 6:
   var coefficient=0.
   for k in data.indices.size():coefficient+=float(data.coefficients[j][k])*breast_base[int(data.indices[k])].z
   coefficients.append(coefficient)
  var pole=Vector3.ZERO
  for anchor in frame.pole_anchors[side_index]:pole+=breast_base[int(anchor[0])]*float(anchor[1])
  walls.append(coefficients);depths.append(maxf(pole.z-float(coefficients[0]),.004))
 var pole_x=float(frame.pole[0]);var pole_y=float(frame.pole[1]);var radii:Array=frame.radii
 var exponent=.62-firmness*.12
 # Integral of (1-r^2)^exponent is pi/(exponent+1). Firmness redistributes
 # upper/lower fullness at matched envelope volume, independently of tip height.
 var volume_factor=(exponent+1.)/1.62
 var transport_radii:Array=frame.get("transport_radii",radii)
 var spread=side_size*.48+maxf(cup,0.)*.16
 for row in frame.records:
  var vi=int(row[0]);var p=rest[vi];var side_index=0 if p.x>=0. else 1;var side=signf(p.x)
  var dx=absf(p.x)-pole_x;var dy=p.y-pole_y
  var u=dx/float(radii[0] if dx<0. else radii[1]);var v=dy/float(radii[2] if dy<0. else radii[3])
  var radial=maxf(1.-u*u-v*v,0.);var support=float(row[1]);var envelope=pow(radial,exponent)*smoothstep(0.,.13,radial)*support
  var depth=float(depths[side_index]);var natural_presence=smoothstep(.012,.048,depth)
  var reshape=maxf(smoothstep(0.,.70,absf(cup)),absf(firmness)*natural_presence)
  var blend=smoothstep(0.,.25,radial)*support*reshape
  var coefficients:Array=walls[side_index];var bu=float(row[2]);var bv=float(row[3])
  var wall=_wall(coefficients,bu,bv)
  # Cancel the local bed tangent at the material pole so the visible nipple
  # and forward apex stay together rather than leaving a tip above the texture.
  var tangent=(float(coefficients[1])*bu+float(coefficients[2])*bv)*envelope
  var model=wall-tangent+depth*envelope*volume_factor
  var growth=(float(frame.projection_m)*maxf(cup,0.)+depth*minf(cup,0.))*envelope*volume_factor
  var max_growth=float(frame.projection_m)*maxf(cup,0.)*envelope*volume_factor
  var coverage=smoothstep(.035,.105,max_growth+depth*envelope*natural_presence)
  var pec_delta=source[vi].z-breast_base[vi].z
  source[vi].z=lerpf(breast_base[vi].z,model,blend)+growth+pec_delta*(1.-coverage)
  # Height, separation and side fullness transport this same rooted material
  # chart. Small flow steps retain its attachment instead of translating an
  # abruptly saturated patch; size itself has no downward component.
  if absf(height)+absf(separation)+absf(spread)>.000001:
   var chart=Vector2(dx,dy)
   for step in 12:
    var fu=chart.x/float(transport_radii[0] if chart.x<0. else transport_radii[1]);var fv=chart.y/float(transport_radii[2] if chart.y<0. else transport_radii[3])
    var influence=pow(maxf(1.-fu*fu-fv*fv,0.),2.)*support/12.
    var medial_guard=smoothstep(0.,.060,maxf(chart.x+pole_x,0.))
    chart+=Vector2((separation*.027+chart.x*spread)*medial_guard,height*.050)*influence
   var lateral=side*(chart.x-dx)
   if lateral*source[vi].x<0.:
    var room=maxf(absf(source[vi].x)-.001,1.e-7)
    lateral=-signf(source[vi].x)*room*(1.-exp(-absf(lateral)/room))
   source[vi].x+=lateral;source[vi].y+=chart.y-dy
 return source
