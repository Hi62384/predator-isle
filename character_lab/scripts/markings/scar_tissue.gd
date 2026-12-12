extends RefCounted
## Float-valued, UV-seam-coherent tissue detail for two explicit scar profiles.
static var _texture:Texture2D
static var _image:Image
static func texture()->Texture2D:
 if _texture==null:_texture=load('res://character_lab/assets/appearance/scar_tissue.res')
 return _texture
static func sample(uv:Vector2)->Color:
 if _image==null:_image=texture().get_image()
 var p=uv.clamp(Vector2.ZERO,Vector2.ONE)*Vector2(_image.get_size())-Vector2(.5,.5);var x=int(floor(p.x));var y=int(floor(p.y));var f=p-Vector2(x,y)
 var x0=clampi(x,0,_image.get_width()-1);var x1=clampi(x+1,0,_image.get_width()-1);var y0=clampi(y,0,_image.get_height()-1);var y1=clampi(y+1,0,_image.get_height()-1)
 return _image.get_pixel(x0,y0).lerp(_image.get_pixel(x1,y0),f.x).lerp(_image.get_pixel(x0,y1).lerp(_image.get_pixel(x1,y1),f.x),f.y)
static func height(style:int,depth:float,coverage:float,healing:float,detail:float,field:Color)->float:
 var shape=smoothstep(0.,1.,clampf(coverage,0.,1.));var tissue=(field.r if style==3 else field.g)*2.-1.
 return depth*shape*((.24 if style==3 else .14)+(.055 if style==3 else .07)*detail*tissue*(1.-healing*.35))
static func pigment(detail:float,healing:float,field:Color)->float:return 1.+(field.b-.5)*detail*.24*(1.-healing*.3)
static func roughness(base:float,detail:float,healing:float,field:Color)->float:return clampf(base+(field.a-.5)*detail*.20*(1.-healing*.5),0.,1.)
