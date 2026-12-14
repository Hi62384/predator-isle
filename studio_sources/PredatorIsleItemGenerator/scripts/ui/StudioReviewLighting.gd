extends RefCounted
## Independent art-review environment; never changes the playable world's weather.
## An actual ambientCG HDR panorama is used if installed. The fallback is
## explicitly identified, and uses a neutral studio sky rather than a flat sun.
const Palette=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/AmbientCGPalette.gd")
static var _environment:Environment

static func environment(owner:Node)->Environment:
 if _environment:return _environment
 var result:=Environment.new()
 result.background_mode=Environment.BG_COLOR
 result.background_color=Color(.105,.115,.13)
 result.ambient_light_source=Environment.AMBIENT_SOURCE_COLOR
 result.ambient_light_color=Color(.77,.82,.88)
 result.ambient_light_energy=.68
 result.tonemap_mode=Environment.TONE_MAPPER_FILMIC
 result.fog_enabled=false
 result.glow_enabled=false
 result.set_meta("review_light_source","neutral studio fallback")
 if DisplayServer.get_name()!="headless":
  var sky:=Sky.new()
  var barrier:=owner.get_tree().root.get_node_or_null("RuntimeShutdownBarrier")
  if barrier and barrier.has_method("RetainStudioSky"):barrier.call("RetainStudioSky",sky)
  sky.radiance_size=Sky.RADIANCE_SIZE_128
  sky.process_mode=Sky.PROCESS_MODE_QUALITY
  var panorama:=Palette.panorama()
  if panorama:
   var mat:=PanoramaSkyMaterial.new()
   mat.panorama=panorama;mat.energy_multiplier=.72
   sky.sky_material=mat
   result.set_meta("review_light_source","ambientCG DayEnvironmentHDRI025")
  else:
   var mat:=ProceduralSkyMaterial.new()
   mat.sky_top_color=Color(.58,.64,.72)
   mat.sky_horizon_color=Color(.90,.91,.92)
   mat.ground_bottom_color=Color(.16,.17,.19)
   mat.ground_horizon_color=Color(.36,.38,.41)
   sky.sky_material=mat
  result.sky=sky
  result.ambient_light_source=Environment.AMBIENT_SOURCE_SKY
  result.ambient_light_sky_contribution=.86
  result.reflected_light_source=Environment.REFLECTION_SOURCE_SKY
 _environment=result
 return result

static func create_lights(parent:Node3D)->Array[DirectionalLight3D]:
 var lights:Array[DirectionalLight3D]=[]
 var descriptions:Array=[
  ["ReviewKey",Vector3(-38,-38,0),Color(1,.96,.90),1.06,true],
  ["ReviewFill",Vector3(-20,52,0),Color(.83,.91,1),.32,false],
  ["ReviewRim",Vector3(-28,158,0),Color(.95,.97,1),.42,false]
 ]
 for row in descriptions:
  var light:=DirectionalLight3D.new()
  light.name=row[0];light.rotation_degrees=row[1];light.light_color=row[2];light.light_energy=row[3]
  light.shadow_enabled=row[4];light.shadow_bias=.035;light.shadow_normal_bias=.25
  if light.shadow_enabled:light.shadow_blur=1.8
  parent.add_child(light);lights.append(light)
 return lights
