extends RefCounted
## Single public schema3 catalog. Repaired legacy builders are private profile backends.
const Backends=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ProfileBackendRegistry.gd")
const Forms=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/SeedStructure.gd")
static var _definitions:Dictionary={}
static var _profiles:Dictionary={}
static var _migration:Dictionary={}
static func _ensure()->void:
 if not _definitions.is_empty():return
 var data=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleItemGenerator/definitions/families.json"))
 if data is Array:
  for row in data:_definitions[str(row.id)]=row
 var p=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleItemGenerator/definitions/profiles.json"));if p is Dictionary:_profiles=p
 var m=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleItemGenerator/definitions/legacy_family_migration.json"));if m is Dictionary:_migration=m
static func all()->Array:
 _ensure();var result=[]
 for id in _definitions:result.append(get_blueprint(id))
 return result
static func get_blueprint(id:String)->Dictionary:
 _ensure()
 if not _definitions.has(id):return {}
 var d:Dictionary=_definitions[id].duplicate(true);var any_available=false
 for p in profiles(id):any_available=any_available or bool(p.available)
 d.geometry_available=any_available;d.availability="available" if any_available else ("missing_asset" if d.kind=="firearm" else "unsupported_profile");d.visually_verified=false;d.supports_static_collision=id=="building_module"
 return d
static func profiles(id:String)->Array:
 _ensure();var result=[]
 for source in _profiles.get(id,[]):
  var p:Dictionary=source.duplicate(true)
  var bp:Dictionary=Backends.get_blueprint(str(p.get("backend_id","")))
  # Family-profile backends may deliberately have no legacy material table.
  # Handheld torch profiles use the shared raw branch builder directly.
  if "stick" in bp.get("materials",{}).get("handle",[]) or (id=="torch" and str(p.id) in ["small","large"]):
   for component in p.get("components",[]):
    if str(component.get("backend_material",component.id))=="handle" and "hardwood" in component.get("materials",[]) and not "stick" in component.materials:component.materials.append("stick")
  if str(bp.get("method",""))!="premade":p.decorative_forms=Forms.decorative_options(id,str(p.id))
  if bp.is_empty() or bp.get("availability","")!="available":p.available=false;p.geometry_available=false;p.unavailable_reason="Required exact model or geometry backend is unavailable."
  for dependency in p.get("required_assets",[]):
   if not ResourceLoader.exists(str(dependency)) and not FileAccess.file_exists(str(dependency)):
    p.available=false;p.geometry_available=false;p.availability="missing_asset";p.unavailable_reason="Required exact profile asset missing: "+str(dependency)
    break
  result.append(p)
 return result
static func get_profile(id:String,profile_id:String)->Dictionary:
 for p in profiles(id):
  if str(p.id)==profile_id:return p
 return {}
static func default_config(id:String,profile_id:String="")->Dictionary:
 var d=get_blueprint(id)
 if d.is_empty():return {}
 if profile_id.is_empty():profile_id=str(d.default_profile)
 var p=get_profile(id,profile_id)
 if p.is_empty():return {}
 var components={};var parameters={};var attachments={}
 for c in p.get("components",[]):components[str(c.id)]={"enabled":bool(c.get("enabled_default",true)),"material_id":str(c.get("default_material",""))}
 for parameter in p.get("parameters",[]):parameters[str(parameter.id)]=parameter.get("default",0)
 for a in p.get("attachments",[]):attachments[str(a.id)]=bool(a.get("default",false))
 return {"schema_version":3,"generator_version":"0.3.0","blueprint_id":id,"profile_id":profile_id,"seed":731,"components":components,"parameters":parameters,"attachments":attachments,"condition":.92,"quality":.8,"lod":1,"body":{},"appearance":{}}
static func migration_for(id:String)->Dictionary:
 _ensure();return _migration.get(id,{}).duplicate(true)
static func retired_reason(id:String)->String:
 var m=migration_for(id)
 if m.get("removed",false):return str(m.get("reason","Removed item."))
 if not m.is_empty():return ""
 if get_blueprint(id).is_empty():return "Legacy item is not included in the new family catalog; no substitute was generated."
 return ""

static func profiles_for_method(id:String,method:String)->Array:
 _ensure();var result=[];var family:Dictionary=_definitions.get(id,{})
 for profile in profiles(id):
  if method.is_empty() or str(profile.get("generation_method",family.get("method","")))==method:result.append(profile)
 return result
