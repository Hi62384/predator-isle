extends RefCounted
## Coverage and growth recipes, not separate meshes with duplicated names.
const RECIPES={
 'Clean shaven':{'base':'None'},
 'Light stubble':{'base':'Stubble','length':.0012,'density':.35},
 'Medium stubble':{'base':'Stubble','length':.0025,'density':.7},
 'Heavy stubble':{'base':'Stubble','length':.004,'density':1.1},
 'Short boxed':{'base':'Full beard','length':.012,'cheek_line':.55,'outline':-.3},
 'Boxed beard':{'base':'Full beard','length':.035,'cheek_line':.45,'outline':-.4},
 'Full short':{'base':'Full beard','length':.018},
 'Full medium':{'base':'Full beard','length':.05},
 'Full long':{'base':'Long beard','length':.12},
 'Ducktail':{'base':'Long beard','length':.10,'outline':.9},
 'Verdi':{'base':'Full beard','length':.055,'outline':-.65,'tail_curl':.8,'tail_length':1.},
 'Garibaldi':{'base':'Long beard','length':.10,'outline':-.9},
 'Bandholz':{'base':'Long beard','length':.13,'tail_length':.7},
 'Yeard':{'base':'Long beard','length':.17,'outline':.2},
 'Thin chinstrap':{'base':'Chinstrap','length':.006,'jaw_band':.2},
 'Jawline beard':{'base':'Chinstrap','length':.012,'jaw_band':.55},
 'Extended goatee':{'base':'Van Dyke','length':.045,'connection':1.,'chin_width':.9},
 'Circle beard':{'base':'Van Dyke','length':.018,'connection':1.,'chin_width':.55},
 'Balbo':{'base':'Van Dyke','length':.025,'chin_width':1.,'outline':-.3},
 'Anchor beard':{'base':'Van Dyke','length':.022,'chin_width':.7,'outline':.8},
 'Royale':{'base':'Van Dyke','length':.018,'chin_width':.22},
 'Chin puff':{'base':'Goatee','length':.04,'chin_width':.3,'outline':.6},
 'Chin curtain':{'base':'Chinstrap','length':.045,'jaw_band':1.},
 'Shenandoah':{'base':'Chinstrap','length':.11,'jaw_band':1.},
 'Friendly chops':{'base':'Mutton chops','length':.045,'friendly':true},
 'Short sideburns':{'base':'Sideburns','length':.008,'side_height':.45},
 'Long sideburns':{'base':'Sideburns','length':.025,'side_height':1.},
 'Flaring sideburns':{'base':'Sideburns','length':.045,'side_height':1.,'side_flare':.8},
 'Pencil mustache':{'base':'Mustache','length':.007,'mustache_band':.2},
 'Chevron mustache':{'base':'Mustache','length':.022,'mustache_band':1.,'mustache_shape':.65},
 'Lampshade mustache':{'base':'Mustache','length':.014,'mustache_band':.8,'mustache_shape':-.6},
 'Painters brush':{'base':'Mustache','length':.016,'mustache_band':.9,'mustache_shape':-.9},
 'Walrus':{'base':'Mustache','length':.065,'mustache_band':1.,'tail_length':.25},
 'Petite handlebar':{'base':'Handlebar','length':.025,'tail_length':.5,'tail_curl':.8},
 'Horseshoe':{'base':'Mustache','length':.045,'tail_length':1.4,'tail_curl':-1.},
 'Imperial':{'base':'Handlebar','length':.05,'tail_length':1.3,'tail_curl':1.},
 'English mustache':{'base':'Mustache','length':.04,'tail_length':1.7,'tail_curl':.15},
 'Fu Manchu':{'base':'Mustache','length':.065,'mustache_width':.8,'tail_length':2.,'tail_curl':-1.},
 'Toothbrush mustache':{'base':'Mustache','length':.012,'mustache_width':.24,'mustache_band':.9},
 'Beardstache':{'base':'Full beard','length':.007,'mustache_length':6.},
 'Short goatee and mustache':{'base':'Van Dyke','length':.015},
 'Mustache and light stubble':{'base':'Full beard','length':.002,'density':.5,'mustache_length':12.}
}
const FIELDS={'cheek_line':[0.,1.,0.],'outline':[-1.,1.,0.],'jaw_band':[.1,1.,1.],'chin_width':[.15,1.,1.],'connection':[0.,1.,0.],'mustache_width':[.15,1.3,1.],'mustache_band':[.1,1.,1.],'mustache_shape':[-1.,1.,0.],'tail_length':[0.,2.,0.],'tail_curl':[-1.,1.,0.],'side_height':[.2,1.,1.],'side_flare':[0.,1.,0.],'edge_fade':[0.,1.,.4]}
static func base(cfg:Dictionary)->String:return str(RECIPES.get(str(cfg.beard),{}).get('base',cfg.beard))
static func value(cfg:Dictionary,key:String)->float:return float(cfg.get('beard_'+key,RECIPES.get(str(cfg.beard),{}).get(key,FIELDS[key][2])))
static func allowed(cfg:Dictionary)->Array:
 var style=base(cfg);var a=['mustache','soul_patch','chin','sideburns','cheeks','neck','jawline']
 if style=='None':return []
 if style=='Goatee':a=['chin','soul_patch']
 elif style=='Van Dyke':a=['chin','soul_patch','mustache']
 elif style in ['Mustache','Handlebar']:a=['mustache']
 elif style=='Chinstrap':a=['chin','jawline','sideburns']
 elif style=='Mutton chops':a=['sideburns','cheeks','jawline']
 elif style=='Soul patch':a=['soul_patch']
 elif style=='Sideburns':a=['sideburns']
 if RECIPES.get(str(cfg.beard),{}).get('friendly',false):a.append('mustache')
 return a
static func region_override(p:Vector3,h:Dictionary,cfg:Dictionary)->String:
 if value(cfg,'connection')<.01:return ''
 var x=absf(p.x-h.center.x)/h.scale;var y=(p.y-h.chin)/h.scale
 var lip=(float(h.get('upper_lip',Vector3(0,h.chin+.083*h.scale,0)).y)-h.chin)/h.scale
 if x>.024 and x<.036 and y>.045 and y<lip+.008:return 'chin'
 return ''
static func coverage(p:Vector3,h:Dictionary,cfg:Dictionary,region:String)->float:
 var x=absf(p.x-h.center.x)/h.scale;var y=(p.y-h.chin)/h.scale;var fade=lerpf(.0008,.007,value(cfg,'edge_fade'));var a=1.
 if region=='cheeks':a*=1.-smoothstep(.090-value(cfg,'cheek_line')*.025,.090-value(cfg,'cheek_line')*.025+fade,y-(x-.033)*.7)
 elif region=='chin':
  a*=1.-smoothstep(.029*value(cfg,'chin_width'),.029*value(cfg,'chin_width')+fade,x)
  if value(cfg,'connection')>0. and x>.024 and y>.045:a=maxf(a,value(cfg,'connection')*(1.-smoothstep(.031,.036,x)))
 elif region=='jawline':a*=1.-smoothstep(.032+.028*value(cfg,'jaw_band'),.032+.028*value(cfg,'jaw_band')+fade,y)
 elif region=='sideburns':a*=smoothstep(.073+(1.-value(cfg,'side_height'))*.035-fade,.073+(1.-value(cfg,'side_height'))*.035,y)
 elif region=='mustache':
  var lip=(float(h.get('upper_lip',Vector3(0,h.chin+.083*h.scale,0)).y)-h.chin)/h.scale-.12*x
  a*=1.-smoothstep(.033*value(cfg,'mustache_width'),.033*value(cfg,'mustache_width')+fade,x)
  a*=1.-smoothstep(lip+.002+.01*value(cfg,'mustache_band'),lip+.002+.01*value(cfg,'mustache_band')+fade,y)
 return clampf(a,0.,1.)
static func length_factor(p:Vector3,h:Dictionary,cfg:Dictionary,region:String)->float:
 var x=absf(p.x-h.center.x)/h.scale
 if region=='mustache':return float(RECIPES.get(str(cfg.beard),{}).get('mustache_length',1.))*(1.+value(cfg,'tail_length')*smoothstep(.012,.03,x))
 if region in ['chin','jawline','neck','cheeks']:
  var outline=value(cfg,'outline');var side=clampf(x/.065,0.,1.)
  return 1.-maxf(0.,outline)*side*.75+minf(0.,outline)*(.25-.25*sin(side*PI*.5))
 return 1.
static func path_offset(p:Vector3,h:Dictionary,cfg:Dictionary,region:String,length:float,t:float)->Vector3:
 var side=signf(p.x-h.center.x);var x=absf(p.x-h.center.x)/h.scale;var out=Vector3.ZERO
 if region=='mustache':
  var outer=smoothstep(.011,.030,x);var tails=value(cfg,'tail_length');var curl=value(cfg,'tail_curl')
  out.x=side*length*t*t*tails*.7*outer
  out.y=length*t*t*(curl*1.3*outer+value(cfg,'mustache_shape')*(1.-outer)*.35)
 elif region=='sideburns':out.x=side*length*t*t*value(cfg,'side_flare')*.8
 return out
