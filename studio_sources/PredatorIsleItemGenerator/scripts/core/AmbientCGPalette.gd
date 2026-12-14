extends RefCounted
## Local-only, complete-map ambientCG palette. The optional acquisition tool
## runs during development/CI, never during play. Missing packs retain their
## existing material rather than presenting an unrelated scan as an exact one.
const ROOT="res://studio_sources/PredatorIsleItemGenerator/assets/materials/ambientcg/"
static var _manifest:Dictionary={}
static var _textures:Dictionary={}

static func manifest()->Dictionary:
 if _manifest.is_empty():
  var parsed=JSON.parse_string(FileAccess.get_file_as_string(ROOT+"palette.json"))
  if parsed is Dictionary:_manifest=parsed
 return _manifest

static func _texture(path:String)->Texture2D:
 if _textures.has(path):return _textures[path]
 var result:Texture2D=null
 if ResourceLoader.exists(path):result=load(path) as Texture2D
 elif FileAccess.file_exists(path):
  var img:=Image.load_from_file(path)
  if img and not img.is_empty():
   img.generate_mipmaps()
   result=ImageTexture.create_from_image(img)
 if result:_textures[path]=result
 return result

static func maps(asset:String)->Dictionary:
 var result:Dictionary={}
 for role in ["Color","NormalGL","Roughness"]:
  var texture:=_texture(ROOT+asset+"/"+asset+"_2K-JPG_"+role+".jpg")
  if not texture:return {}
  result[role]=texture
 var metal:=_texture(ROOT+asset+"/"+asset+"_2K-JPG_Metalness.jpg")
 if metal:result["Metalness"]=metal
 return result

static func apply(material:StandardMaterial3D,id:String)->bool:
 var spec:Dictionary=manifest().get("materials",{}).get(id,{})
 if spec.is_empty():return false
 var asset:String=str(spec.asset)
 var source:=maps(asset)
 var exact:bool=not source.is_empty()
 if not exact and spec.has("fallback"):
  asset=str(spec.fallback);source=maps(asset)
 if source.is_empty():return false
 material.albedo_texture=source.Color
 material.normal_texture=source.NormalGL
 material.roughness_texture=source.Roughness
 material.normal_enabled=true
 material.normal_scale=float(spec.normal)
 material.roughness=float(spec.rough)
 material.roughness_texture_channel=BaseMaterial3D.TEXTURE_CHANNEL_RED
 var tint:Array=spec.tint
 material.albedo_color=Color(float(tint[0]),float(tint[1]),float(tint[2]),1)
 if material.metallic>.5 and source.has("Metalness"):
  material.metallic_texture=source.Metalness
  material.metallic_texture_channel=BaseMaterial3D.TEXTURE_CHANNEL_RED
 var tile:=Vector2(float(spec.tile[0]),float(spec.tile[1]))
 material.set_meta("physical_tile_m",maxf(tile.x,tile.y))
 material.set_meta("physical_tile_m_uv",tile)
 material.set_meta("ambientcg_asset",asset)
 material.set_meta("ambientcg_preferred_asset",str(spec.asset))
 material.set_meta("ambientcg_exact_source",exact)
 material.set_meta("surface_source","ambientCG "+asset+" (CC0)"+("" if exact else " — visual stone fallback"))
 material.set_meta("preserve_scan_detail",true)
 return true

static func panorama()->Texture2D:
 var folder:String=ROOT+str(manifest().get("hdri",{}).get("asset","DayEnvironmentHDRI025"))+"/"
 for extension in ["hdr","exr"]:
  var texture:=_texture(folder+"Environment."+extension)
  if texture and texture.get_height()>0 and absf(float(texture.get_width())/float(texture.get_height())-2.0)<.03:return texture
 return null
