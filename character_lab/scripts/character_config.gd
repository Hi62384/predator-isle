extends RefCounted
class_name PredatorLabCharacterConfig

const Limbs=preload('res://character_lab/scripts/limb_controls.gd')
const BeardSculpt=preload('res://character_lab/scripts/grooming/beard_sculpt.gd')
const PaintLayers=preload('res://character_lab/scripts/markings/paint_layers.gd')
const SculptLayers=preload('res://character_lab/scripts/sculpt/sculpt_layers.gd')
const GroomGuides=preload('res://character_lab/scripts/grooming/groom_guides.gd')
const Curves=preload("res://character_lab/scripts/curve_profiles.gd")
const Shapes=preload("res://character_lab/scripts/shape_controls.gd")
const VERSION := 8
const ASSET_VERSION := "hm08-rebuild-1"
const MAX_JSON_BYTES := 134217728
const PAIRED_FACE_FIELDS=['nose_tip_height','upper_lip_roll','lower_lip_roll','eye_width','eye_height_scale','eye_opening','eye_depth','upper_lid_arch','lower_lid_arch','ear_size']
static func is_paired_property(key:String)->bool:
 return key.begins_with('facial_hair.') or key.begins_with('morphs.head_shape_') or load('res://character_lab/scripts/anatomy/lip_shapes.gd').paired(key) or key.begins_with('morphs.detail_') or key.begins_with('body_hair.regions.') or key.begins_with('eyebrows.') or key.begins_with('eyelashes.') or key.begins_with('eyes.') or (key.begins_with('morphs.') and key.trim_prefix('morphs.') in PAIRED_FACE_FIELDS)


static func fresh() -> Dictionary:
 return {"clothing":load("res://character_lab/scripts/clothing/state.gd").defaults(),"accessory_collection":load("res://character_lab/scripts/accessories/definitions.gd").defaults(),"editor":{"mesh_quality":4},"side_overrides":{},"tool_sides":{},"prosthesis":{"side":"None","shell_color":"#30353c","metal_color":"#9b8b71"},"beard_sculpt":BeardSculpt.defaults(),"limb_controls":Limbs.defaults(),"sculpt_mirror":true,"hair_mesh_layers":load("res://character_lab/scripts/grooming/hair_mesh_layers.gd").defaults(),"paint_layers":PaintLayers.defaults(),"sculpt_layers":SculptLayers.defaults(),"groom_edit":GroomGuides.defaults(),"dimension_version":1,"dimensions":{"height_m":1.68,"shoulder_cm":34.4,"exaggerated":false,"legacy_geometry":false},"face_symmetry":true,"face_edit_side":"Left","reset_values":{},"reset_curves":Curves.defaults(),"body_template":"Custom / Androgynous","template_version":1,"curve_version":1,"curves":Curves.defaults(),"appearance_version":VERSION,"asset_version":ASSET_VERSION,"base_template":"hm08", "name":"New Survivor","seed":12345,"morphs":{},"skin":{},"eyes":{},"markings":{},"hair":{},"facial_hair":{},"eyebrows":{},"body_hair":{},"accessories":{},"equipment":{},"underwear":{},"locks":{},"symmetry_lock":true,"gameplay_collision":"standard_survivor"}

static func get_value(config: Dictionary, key: String, fallback = null):
 if is_paired_property(key):
  var base=get_value_raw(config,key,fallback);var sides:Dictionary=config.get('side_overrides',{}).get(key,{})
  if not config.get('face_symmetry',true):return sides.get(str(config.get('face_edit_side','Left')).to_lower(),base)
  var left=sides.get('left',base);var right=sides.get('right',base)
  if (left is float or left is int) and (right is float or right is int):return (float(left)+float(right))*.5
  return left
 return get_value_raw(config,key,fallback)
static func get_value_raw(config: Dictionary, key: String, fallback = null):
 if key.begins_with("sculpt."):return Shapes.get_value(config,key)
 var cursor = config
 for part in key.split("."):
  if not cursor is Dictionary or not cursor.has(part): return fallback
  cursor = cursor[part]
 return cursor

static func set_value(config: Dictionary, key: String, value) -> void:
 if is_paired_property(key):
  if not config.has('side_overrides'):config.side_overrides={}
  if not config.get('face_symmetry',true):
   if not config.side_overrides.has(key):config.side_overrides[key]={}
   var side='right' if config.get('face_edit_side','Left')=='Right' else 'left'
   config.side_overrides[key][side]=value
   return
  config.side_overrides.erase(key) # An explicit symmetrical edit, not toggling, writes both.
 set_value_raw(config,key,value)
static func set_value_raw(config: Dictionary, key: String, value) -> void:
 if key.begins_with("sculpt."):Shapes.set_value(config,key,float(value));return
 var parts = key.split(".")
 var cursor: Dictionary = config
 for i in range(parts.size()-1):
  if not cursor.get(parts[i]) is Dictionary: cursor[parts[i]] = {}
  cursor = cursor[parts[i]]
 cursor[parts[-1]] = value

static func with_defaults(config: Dictionary, controls: Array) -> Dictionary:
 var out = fresh()
 for key in ["clothing","accessory_collection","editor","side_overrides","tool_sides","name","seed","symmetry_lock","locks","curves","curve_version","body_template","template_version","dimensions","reset_values","reset_curves","face_symmetry","face_edit_side","sculpt_mirror","beard_sculpt","limb_controls","groom_edit","sculpt_layers","paint_layers","hair_mesh_layers"]:
  if config.has(key): out[key] = config[key]
 for c in controls:
  var value = get_value_raw(config, c.id, c.get("default",0.0))
  if not str(c.id).begins_with("sculpt."):set_value_raw(out,c.id,value)
 migrate_template(out,config)
 migrate_dimensions(out,config)
 load("res://character_lab/scripts/grooming/body_hair_regions.gd").migrate(out,config)
 return out

static func validate(config, controls: Array) -> Dictionary:
 var backing_maxima=Shapes.backing_target_maxima()
 if not config is Dictionary: return {"ok":false,"error":"Character file must contain an object."}
 if not config.get("appearance_version") is int and not config.get("appearance_version") is float: return {"ok":false,"error":"Invalid appearance version."}
 if not int(config.get("appearance_version",-1)) in [1,2,3,4,5,6,7,VERSION]: return {"ok":false,"error":"Unsupported appearance version."}
 if str(config.get("asset_version","")) != ASSET_VERSION: return {"ok":false,"error":"This file uses a different base asset version."}
 if not config.get('body_hair',{}) is Dictionary:return {'ok':false,'error':'Invalid body hair layer.'}
 if config.get('body_hair',{}).has('regions'):
  if not config.body_hair.regions is Dictionary:return {'ok':false,'error':'Invalid body hair regions.'}
  for region in config.body_hair.regions:
   if not config.body_hair.regions[region] is Dictionary:return {'ok':false,'error':'Invalid body hair region settings.'}
 if not config.get('face_pose',{}) is Dictionary:return {'ok':false,'error':'Invalid facial pose settings.'}
 if not config.get("locks",{}) is Dictionary: return {"ok":false,"error":"Invalid lock settings."}
 if config.has("dimensions") and not config.dimensions is Dictionary:return {"ok":false,"error":"Invalid physical dimensions."}
 if config.get("dimension_version",1)!=1:return {"ok":false,"error":"Unsupported physical dimension version."}
 if not config.get("face_symmetry",true) is bool:return {"ok":false,"error":"Invalid face symmetry."}
 if not config.get("dimensions",{}).get("legacy_geometry",false) is bool:return {"ok":false,"error":"Invalid geometry migration mode."}
 if not config.get("reset_values",{}) is Dictionary:return {"ok":false,"error":"Invalid reset defaults."}

 if config.get("curve_version",1)!=1:return {"ok":false,"error":"Unsupported body curve version."}
 var curves=Curves.validate(config.get("curves",{}))
 if not curves.ok:return curves
 var accessory_check=load("res://character_lab/scripts/accessories/definitions.gd").validate(config.get("accessory_collection",load("res://character_lab/scripts/accessories/definitions.gd").defaults()))
 if not accessory_check.ok:return accessory_check
 if not config.get("editor",{}) is Dictionary:return {"ok":false,"error":"Invalid editor settings."}
 var quality=config.get("editor",{}).get("mesh_quality",4)
 if not (quality is int or quality is float) or not is_finite(float(quality)):return {"ok":false,"error":"Invalid preview quality."}
 var clothing_check=load("res://character_lab/scripts/clothing/state.gd").validate(config.get("clothing",load("res://character_lab/scripts/clothing/state.gd").defaults()))
 if not clothing_check.ok:return clothing_check
 var out = fresh()
 out.clothing=clothing_check.data
 out.accessory_collection=accessory_check.data
 out.editor={"mesh_quality":clampi(int(quality),0,4)}
 out.curves=curves.curves
 out.name = str(config.get("name","Survivor")).substr(0,80)
 var seed_value = config.get("seed",12345)
 if not (seed_value is int or seed_value is float) or not is_finite(float(seed_value)): return {"ok":false,"error":"Invalid seed."}
 out.seed = clampi(int(seed_value),0,2147483647)
 if not config.get("symmetry_lock",true) is bool: return {"ok":false,"error":"Invalid symmetry lock."}
 out.symmetry_lock = config.get("symmetry_lock",true)
 out.sculpt_mirror=bool(config.get("sculpt_mirror",true))
 if not config.get('side_overrides',{}) is Dictionary:return {'ok':false,'error':'Invalid paired settings.'}
 out.side_overrides={}
 for c in controls:
  if not is_paired_property(str(c.id)) or not config.get('side_overrides',{}).has(c.id):continue
  var pair=config.side_overrides[c.id]
  if not pair is Dictionary:return {'ok':false,'error':'Invalid paired parameter.'}
  out.side_overrides[c.id]={}
  for side in ['left','right']:
   if not pair.has(side):continue
   var value=pair[side]
   match c.get('type','float'):
    'float':
     if not (value is float or value is int) or not is_finite(float(value)):return {'ok':false,'error':'Invalid paired value.'}
     value=clampf(float(value),float(c.get('min',0.)),float(c.get('max',1.)))
    'enum':
     if not value in c.get('options',[]):return {'ok':false,'error':'Invalid paired option.'}
    'color':
     if not value is String or not Color.html_is_valid(value):return {'ok':false,'error':'Invalid paired color.'}
    'bool':
     if not value is bool:return {'ok':false,'error':'Invalid paired switch.'}
   out.side_overrides[c.id][side]=value
 out.tool_sides=config.get('tool_sides',{}).duplicate(true) if config.get('tool_sides',{}) is Dictionary else {}
 out.face_symmetry=bool(config.get("face_symmetry",true))
 out.face_edit_side=str(config.get("face_edit_side","Both")) if config.get("face_edit_side","Both") in ["Both","Left","Right"] else "Both"
 for c in controls:
  var value = get_value_raw(config,c.id,c.get("default",0.0))
  match c.get("type","float"):
   "float":
    if not (value is float or value is int) or not is_finite(float(value)): return {"ok":false,"error":"Invalid numeric parameter: "+c.id}
    value = clampf(float(value),float(c.get("min",0)),maxf(float(c.get("max",1)),float(backing_maxima.get(str(c.id),c.get("max",1)))))
   "bool":
    if not value is bool: return {"ok":false,"error":"Invalid switch: "+c.id}
   "color":
    if not value is String or not Color.html_is_valid(value): return {"ok":false,"error":"Invalid color: "+c.id}
    value = Color.html(value).to_html(false)
   "enum":
    var options: Array = c.get("options",[])
    if not value in options: value = c.get("default",options[0] if not options.is_empty() else "")
  if not str(c.id).begins_with("sculpt."):set_value_raw(out,c.id,value)
  if config.get("locks",{}).get(c.id,false) == true: out.locks[c.id] = true
 # Preserve earlier saved face geometry when this authored detail did not exist.
 if not config.get('morphs',{}).has('nostril_definition'):out.morphs.nostril_definition=0.
 migrate_template(out,config)
 migrate_dimensions(out,config)
 if config.get("reset_values",{}) is Dictionary:
  for c in controls:
   if not config.get("reset_values",{}).has(c.id):continue
   var value=config.reset_values[c.id]
   match c.get("type","float"):
    "float":
     if (value is float or value is int) and is_finite(float(value)):out.reset_values[c.id]=clampf(float(value),float(c.get("min",0)),float(c.get("max",1)))
    "enum":
     if value in c.get("options",[]):out.reset_values[c.id]=value
    "bool":
     if value is bool:out.reset_values[c.id]=value
    "color":
     if value is String and Color.html_is_valid(value):out.reset_values[c.id]=value
 var reset_curves=Curves.validate(config.get("reset_curves",{}))
 if not reset_curves.ok:return {"ok":false,"error":"Invalid reset curve defaults."}
 out.reset_curves=reset_curves.curves
 load("res://character_lab/scripts/grooming/body_hair_regions.gd").migrate(out,config)
 var guides=GroomGuides.validate(config.get("groom_edit",GroomGuides.defaults()))
 if not guides.ok:return guides
 out.groom_edit=guides.data
 var sculpt=SculptLayers.validate(config.get("sculpt_layers",SculptLayers.defaults()))
 if not sculpt.ok:return sculpt
 out.sculpt_layers=sculpt.data
 var legacy_hair_layers=load("res://character_lab/scripts/grooming/hair_mesh_layers.gd").defaults();legacy_hair_layers.enabled=false
 var hair_layers=load("res://character_lab/scripts/grooming/hair_mesh_layers.gd").validate(config.get("hair_mesh_layers",legacy_hair_layers))
 if not hair_layers.ok:return hair_layers
 out.hair_mesh_layers=hair_layers.data
 var beard_sculpt=BeardSculpt.validate(config.get('beard_sculpt',BeardSculpt.defaults()))
 if not beard_sculpt.ok:return beard_sculpt
 out.beard_sculpt=beard_sculpt.data
 var limbs=Limbs.validate(config.get("limb_controls",{}))
 if not limbs.ok:return limbs
 out.limb_controls=limbs.data
 var paint=PaintLayers.validate(config.get("paint_layers",PaintLayers.defaults()))
 if not paint.ok:return paint
 out.paint_layers=paint.data
 return {"ok":true,"config":out}

static func save_file(path: String, config: Dictionary) -> Error:
 # Serialize and enforce the same byte budget before opening an existing file.
 # A large wardrobe must never truncate a project that the loader then rejects.
 var encoded=JSON.stringify(config,"\t",true).to_utf8_buffer()
 if encoded.size()>MAX_JSON_BYTES:return ERR_OUT_OF_MEMORY
 var file = FileAccess.open(path, FileAccess.WRITE)
 if not file: return FileAccess.get_open_error()
 file.store_buffer(encoded)
 return file.get_error()

static func load_file(path: String, controls: Array) -> Dictionary:
 var file = FileAccess.open(path,FileAccess.READ)
 if not file: return {"ok":false,"error":"Cannot read file."}
 if file.get_length()>MAX_JSON_BYTES: return {"ok":false,"error":"Configuration exceeds 128 MiB safety limit."}
 return validate(JSON.parse_string(file.get_as_text()), controls)

static func randomize(config: Dictionary, controls: Array, group: String, mode: String, seed_value: int) -> Dictionary:
 var out = config.duplicate(true)
 var rng = RandomNumberGenerator.new()
 rng.seed = seed_value
 out.seed = seed_value
 var strength = {"Subtle":0.12,"Realistic":0.32,"Broad":0.6,"Extreme":0.9,"Fictional":1.0}.get(mode,0.32)
 for c in controls:
  if str(c.id).begins_with('prosthesis.'):continue
  if c.get("hidden",false) or c.id=="skin.texture_quality":continue
  if group != "All" and c.get("group","") != group: continue
  if out.locks.get(c.id,false): continue
  var value = c.get("default",0.0)
  match c.get("type","float"):
   "float":
    var lo = float(c.get("min",0))
    var hi = float(c.get("max",1))
    # Central correlated distribution, never uniform independent extremes.
    value = clampf(float(value)+rng.randfn(0,1)*(hi-lo)*strength*0.35,lo,hi)
   "enum":
    var opts: Array = c.get("options",[])
    if not opts.is_empty(): value = opts[rng.randi_range(0,opts.size()-1)]
   "bool": value = rng.randf()<0.25
   "color":
    if c.id in ["hair.color","facial_hair.color","eyebrows.color"]:
     var palette = ["17120f","322219","513629","79573c","b39468","c6b08a","743b24","92908b"]
     value = palette[rng.randi_range(0,palette.size()-1)]
    elif c.id=="eyes.iris_color":
     var palette = ["44291c","6c4b2f","70835c","567b8d","878578"]
     value = palette[rng.randi_range(0,palette.size()-1)]
    else: continue
  if c.id=="skin.tone" and mode!="Subtle": value=rng.randf()
  if not str(c.id).begins_with("sculpt."):set_value_raw(out,c.id,value)
 for profile in Curves.SPECS:
  if group!="All" and group!=str(Curves.SPECS[profile].title):continue
  var count=out.curves[profile].width.size()
  var fullness=clampf(rng.randfn(0.05,strength*0.5),-0.5,1.0)
  for i in count:
   var taper=0.3 if i==0 or i==count-1 else 1.0
   for channel in ["width","front","back"]:out.curves[profile][channel][i]=clampf((fullness+rng.randfn(0.0,strength*0.12))*taper,-0.65,1.8)
   out.curves[profile].tissue[i]=clampf(rng.randf()*strength,0,1)

 enforce_bilateral(out)
 return out

static func migrate_legacy_body(config:Dictionary,controls:Array)->void:
 var m:Dictionary=config.get("morphs",{})
 var heavy=float(m.get("body_heavy",0.0));var slim=float(m.get("body_slim",0.0));var muscle=float(m.get("body_muscular",0.0))
 if is_zero_approx(heavy) and is_zero_approx(slim) and is_zero_approx(muscle):return
 for c in controls:
  if not c.has("field_kind"):continue
  var key=str(c.id).trim_prefix("morphs.")
  if not is_zero_approx(float(m.get(key,0.0))):continue
  if c.field_kind=="fullness":m[key]=clampf(heavy*1.5-slim*0.5,float(c.min),float(c.max))
  elif c.field_kind=="muscle":m[key]=clampf(muscle*1.3,float(c.min),float(c.max))
 for key in ["body_heavy","body_slim","body_muscular"]:m.erase(key)
 config.morphs=m

static func enforce_bilateral(config:Dictionary)->void:
 # Symmetry is an editing policy, never an averaging pass over saved anatomy.
 if not config.has('face_symmetry'):config.face_symmetry=true
 if not config.has('face_edit_side'):config.face_edit_side='Left'

static func migrate_template(out:Dictionary,original:Dictionary)->void:
 if original.has("body_template"):
  var selected=str(original.body_template)
  out.body_template=selected if selected in ["Male","Female","Custom / Androgynous"] else "Custom / Androgynous"
 else:
  # One-time metadata migration only; never a live gender threshold.
  var m:Dictionary=original.get("morphs",{})
  out.body_template="Female" if float(m.get("body_feminine",0.))>.1 and float(m.get("body_feminine",0.))>float(m.get("body_masculine",0.)) else ("Male" if float(m.get("body_masculine",0.))>.1 else "Custom / Androgynous")
 out.template_version=1

static func initialize_template(config:Dictionary,selected:String)->void:
 config.body_template=selected;config.template_version=1
 config.dimensions={"height_m":1.78 if selected=="Male" else (1.65 if selected=="Female" else 1.70),"shoulder_cm":38.0 if selected=="Male" else (33.0 if selected=="Female" else 35.0),"exaggerated":false,"legacy_geometry":false}
 config.morphs.body_feminine=1.0 if selected=="Female" else 0.0
 config.morphs.body_masculine=.75 if selected=="Male" else 0.0
 config.curves=Curves.defaults();config.limb_controls=Limbs.defaults()
 for key in ["height_scale","overall_scale","arm_length","neck_length"]:config.morphs[key]=1.0
 config.morphs.frame_breadth=0.0
 # Starts are presets, not constraints: all remaining facial/body properties stay editable.
 for key in ["sculpt.jaw_width","sculpt.chin_height","sculpt.chin_projection","sculpt.cheekbones","sculpt.cheek_fullness","sculpt.face_fullness"]:Shapes.set_value(config,key,0.0)
 config.morphs.jaw_width=1.0;config.morphs.nose_size=0.0
 if selected=="Male":config.morphs.jaw_width=1.08
 elif selected=="Female":
  config.morphs.jaw_width=.92
  config.morphs.nose_size=-.12
  Shapes.set_value(config,"sculpt.chin_height",-.12)
  Shapes.set_value(config,"sculpt.chin_projection",-.08)
  Shapes.set_value(config,"sculpt.cheekbones",.16)
  Shapes.set_value(config,"sculpt.cheek_fullness",.16)
  Shapes.set_value(config,"sculpt.face_fullness",.08)
 config.underwear.coverage="Underwear + bra" if selected=="Female" else "Underwear only"

static func migrate_dimensions(out:Dictionary,original:Dictionary)->void:
 if not original.get("dimensions") is Dictionary:
  out.dimensions={"height_m":1.67601*float(original.get("morphs",{}).get("height_scale",1.0))*float(original.get("morphs",{}).get("overall_scale",1.0)),"shoulder_cm":34.4,"exaggerated":false,"legacy_geometry":true}
 else:
  out.dimensions.legacy_geometry=bool(original.dimensions.get("legacy_geometry",false))

static func constrain_dimensions(config:Dictionary)->void:
 if config.has("morphs"):config.morphs.neck_length=clampf(float(config.morphs.get("neck_length",1.)),.85,1.2)
 var d:Dictionary=config.dimensions
 if d.get("legacy_geometry",false):return
 d.height_m=clampf(float(d.height_m),.8,2.25)
 var extreme=bool(d.get("exaggerated",false))
 for profile in config.curves:
  for channel in ["width","front","back"]:
   for i in config.curves[profile][channel].size():config.curves[profile][channel][i]=clampf(float(config.curves[profile][channel][i]),-.55 if extreme else -.35,1.35 if extreme else .65)
 var bounds=shoulder_limits(config)
 d.shoulder_cm=clampf(float(d.shoulder_cm),bounds.x,bounds.y)

static func shoulder_limits(config:Dictionary)->Vector2:
 var h=float(config.get("dimensions",{}).get("height_m",1.68))
 var extreme=bool(config.get("dimensions",{}).get("exaggerated",false))
 var soft_bulk=0.
 for profile in ['arms','torso']:
  var p:Dictionary=config.get('curves',{}).get(profile,{})
  for channel in ['width','front','back']:
   var values:Array=p.get(channel,[]);var tissues:Array=p.get('tissue',[])
   for i in values.size():
    var tissue=float(tissues[i]) if i<tissues.size() else 0.
    soft_bulk=maxf(soft_bulk,maxf(0.,float(values[i]))*(1.-tissue))
 var short_factor=1.-smoothstep(.8,1.35,h)
 var clearance_min=.17+.05*short_factor*minf(soft_bulk/.65,1.)+.04*maxf(0.,(soft_bulk-.65)/.70)
 var minimum=maxf(.14 if extreme else .17,clearance_min if soft_bulk>0.001 or h<1.35 else 0.)
 return Vector2(h*minimum*100.,h*(.33 if extreme else .27)*100.)

static func is_face_pair(key:String)->bool:
 return key.begins_with('l-eye-') or key.begins_with('r-eye-') or key.begins_with('l-ear-') or key.begins_with('r-ear-') or key.begins_with('l-cheek-') or key.begins_with('r-cheek-')
