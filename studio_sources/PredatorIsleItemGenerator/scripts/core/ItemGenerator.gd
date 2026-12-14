extends RefCounted
## Canonical family design-plan entry point. No alternate public legacy generator.
const Registry=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const Backends=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ProfileBackendRegistry.gd")
const Backend=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/GenerationBackend.gd")
const Materials=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
const MeshCache=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/GeneratedMeshCache.gd")
const VERSION=3
static func _legacy_input_error(input:Dictionary)->String:
 if not Backend._finite(input):return "Legacy configuration contains nonfinite or unsupported data."
 for key in input:
  if not key in ["schema_version","version","generator_version","blueprint_id","seed","parameters","materials","attachments","quality","condition","lod"]:return "Unknown legacy configuration field: "+str(key)
 if input.has("schema_version") and (not (input.schema_version is int or input.schema_version is float) or float(input.schema_version)!=0.0):return "Unsupported legacy schema version."
 if input.has("version") and (not (input.version is int or input.version is float) or float(input.version)!=1.0):return "Unsupported legacy configuration version; expected 1."
 if input.has("generator_version") and (not input.generator_version is String or not input.generator_version in ["0.1.0","0.2.0","0.3.0"]):return "Unsupported legacy generator version."
 if not input.get("blueprint_id","") is String:return "Legacy blueprint ID must be a string."
 for key in ["parameters","materials","attachments"]:
  if input.has(key) and not input[key] is Dictionary:return "Legacy configuration field must be an object: "+key
 for value in input.get("attachments",{}).values():
  if not value is bool:return "Legacy attachment selections must be booleans, not strings or numbers."
 for value in input.get("materials",{}).values():
  if not value is String:return "Legacy component materials must be string identifiers."
 return ""
static func _schema3_input_error(input:Dictionary)->String:
 for key in ["components","parameters","attachments","body","appearance"]:
  if input.has(key) and not input[key] is Dictionary:return "Configuration field must be an object: "+key
 for id in input.get("components",{}):
  var state=input.components[id]
  if not state is Dictionary:return "Component state must be an object: "+str(id)
  if not state.get("enabled") is bool:return "Component enabled state must be boolean: "+str(id)
  if not state.get("material_id") is String:return "Component material must be a string identifier: "+str(id)
 for id in input.get("attachments",{}):
  var state=input.attachments[id]
  if state is bool:continue
  if not state is Dictionary:return "Attachment state must be boolean or an object: "+str(id)
  if state.has("enabled") and not state.enabled is bool:return "Attachment enabled state must be boolean: "+str(id)
  if state.has("parameters") and not state.parameters is Dictionary:return "Attachment parameters must be an object: "+str(id)
 return ""
static func _migrate(input:Dictionary)->Dictionary:
 if (input.get("schema_version",0) is int or input.get("schema_version",0) is float) and float(input.get("schema_version",0))==3.0:
  var shape_error=_schema3_input_error(input)
  if not shape_error.is_empty():return {"config":{},"warnings":[],"error":shape_error}
  return {"config":input.duplicate(true),"warnings":[]}
 var legacy_error=_legacy_input_error(input)
 if not legacy_error.is_empty():return {"config":{},"warnings":[],"error":legacy_error}
 var id:String=str(input.get("blueprint_id",""));var mapping=Registry.migration_for(id)
 if mapping.is_empty() or mapping.get("removed",false):return {"config":{},"warnings":[],"error":Registry.retired_reason(id)}
 var cfg=Registry.default_config(str(mapping.blueprint_id),str(mapping.profile_id));var p=Registry.get_profile(str(mapping.blueprint_id),str(mapping.profile_id))
 var notes=[str(mapping.get("note","Migrated configuration.")),"Geometry/material corrections may alter the old appearance; review this profile."]
 for key in ["seed","quality","condition","lod"]:
  if input.has(key):cfg[key]=input[key]
 for spec in p.get("parameters",[]):
  if input.get("parameters",{}).has(spec.id):
   var value=input.parameters[spec.id]
   if (value is int or value is float) and spec.has("min"):value=clampf(float(value),float(spec.min),float(spec.max))
   cfg.parameters[spec.id]=value
 for c in p.get("components",[]):
  var old_key:String=str(c.get("backend_material",c.id))
  # Older stations used a single worktop/shelf or frame/window material.
  # Carry that selection forward only when the new independent role is absent.
  if not input.get("materials",{}).has(old_key) and c.has("legacy_material_source"):
   old_key=str(c.legacy_material_source)
  if input.get("materials",{}).has(old_key):
   var material_id=Materials.canonical_id(str(input.materials[old_key]))
   if material_id in c.materials:cfg.components[c.id].material_id=material_id
  if c.id=="grip_wrap":cfg.components[c.id].enabled=bool(input.get("attachments",{}).get("grip_wrap",false))
 for a in p.get("attachments",[]):
  if bool(a.available):cfg.attachments[a.id]=bool(input.get("attachments",{}).get(a.id,false))
 return {"config":cfg,"warnings":notes}
static func normalize(input:Dictionary)->Dictionary:
 var migrated=_migrate(input);var source:Dictionary=migrated.config
 if source.is_empty():return {}
 var cfg=Registry.default_config(str(source.get("blueprint_id","")),str(source.get("profile_id","")))
 if cfg.is_empty():return {}
 for key in ["seed","condition","quality","lod"]:
  if source.has(key):cfg[key]=source[key]
 for key in ["seed","lod"]:
  if (cfg[key] is int or cfg[key] is float) and is_finite(float(cfg[key])) and float(cfg[key])==floor(float(cfg[key])):cfg[key]=int(cfg[key])
 for key in ["components","parameters","attachments","body","appearance"]:
  if source.get(key) is Dictionary:
   for name in source[key]:cfg[key][str(name)]=source[key][name].duplicate(true) if source[key][name] is Dictionary or source[key][name] is Array else source[key][name]
 var profile=Registry.get_profile(str(cfg.blueprint_id),str(cfg.profile_id))
 for component in profile.get("components",[]):
  if component.has("material_source") and cfg.components.has(component.material_source):cfg.components[component.id].material_id=cfg.components[component.material_source].material_id
  elif component.has("legacy_material_source") and not source.get("components",{}).has(component.id):
   var previous:String=str(component.legacy_material_source)
   if cfg.components.has(previous):
    var inherited:String=str(cfg.components[previous].material_id)
    if inherited in component.get("materials",[]):cfg.components[component.id].material_id=inherited
 return cfg
static func component_active(spec:Dictionary,states:Dictionary)->bool:
 return not spec.has("active_when") or bool(states.get(str(spec.active_when),{}).get("enabled",false))
static func validate(input:Dictionary)->Dictionary:
 var errors=[];var warnings=[]
 if not Backend._finite(input):return {"valid":false,"errors":["Configuration contains nonfinite numbers or unsupported data."],"warnings":[]}
 var version=input.get("schema_version",0)
 if not (version is int or version is float) or (float(version)!=0.0 and float(version)!=3.0):return {"valid":false,"errors":["Unsupported schema version; expected exact numeric 3 or a legacy configuration."],"warnings":[]}
 for key in ["components","parameters","attachments","body","appearance","materials"]:
  if input.has(key) and not input[key] is Dictionary:errors.append("Configuration field must be an object: "+key)
 for key in ["blueprint_id","profile_id","generator_version"]:
  if input.has(key) and not input[key] is String:errors.append("Configuration field must be a string: "+key)
 if not errors.is_empty():return {"valid":false,"errors":errors,"warnings":[]}
 var migrated=_migrate(input);warnings.append_array(migrated.get("warnings",[]))
 if migrated.config.is_empty():return {"valid":false,"errors":[str(migrated.get("error","Unknown family/profile."))],"warnings":warnings}
 var source:Dictionary=migrated.config
 for key in source:
  if not key in ["schema_version","generator_version","blueprint_id","profile_id","seed","components","parameters","attachments","condition","quality","lod","body","appearance"]:errors.append("Unknown configuration field: "+str(key))
 if source.get("generator_version","0.3.0")!="0.3.0":errors.append("Unsupported generator version.")
 var cfg=normalize(input)
 if cfg.is_empty():return {"valid":false,"errors":["Unknown family or profile."],"warnings":warnings}
 var p=Registry.get_profile(str(cfg.blueprint_id),str(cfg.profile_id))
 for field in ["quality","condition"]:
  if not (cfg[field] is float or cfg[field] is int) or float(cfg[field])<0 or float(cfg[field])>1:errors.append(field+" must be between0 and1.")
 if not (cfg.seed is int or cfg.seed is float) or float(cfg.seed)<0 or float(cfg.seed)>2147483647 or float(cfg.seed)!=floor(float(cfg.seed)):errors.append("Seed must be an integer in the supported range.")
 if not (cfg.lod is int or cfg.lod is float) or float(cfg.lod)<0 or float(cfg.lod)>2 or float(cfg.lod)!=floor(float(cfg.lod)):errors.append("LOD must be 0, 1 or 2.")
 var ids=[]
 for c in p.get("components",[]):
  ids.append(str(c.id));var state=cfg.components.get(c.id,{})
  if not state is Dictionary:errors.append("Invalid component state: "+str(c.id));continue
  for field in state:
   if not field in ["enabled","material_id"]:errors.append("Unknown component field: "+str(c.id)+" / "+str(field))
  if not state.get("enabled") is bool:errors.append("Component enabled state must be boolean: "+str(c.id))
  var active=component_active(c,cfg.components)
  var required=bool(c.get("required",false)) or (c.has("required_when") and bool(cfg.components.get(str(c.required_when),{}).get("enabled",false)))
  if state.get("enabled",false) and not bool(c.get("available",true)):errors.append("Built-in component unavailable: "+str(c.id))
  if active and required and not state.get("enabled",false):errors.append("Required component disabled: "+str(c.id))
  if active and state.get("enabled",false):
   for conflict in c.get("incompatible_with",[]):
    if cfg.components.get(conflict,{}).get("enabled",false):errors.append("Incompatible built-in components: "+str(c.id)+" and "+str(conflict))
  var mid:String=str(state.get("material_id",""))
  if not mid in c.get("materials",[]):errors.append("Material is not constructible for this component: "+str(c.id)+" / "+mid)
  elif active and state.get("enabled",false):
   var compatibility=Materials.compatibility(mid,str(c.id),str(cfg.blueprint_id));warnings.append_array(compatibility.get("warnings",[]))
   if not compatibility.get("constructible",true):errors.append("Material construction is unavailable for component: "+str(c.id))
 for key in cfg.components:
  if not str(key) in ids:errors.append("Unknown component: "+str(key))
 ids=[]
 for spec in p.get("parameters",[]):
  ids.append(str(spec.id));var value=cfg.parameters.get(spec.id)
  if spec.has("options"):
   var options=[]
   for option in spec.options:options.append(option.get("value",option.get("id")) if option is Dictionary else option)
   var matched:bool=value in options
   if value is int or value is float:
    for option in options:
     if (option is int or option is float) and float(option)==float(value):matched=true
   if not matched:errors.append("Invalid profile option: "+str(spec.id))
  elif not (value is int or value is float) or float(value)<float(spec.get("min",0)) or float(value)>float(spec.get("max",0)):errors.append("Parameter out of range: "+str(spec.id))
  elif spec.get("value_type","")=="integer" and float(value)!=floor(float(value)):errors.append("Parameter must be an integer: "+str(spec.id))
 for key in cfg.parameters:
  if not str(key) in ids:errors.append("Unknown design parameter: "+str(key))
 ids=[]
 for a in p.get("attachments",[]):
  ids.append(str(a.id));var state=cfg.attachments.get(a.id,false);var enabled=state.get("enabled",false) if state is Dictionary else state
  if state is Dictionary:
   for field in state:
    if not field in ["enabled","socket_id","definition_id","parameters"]:errors.append("Unsupported attachment field: "+str(a.id)+" / "+str(field))
   if state.has("definition_id") and state.definition_id!=a.id:errors.append("Attachment definition does not match the selected socket option: "+str(a.id))
   if state.has("parameters"):
    if not state.parameters is Dictionary:errors.append("Attachment parameters must be an object: "+str(a.id))
    else:
     var declared={}
     for spec in a.get("parameters",[]):declared[str(spec.id)]=spec
     for key in state.parameters:
      if not declared.has(str(key)):errors.append("Unsupported attachment parameter: "+str(a.id)+" / "+str(key));continue
      var spec:Dictionary=declared[str(key)];var value=state.parameters[key]
      if spec.has("options"):
       var accepted=false
       for option in spec.options:
        var expected=option.get("value",option.get("id")) if option is Dictionary else option
        if value==expected:accepted=true
       if not accepted:errors.append("Invalid attachment option: "+str(a.id)+" / "+str(key))
      elif not (value is int or value is float) or float(value)<float(spec.get("min",0)) or float(value)>float(spec.get("max",0)):errors.append("Attachment parameter out of range: "+str(a.id)+" / "+str(key))
      elif spec.get("value_type","")=="integer" and float(value)!=floor(float(value)):errors.append("Attachment parameter must be an integer: "+str(a.id)+" / "+str(key))
  if not enabled is bool:errors.append("Invalid attachment state: "+str(a.id));continue
  if enabled and not a.get("available",false):errors.append("Attachment/module unavailable: "+str(a.id))
  if enabled and state is Dictionary and state.get("socket_id",a.socket_id)!=a.socket_id:errors.append("Incompatible attachment socket: "+str(a.id))
 for key in cfg.attachments:
  if not str(key) in ids:errors.append("Unknown attachment: "+str(key))
 for key in cfg.appearance:
  if key!="form":errors.append("Unsupported appearance control: "+str(key))
  elif not cfg.appearance[key] is String or not cfg.appearance[key] in p.get("decorative_forms",[]):errors.append("Unsupported decorative form for this profile.")
 if not cfg.body.is_empty():errors.append("Use this profile's validated body-size design parameters; separate body fields are not implemented.")
 return {"valid":errors.is_empty(),"errors":errors,"warnings":warnings}
static func design_plan(cfg:Dictionary)->Dictionary:
 var p=Registry.get_profile(str(cfg.blueprint_id),str(cfg.profile_id));var bp=Backends.get_blueprint(str(p.get("backend_id","")))
 if p.has("required_assemblies"):bp.required_components=p.required_assemblies.duplicate()
 for component in p.get("conditional_assemblies",{}):
  if cfg.components.get(component,{}).get("enabled",false):
   for assembly in p.conditional_assemblies[component]:
    if not assembly in bp.get("required_components",[]):bp.required_components.append(assembly)
 # Independent, optional construction roles must actually be present when enabled.
 for spec in p.get("components",[]):
  if spec.has("legacy_material_source") and cfg.components.get(spec.id,{}).get("enabled",false):
   if not spec.id in bp.get("required_components",[]):bp.required_components.append(spec.id)
 var backend=Backends.default_config(str(p.get("backend_id","")))
 if backend.is_empty():return {"profile":p,"backend":{},"backend_blueprint":{},"components":cfg.components,"attachments":cfg.attachments}
 backend.parameters=cfg.parameters.duplicate(true);backend.seed=cfg.seed;backend.condition=cfg.condition;backend.quality=cfg.quality;backend.lod=cfg.lod;backend.profile_id=cfg.profile_id;backend.optional_components={};backend.materials={};backend.active_component_materials=[];backend.public_family_id=cfg.blueprint_id;backend.attachment_settings={};backend.visual_form=str(cfg.appearance.get("form","classic"))
 for c in p.get("components",[]):
  var state:Dictionary=cfg.components[c.id];backend.materials[str(c.get("backend_material",c.id))]=str(cfg.components[c.material_source].material_id) if c.has("material_source") and cfg.components.has(c.material_source) else str(state.material_id)
  if state.enabled and component_active(c,cfg.components):backend.active_component_materials.append({"id":str(c.id),"role":str(c.get("stat_role",c.id)),"material_id":backend.materials[str(c.get("backend_material",c.id))]})
  if not c.get("required",false):backend.optional_components[c.id]=bool(state.enabled) and component_active(c,cfg.components)
  if c.id=="grip_wrap":backend.attachments["grip_wrap"]=bool(state.enabled)
 for a in p.get("attachments",[]):
  var state=cfg.attachments.get(a.id,false);var key=str(a.get("backend_attachment",a.id));backend.attachments[key]=bool(state.get("enabled",false) if state is Dictionary else state)
  var settings={}
  for spec in a.get("parameters",[]):settings[str(spec.id)]=spec.get("default",0)
  if state is Dictionary:
   for parameter in state.get("parameters",{}):settings[parameter]=state.parameters[parameter]
  backend.attachment_settings[key]=settings
 return {"blueprint_id":cfg.blueprint_id,"profile":p,"backend":backend,"backend_blueprint":bp,"components":cfg.components.duplicate(true),"parameters":cfg.parameters.duplicate(true),"attachments":cfg.attachments.duplicate(true),"stages":["design_validation","profile_silhouette","component_construction","assembly","secondary_detail","materials","socketed_attachments","optimization_validation"],"backend_stage_note":"Existing repaired builders currently combine silhouette,construction,assembly and secondary detail internally; specialized profile builders expose these stages incrementally."}
static func selected_missing_assets(profile:Dictionary,cfg:Dictionary)->Array:
 var missing=[]
 for component in profile.get("components",[]):
  if not component_active(component,cfg.get("components",{})) or not cfg.get("components",{}).get(component.id,{}).get("enabled",false):continue
  for path in component.get("required_assets",[]):
   if not ResourceLoader.exists(str(path)) and not FileAccess.file_exists(str(path)):missing.append({"component":str(component.id),"path":str(path)})
 for attachment in profile.get("attachments",[]):
  var state=cfg.get("attachments",{}).get(attachment.id,false)
  if not bool(state.get("enabled",false) if state is Dictionary else state):continue
  for path in attachment.get("required_assets",[]):
   if not ResourceLoader.exists(str(path)) and not FileAccess.file_exists(str(path)):missing.append({"attachment":str(attachment.id),"path":str(path)})
 return missing
static func generate(input:Dictionary)->Dictionary:
 var checked=validate(input);var out={"status":"invalid","root":null,"triangles":0,"generation_ms":0.0,"stats":{},"validation":checked,"config":{},"blueprint":{},"design_plan":{}}
 if not checked.valid:return out
 var cfg=normalize(input);var plan=design_plan(cfg);out.config=cfg;out.design_plan=plan;out.blueprint=Registry.get_blueprint(str(cfg.blueprint_id))
 if not plan.profile.get("available",false) or plan.backend.is_empty():out.status="missing_asset" if out.blueprint.kind=="firearm" or plan.profile.get("availability","")=="missing_asset" else "unsupported_profile";checked.warnings.append(str(plan.profile.get("unavailable_reason","Distinct profile geometry is not available; no substitute was generated.")));return out
 var missing=selected_missing_assets(plan.profile,cfg)
 if not missing.is_empty():
  out.status="missing_asset";out.missing_assets=missing;checked.warnings.append("A selected component or attachment requires missing exact assets: "+str(missing));return out
 var cache_start=Time.get_ticks_usec()
 var cache_config:Dictionary=cfg.duplicate(true)
 if float(cache_config.quality)>=1.0:cache_config.seed=731
 var cache_key=JSON.stringify(cache_config).sha256_text()
 var cacheable=str(plan.backend_blueprint.get("method",""))!="premade"
 var cached=MeshCache.fetch(cache_key) if cacheable else {}
 if not cached.is_empty():
  for key in ["root","triangles","stats"]:out[key]=cached[key]
  out.root.set_meta("item_config",cfg.duplicate(true))
  out.status="ready";out.cache_hit=true;out.generation_ms=float(Time.get_ticks_usec()-cache_start)/1000.0
  checked.warnings.append_array(cached.warnings)
  return out
 var result=Backend.generate(plan.backend,plan.backend_blueprint)
 for key in ["status","root","triangles","generation_ms","stats"]:out[key]=result[key]
 checked.errors.append_array(result.validation.errors);checked.warnings.append_array(result.validation.warnings);checked.valid=checked.errors.is_empty()
 if out.root!=null:
  _canonicalize_component_metadata(out.root,plan.profile)
  out.root.set_meta("construction_method",str(plan.profile.get("generation_method",out.blueprint.get("method","procedural"))))
  out.root.set_meta("construction_provenance",str(plan.profile.get("provenance_note","")))
  out.root.set_meta("item_config",cfg.duplicate(true));out.root.set_meta("blueprint_id",cfg.blueprint_id);out.root.set_meta("profile_id",cfg.profile_id);out.root.set_meta("schema_version",3);out.root.set_meta("visually_verified",false)
 if out.root!=null and out.status=="ready" and checked.valid and cacheable:
  MeshCache.store_result(cache_key,out.root,int(out.triangles),out.stats,result.validation.warnings)
 out.cache_hit=false
 return out
static func _canonicalize_component_metadata(root:Node,profile:Dictionary)->void:
 var reverse={};var canonical=[]
 for component in profile.get("components",[]):
  var id=str(component.id);canonical.append(id);var backend=str(component.get("backend_material",id))
  if reverse.has(backend) and reverse[backend]!=id:reverse[backend]=""
  else:reverse[backend]=id
 var ids=[];var pending=[root]
 while not pending.is_empty():
  var node:Node=pending.pop_back();pending.append_array(node.get_children())
  if not node.has_meta("component_id"):continue
  var old=str(node.get_meta("component_id"));var mapped=old if old in canonical else str(reverse.get(old,old))
  if mapped.is_empty():mapped=old
  if mapped!=old:node.set_meta("backend_component_id",old);node.set_meta("component_id",mapped)
  if not mapped in ids:ids.append(mapped)
 root.set_meta("component_ids",ids)
static func clear_cache()->void:
 MeshCache.clear()
 var premade=load("res://studio_sources/PredatorIsleItemGenerator/scripts/core/PremadeAssetLoader.gd")
 if premade and premade.has_method("clear_cache"):premade.clear_cache()
static func triangle_count(node:Node)->int:return Backend.triangle_count(node)
static func _finite(value:Variant,depth:int=0)->bool:return Backend._finite(value,depth)
