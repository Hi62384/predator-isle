extends RefCounted
## Independent, deterministic randomization. No body/mesh operations here.
const D=preload('res://character_lab/scripts/accessories/definitions.gd')
const METALS=['Gold','Silver','Copper','Bronze','Brass','Steel','Titanium']
const SOFT=['Cloth','Leather','Rubber']
const SOLID=['Plastic','Wood','Bone','Horn','Stone','Ceramic']
static func generator(item:Dictionary,seed_:int)->RandomNumberGenerator:
 var rng=RandomNumberGenerator.new()
 rng.seed=seed_+int(item.get('random_step',0))*104729+int(hash(str(item.id)))
 item.random_step=int(item.get('random_step',0))+1
 return rng
static func materials(item:Dictionary,keys:Array,seed_:int,colors_only:bool)->void:
 var rng=generator(item,seed_)
 var hue=rng.randf();var saturation=rng.randf_range(.15,.6);var brightness=rng.randf_range(.25,.8)
 var chosen={}
 item.materials_auto=false
 for key in keys:
  if not item.materials.has(key):continue
  var cfg:Dictionary=item.materials[key]
  var base=str(key).trim_suffix('_Left').trim_suffix('_Right')
  if chosen.has(base):
   cfg.merge(chosen[base].duplicate(true),true);continue
  var values={}
  if colors_only:
   # Keep physical class, transparency and roughness. Coordinated palette,
   # rather than independently assigning neon colors to every component.
   var color=Color.from_hsv(fposmod(hue+rng.randf_range(-.045,.045),1.),saturation,clampf(brightness+rng.randf_range(-.12,.12),.1,.95))
   if str(cfg.type) in ['Glass','Crystal']:color=color.lerp(Color.WHITE,.72)
   values.color='#'+color.to_html(false)
  else:
   var type_=str(cfg.type);var pool:Array=METALS if type_ in METALS else SOFT if type_ in SOFT else ['Glass','Crystal'] if type_ in ['Glass','Crystal'] else SOLID
   var next=str(pool[rng.randi_range(0,pool.size()-1)]);var preset=D.MATERIALS[next]
   values={'type':next,'color':preset[0],'metallic':preset[1],'roughness':preset[2],'manual_roughness':true}
  cfg.merge(values,true);chosen[base]=values
static func component_values(item:Dictionary,section:String,seed_:int)->Dictionary:
 var rng=generator(item,seed_);var result={};var names=D.presets(item.family).keys()
 var preset:Dictionary=D.presets(item.family)[names[rng.randi_range(0,names.size()-1)]] if not names.is_empty() else {}
 var effective:Dictionary=item.parameters.duplicate(true)
 if not item.symmetrical:effective.merge(item.side_parameters.get('left' if item.side=='Left' else 'right',{}),true)
 for c in D.schema(item.family):
  if str(c.section)!=section or c.type=='bool' or c.id=='construction':continue
  if c.type=='float':
   var value=float(preset.get(c.id,effective[c.id]));var span=float(c.max)-float(c.min)
   # Bounded coordinated variation around the current/preset design, not
   # unrelated random endpoints that break component proportions.
   value=clampf(value+rng.randf_range(-.08,.08)*span,float(c.min),float(c.max))
   result[c.id]=snappedf(value,float(c.step))
  elif c.type=='enum' and preset.has(c.id):result[c.id]=preset[c.id]
 return result
