extends RefCounted
## Bounded per-model reuse: reuse only mathematically identical authored ageing textures.
const Wear=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/materials/ConditionWear.gd")
static var textures:Dictionary={}
static var hits=0
static func clear():textures.clear();hits=0
static func material(source:StandardMaterial3D,id:String,condition:float,quality:float,seed_value:int)->StandardMaterial3D:
 var mat:StandardMaterial3D=source.duplicate();mat.set_meta("preserve_authored_surface_maps",true)
 var wear=clampi(roundi((1-condition)*20),0,20);var craft=clampi(roundi((1-quality)*20),0,20)
 if wear==0 and craft==0:return mat
 var family=Wear.family(id);var kind="metal" if mat.metallic>.5 else "organic" if family in ["wood","bamboo","leather","bone"] else "cloth" if family=="fiber" else "hard"
 var source_id=source.albedo_texture.get_instance_id() if source.albedo_texture else 0
 var key="%s/%s/%s/%s/%s/%s"%[source_id,family,kind,wear,craft,posmod(seed_value,5)]
 if textures.has(key):
  hits+=1;var entry=textures[key];mat.albedo_texture=entry.albedo
  if wear>0 and family in ["ferrous","copper"]:mat.metallic_texture=entry.metallic;mat.metallic_texture_channel=BaseMaterial3D.TEXTURE_CHANNEL_RED
  mat.roughness=clampf(mat.roughness+(1-condition)*.14+(1-quality)*.12,.08,.98);mat.normal_scale*=1+(1-quality)*.65
  mat.set_meta("wear_family",family);mat.set_meta("condition",condition);mat.set_meta("construction_quality",quality)
 else:
  Wear.apply(mat,id,condition,quality,seed_value)
  if textures.size()>=16:textures.erase(textures.keys()[0])
  textures[key]={"albedo":mat.albedo_texture,"metallic":mat.metallic_texture}
 return mat
