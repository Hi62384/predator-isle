extends RefCounted
const C=preload('res://character_lab/scripts/accessories/components.gd')
const R=preload('res://character_lab/scripts/accessories/rings.gd')
static func build(point:Vector3,tangent:Vector3,axis:Vector3,radial:Vector3,width:float,length_:float,height:float,style:String,bone:int,detail:int)->ArrayMesh:
 var pieces=[];var basis=Basis(tangent,axis,radial);var half=length_*.5
 if style in ['Classic buckle','Pin buckle']:
  var rim=PackedVector3Array()
  for i in 25:
   var a=TAU*(i%24)/24.;rim.append(point+tangent*signf(cos(a))*pow(absf(cos(a)),.25)*half+axis*signf(sin(a))*pow(absf(sin(a)),.25)*width*.6+radial*height)
  pieces.append(C.sweep(rim,height*.5,bone,'Round',detail))
  var pivot=point+radial*height-tangent*(half*.72 if style=='Pin buckle' else 0.)
  pieces.append(C.sweep(PackedVector3Array([pivot-axis*width*.55,pivot+axis*width*.55]),height*.4,bone,'Round',detail))
  if style=='Pin buckle':pieces.append(C.sweep(PackedVector3Array([pivot,pivot+tangent*length_*.6+radial*height*.5,pivot+tangent*length_*.72]),height*.28,bone,'Round',detail))
 else:
  # Closed, layered folding-clasp plates with real hinge barrels. Not an
  # opening simulation; the two constructions retain distinct mechanisms.
  var count=2 if style=='Butterfly clasp' else 1
  for i in count:
   var segment=length_/count;var x=(i-(count-1)*.5)*segment;var rim=PackedVector3Array()
   for j in 25:
    var a=TAU*(j%24)/24.;rim.append(Vector3(x+signf(cos(a))*pow(absf(cos(a)),.25)*segment*.47,signf(sin(a))*pow(absf(sin(a)),.25)*width*.46,height))
   pieces.append(R._transform(C.sheet(rim,Vector3(x,0,height),height*.65,height*.08,bone),Transform3D(basis,point)))
  for side in [-1.,1.]:
   var hinge=point+tangent*half*side+radial*height*.55
   pieces.append(C.sweep(PackedVector3Array([hinge-axis*width*.43,hinge+axis*width*.43]),height*.38,bone,'Round',detail))
  var latch=point+radial*height*1.2+tangent*(half*.45 if style=='Folding clasp' else 0.)
  pieces.append(R._transform(C.ellipsoid(Vector3.ZERO,Vector3(length_*.14,width*.28,height*.18),bone,detail),Transform3D(basis,latch)))
  for side in [-1.,1.]:
   var button=point+axis*width*.5*side+radial*height*.7
   pieces.append(C.sweep(PackedVector3Array([button,button+axis*height*.45*side]),height*.3,bone,'Round',detail))
 return C.merge(pieces)
