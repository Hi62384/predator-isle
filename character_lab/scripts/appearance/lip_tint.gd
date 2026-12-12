extends RefCounted
## Cosmetic color only. UV coverage follows the actual external vermilion.
static var texture:Texture2D
static var coverage=PackedByteArray()
static func mask()->Texture2D:
 if texture==null:texture=load('res://character_lab/assets/appearance/lip_tint_mask.png')
 return texture
static func mask_bytes()->PackedByteArray:
 if coverage.is_empty():
  var image=mask().get_image()
  if image.is_compressed():image.decompress()
  image.clear_mipmaps();image.convert(Image.FORMAT_L8);coverage=image.get_data()
 return coverage
static func blend(base:Color,tint:Color,amount:float)->Color:
 # Preserve the existing albedo's fine luminance variation, rather than paint
 # a flat RGB slab. Normals, pore strength, roughness and lighting are untouched.
 var variation=clampf((base.r*.2126+base.g*.7152+base.b*.0722)/.42,.2,1.8)
 return base.lerp(Color(tint.r*variation,tint.g*variation,tint.b*variation,base.a),clampf(amount,0.,1.))
