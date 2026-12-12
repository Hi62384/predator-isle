extends RefCounted
## Compact structural diagrams driven by the same preset parameters, not app renders.
static var cache={}
static func icon(family:String,p:Dictionary)->Texture2D:
 var key=family+str(hash(p))
 if cache.has(key):return cache[key]
 var line='';var metal='#d3ba80';var cloth='#7d9ba9'
 if family in ['Blindfold','Neck gaiter']:
  var y=24 if family=='Blindfold' else 39
  line='<path d="M18 %s Q48 %s 78 %s V%s Q48 %s 18 %sZ" fill="#748fa0" stroke="#bdced9"/>'%[y,y-9,y,y+19,y+25,y+19]
  if family=='Blindfold' and p.get('tails',true):line+='<path d="M77 32 L90 62 L79 64 L71 35Z" fill="#748fa0"/>'
 elif family=='Botanical headpiece':
  line='<ellipse cx="48" cy="40" rx="35" ry="16" stroke="#a9a16d" stroke-width="4"/>'
  if p.get('construction','Floral crown')=='Horn headband':line+='<path d="M20 36 Q6 8 25 3 Q16 23 32 33Z M64 33 Q80 23 71 3 Q90 8 76 36Z" fill="#a18a6e"/>'
  else:
   for x in ([48] if p.get('construction','')=='Ear flower' else [18,38,58,78]):
    line+='<ellipse cx="%s" cy="34" rx="12" ry="4" transform="rotate(-30 %s 34)" fill="#709461"/>'%[x,x]
    if p.get('construction','')!='Leaf crown':
     for j in 5:
      var a=TAU*j/5.;line+='<circle cx="%.1f" cy="%.1f" r="5" fill="#ce94b0"/>'%[x+cos(a)*6.,28.+sin(a)*6.]
     line+='<circle cx="%s" cy="28" r="3" fill="#ddbf74"/>'%x
 elif family=='Headset':
  line='<path d="M18 43 V29 Q18 4 48 4 Q78 4 78 29 V43" stroke="#9aa9bc" stroke-width="7"/><rect x="9" y="30" width="19" height="29" rx="7" fill="#49586b"/><rect x="68" y="30" width="19" height="29" rx="7" fill="#49586b"/>'
  if p.get('construction','Headphones')!='Headphones':line+='<path d="M77 52 Q75 67 54 61" stroke="#c5d0dc" stroke-width="4"/><ellipse cx="51" cy="61" rx="7" ry="4" fill="#65788b"/>'
  if p.get('construction','Headphones')=='Earpiece':line='<path d="M55 17 Q76 9 77 32 V47 Q76 60 57 58" stroke="#b7c5d5" stroke-width="5"/><rect x="62" y="23" width="18" height="26" rx="6" fill="#49586b"/><ellipse cx="54" cy="58" rx="7" ry="4" fill="#65788b"/>'
 elif family=='Monocle':
  var square=p.get('frame_shape','Round') in ['Square','Rectangle'];line='<rect x="23" y="9" width="42" height="40" rx="6" fill="#718fa055" stroke="#d3ba80" stroke-width="3"/>' if square else '<ellipse cx="44" cy="29" rx="20" ry="22" fill="#718fa055" stroke="#d3ba80" stroke-width="3"/>'
  if p.get('chain_enabled',false):
   if p.get('chain_style','Linked')=='Cord':line+='<path d="M60 44 Q76 69 39 65" stroke="#9e795e" stroke-width="2"/>'
   else:
    for i in 9:var t=float(i)/8.;line+='<ellipse cx="%s" cy="%s" rx="3" ry="2" stroke="#d3ba80"/>'%[60.+sin(t*PI)*10.-t*21.,44.+sin(t*PI*.65)*22.]
 elif family=='Torso ornament':
  var pouch=p.get('construction','Brooch')=='Pouch';var profile=p.get('profile','Oval');var outline='M26 15 Q48 5 70 15 L70 57 Q48 67 26 57Z' if pouch else 'M48 10 C17 10 17 62 48 62 C79 62 79 10 48 10Z'
  if profile=='Rectangle':outline='M22 13 H74 V59 H22Z'
  elif profile=='Shield':outline='M23 13 H73 L68 42 L48 64 L28 42Z'
  elif profile=='Diamond':outline='M48 8 L77 36 L48 64 L19 36Z'
  elif profile=='Flower':outline='M48 11 Q63 3 63 21 Q81 15 72 34 Q87 47 66 48 Q65 68 49 57 Q32 70 31 49 Q10 49 24 34 Q14 17 33 21 Q31 2 48 11Z'
  line='<path d="%s" fill="%s" stroke="#dbc58b" stroke-width="3"/>'%[outline,'#8c614b' if pouch else '#b7a06a']
  if pouch:line+='<path d="M25 17 H71 L64 36 Q48 43 32 36Z" fill="#ac7e5e"/><circle cx="48" cy="35" r="3" fill="#d8bb78"/>'
  else:line+='<ellipse cx="48" cy="36" rx="10" ry="13" fill="#86afba"/>'
 elif family=='Hair fastener':
  line='<path d="M39 6 Q27 29 40 66 M47 5 Q38 30 48 67 M55 6 Q65 28 56 65" stroke="#685039" stroke-width="5"/>'
  var type_=str(p.get('construction','Scrunchie'));var count=1 if type_ in ['Hair tie','Scrunchie'] else mini(int(p.get('quantity',3)),4)
  for i in count:
   var y=23+i*12
   if type_=='Scrunchie':line+='<path d="M28 %s L33 %s L30 %s L39 %s L47 %s L55 %s L64 %s L61 %s L67 %s L59 %s Q46 %s 32 %sZ" fill="#aa7da2" stroke="#d8b9d3"/>'%[y-7,y-2,y+4,y+9,y+5,y+10,y+4,y-2,y-7,y-11,y-5,y-12]
   else:line+='<ellipse cx="48" cy="%s" rx="17" ry="5" stroke="%s" stroke-width="%s"/>'%[y,'#b3a4c3' if type_=='Hair tie' else '#d2b36d',3 if type_=='Hair tie' else 8]
  if type_=='Hair sticks':line='<ellipse cx="48" cy="36" rx="23" ry="20" fill="#685039"/><path d="M15 58 L75 12 M24 10 L72 63" stroke="#d2b36d" stroke-width="4"/>'
  if type_=='Linked cuffs':line+='<path d="M65 23 V58" stroke="#d2b36d" stroke-width="2"/>'
 elif family=='Body adornment':
  line='<path d="M29 9 L13 20 L23 38 L28 66 M67 9 L83 20 L73 38 L68 66" stroke="#718799"/>'
  var layout=str(p.get('layout','Shoulder loops'));var paths='M31 13 L31 57 M65 13 L65 57'
  if layout=='Crossed front':paths='M31 13 L64 57 M65 13 L32 57'
  elif layout=='V front':paths='M31 13 L46 36 L31 57 M65 13 L50 36 L65 57'
  line+='<path d="%s" stroke="%s" stroke-width="%s"/>'%[paths,'#d9bd74' if p.get('construction','Chains')=='Chains' else '#946b51',2 if p.get('construction','Chains')=='Chains' else 5]
  if p.get('waistband',true):line+='<path d="M25 57 Q48 65 71 57" stroke="#d9bd74" stroke-width="3"/>'
 elif family=='Leg adornment':
  line='<path d="M29 5 Q22 30 32 44 L35 68 M65 5 Q72 30 62 44 L59 68" stroke="#718799"/>'
  var type_=str(p.get('construction','Solid band'));var y=24 if p.get('region','Thigh')=='Thigh' else 43 if p.get('region')=='Calf' else 57
  if type_=='Solid band':line+='<path d="M27 %s Q48 %s 69 %s L67 %s Q48 %s 29 %sZ" fill="#946b51"/>'%[y,y+8,y,y+12,y+20,y+12]
  else:
   for j in 3:line+='<path d="M30 %s Q48 %s 66 %s" stroke="%s" stroke-width="%s"/>'%[y+j*9,y+12+j*9,y+8+j*9,'#d9bd74' if type_=='Chain' else '#946b51',2 if type_=='Chain' else 5]
   if type_=='Crossed straps':line+='<path d="M65 15 L31 51 M65 32 L36 66" stroke="#946b51" stroke-width="4"/>'
 elif family=='Hand chain':
  line='<path d="M31 66 L26 37 L30 12 Q34 7 36 14 L37 31 L42 7 Q46 2 48 10 L47 31 L54 10 Q58 5 60 13 L56 34 L65 23 Q70 20 70 27 L64 52 L65 66" stroke="#718799"/>'
  line+='<path d="M29 57 Q47 63 65 57 M42 24 L50 25 M46 26 L47 59" stroke="#e1c783" stroke-width="2"/>'
  if int(p.get('strands',1))>1:line+='<path d="M44 26 L35 59 M48 26 L59 59" stroke="#e1c783"/>'
  if p.get('charm',true):line+='<path d="M47 36 L42 43 L47 50 L52 43Z" fill="#d4b66d"/>'
 elif family=='Neckwear':
  var collar=p.get('construction','Draped scarf')=='Decorative collar';line='<path d="M33 6 V21 M63 6 V21" stroke="#718799"/>'
  line+='<path d="M23 19 Q48 31 73 19 L71 39 Q48 51 25 39Z" fill="#8c719b" stroke="#c4b2d6"/>'
  if not collar:
   line+='<path d="M25 28 Q48 46 71 28 M25 35 Q48 53 71 35" stroke="#c4b2d6"/>'
   if p.get('tails',true):line+='<path d="M32 38 L27 66 L39 69 L44 43 M51 43 L57 64 L69 60 L61 38" fill="#8c719b" stroke="#c4b2d6"/>'
  if p.get('clasp',false):line+='<rect x="43" y="29" width="10" height="9" rx="2" fill="#d4bc7a"/>'
 elif family=='Nail ornaments':
  var profile=str(p.get('profile','Rounded'));line='<path d="M31 65 V27 Q48 4 65 27 V65" stroke="#7e8b98" stroke-width="7"/>'
  var outline='M35 49 V25 Q48 10 61 25 V49Z'
  if profile=='Square':outline='M35 49 V17 H61 V49Z'
  elif profile=='Almond':outline='M35 49 Q30 25 48 8 Q66 25 61 49Z'
  elif profile=='Pointed':outline='M35 49 L48 3 L61 49Z'
  line+='<path d="%s" fill="#d6b4c8" stroke="#e3d8e3"/>'%outline
  if p.get('gems',false):
   for y in [25,34,43]:line+='<circle cx="48" cy="%s" r="3" fill="#82c9d8"/>'%y
 elif family=='Toe rings':
  line='<path d="M24 62 V22 Q32 8 40 22 V62 M43 63 V18 Q51 6 59 18 V63 M62 63 V25 Q69 14 76 25 V63" stroke="#7e8b98" stroke-width="6"/><ellipse cx="51" cy="39" rx="12" ry="5" stroke="#e4ca80" stroke-width="5"/>'
  if p.get('gems',false):line+='<path d="M47 33 L51 28 L55 33 L51 37Z" fill="#87c6d6"/>'
 elif family=='Head wrap':
  var type_=str(p.get('construction','Bandana'));line='<path d="M18 48 V28 Q20 7 48 7 Q76 7 78 28 V48Z" fill="#826c9d"/>'
  if type_=='Headband':line='<path d="M17 33 Q48 45 79 33 L78 46 Q48 58 18 46Z" fill="#826c9d"/>'
  elif type_=='Turban':
   for i in 5:line+='<path d="M19 %s Q48 %s 77 %s" stroke="#c4b2d6" stroke-width="4"/>'%[24+i*5,10+i*7,40-i*5]
  else:line+='<path d="M48 8 V48 M20 33 Q48 44 76 33" stroke="#c4b2d6"/>'
  if p.get('tails',true):line+='<path d="M70 45 L79 68 L86 62 L78 43Z" fill="#a48cbd"/>'
  if p.get('knot',true):line+='<path d="M72 40 Q62 30 65 46 Q72 52 76 43 Q88 29 88 44 Q86 53 76 43Z" fill="#a48cbd"/>'
 elif family=='Headpiece':
  var full=p.get('construction','Tiara')=='Crown';line='<path d="M15 48 Q48 59 81 48 L78 56 Q48 66 18 56Z" fill="#c2a151"/>'
  if p.get('crest',true):line+='<path d="M16 48 L21 24 L34 40 L48 10 L62 40 L76 24 L80 48 Q48 60 16 48Z" fill="#bda05c"/>' if full else '<path d="M16 49 Q31 41 36 33 Q45 34 48 14 Q51 34 60 33 Q65 41 80 49" stroke="#d7bb71" stroke-width="5"/>'
  if p.get('jewels',true):
   for x in [32,48,64]:line+='<path d="M%s 43 L%s 37 L%s 43 L%s 49Z" fill="#82c2cf"/>'%[x-4,x,x+4,x]
 elif family in ['Eyepatch','Goggles']:
  var patch=family=='Eyepatch';var single=p.get('construction','Twin lenses')=='Single visor';var round_=p.get('profile','Oval') in ['Round','Oval'];var fill='#826652' if patch else '#63a4b8'
  line='<path d="M10 34 Q48 3 86 34" stroke="#768997" stroke-width="5"/>'
  if patch:line+='<path d="M28 23 Q48 16 68 23 L65 45 Q48 58 31 45Z" fill="%s" stroke-width="3"/>'%fill
  elif single:line+='<rect x="10" y="22" width="76" height="32" rx="12" fill="%s" stroke-width="5"/>'%fill
  else:
   line+='<path d="M41 35 Q48 27 55 35" stroke-width="4"/>'
   for x in [27,69]:
    line+=('<ellipse cx="%s" cy="37" rx="17" ry="18" fill="%s" stroke-width="5"/>'%[x,fill]) if round_ else ('<rect x="%s" y="22" width="34" height="30" rx="7" fill="%s" stroke-width="5"/>'%[x-17,fill])
  if not patch and p.get('ventilation',false):
   for x in ([32,40,48,56,64] if single else [19,27,35,61,69,77]):line+='<path d="M%s 19 V24" stroke="#122532" stroke-width="2"/>'%x
  if p.get('strap_layout','Single')=='Double':line+='<path d="M10 42 Q48 68 86 42" stroke="#768997" stroke-width="4"/>'
 elif family=='Earrings':
  var kind=str(p.get('earring_type','Hoop'));var size_=clampf(float(p.get('diameter',20.))*.6,5.,23.)
  line='<path d="M36 8 Q65 4 65 27 Q61 42 49 42 Q38 49 38 35" stroke="#677f91"/>'
  if kind=='Stud':line+='<circle cx="48" cy="40" r="5" fill="%s"/>'%metal
  elif kind=='Industrial':line+='<path d="M45 16 L60 32" stroke-width="4"/><circle cx="45" cy="16" r="3"/><circle cx="60" cy="32" r="3"/>'
  elif kind=='Drop':line+='<path d="M48 40 V57"/><path d="M48 55 Q38 70 48 69 Q58 70 48 55Z" fill="%s"/>'%metal
  else:line+='<ellipse cx="48" cy="%s" rx="%s" ry="%s"/>'%[40+size_*.5,size_*.65,size_*.8]
 elif family=='Necklace':
  var drop=clampf(float(p.get('length_cm',48.))*.6,20.,55.);line='<path d="M20 12 Q48 %s 76 12" stroke-width="%s"/>'%[drop+20,4 if p.get('construction','')=='Choker' else 2]
  if p.get('construction','')=='Beads':
   for i in 14:
    var t=float(i)/13.;line+='<circle cx="%.1f" cy="%.1f" r="2.8" fill="%s"/>'%[20.+56.*t,12.+2.*t*(1.-t)*(drop+8.),metal]
  if p.get('pendant',true):line+='<path d="M48 %.1f L42 %.1f Q48 %.1f 54 %.1fZ" fill="%s"/>'%[12.+drop*.5,23.+drop*.5,29.+drop*.5,23.+drop*.5,metal]
 elif family=='Rings':
  line='<ellipse cx="48" cy="42" rx="23" ry="18" stroke-width="%s"/>'%clampf(float(p.get('band_width',3.)),2.,8.)
  if p.get('setting',false):line+='<rect x="37" y="17" width="22" height="12" rx="3" fill="%s"/>'%metal
  if p.get('gems',false):line+='<path d="M40 17 L45 10 L55 10 L60 17 L50 27Z" fill="#7bbecb" stroke="#bce0e6"/>'
 elif family=='Piercing':
  var shape=str(p.get('construction','Stud'));line='<path d="M47 10 L40 35 Q50 44 61 35 M34 52 Q48 56 62 52" stroke="#718799"/>'
  if shape=='Facial chain':line+='<path d="M57 35 Q63 67 76 39" stroke-width="2"/><circle cx="57" cy="35" r="3"/><circle cx="76" cy="39" r="3"/>'
  elif shape=='Stud':line+='<circle cx="59" cy="36" r="4" fill="%s"/>'%metal
  elif 'bar' in shape.to_lower():line+='<path d="M61 26 L57 43"/><circle cx="61" cy="26" r="3"/><circle cx="57" cy="43" r="3"/>'
  else:line+='<path d="M58 34 A10 10 0 1 1 48 43" stroke-width="3"/>'
 elif family=='Belt':
  var width=clampf(float(p.get('width',30.))*.35,5.,23.);line='<ellipse cx="48" cy="35" rx="37" ry="18" stroke-width="%s"/>'%width
  if p.get('buckle',true):line+='<rect x="36" y="41" width="24" height="16" rx="%s" fill="#263747" stroke="#d3ba80" stroke-width="4"/>'%(7 if p.get('buckle_shape','')=='Oval' else 2)
  if p.get('keepers',false) and p.get('construction','Leather belt')!='Waist chain':line+='<path d="M66 41 L66 55 M72 38 L72 51" stroke="#aa8057" stroke-width="4"/>'
  if p.get('slots',false) and p.get('construction','Leather belt')=='Leather belt':
   for x in [22,27,32]:line+='<rect x="%s" y="45" width="3" height="2" fill="#122532" stroke-width=".5"/>'%x
  if p.get('drop_chain',false):line+='<path d="M63 49 Q90 79 82 37"/>'
 elif family=='Hair ornament':
  var shape=str(p.get('construction','Barrette'))
  if shape=='Bow':line='<path d="M48 34 Q10 4 14 38 Q13 63 48 34 Q83 4 83 38 Q84 63 48 34Z" fill="#9b6987"/><path d="M43 38 L30 67 L43 61 L48 40 L58 67 L70 65 L54 37" fill="#9b6987"/><ellipse cx="48" cy="34" rx="7" ry="12" fill="#bb8ca7"/>'
  elif shape=='Headband':line='<path d="M15 59 C7 2 89 2 81 59" stroke-width="8"/>'
  elif shape=='Hairpin':line='<path d="M36 65 V16 Q48 0 60 16 V65" stroke-width="3"/>'
  elif shape=='Hair ring':line='<ellipse cx="48" cy="36" rx="22" ry="25" stroke-width="6"/>'
  else:
   line='<rect x="16" y="25" width="64" height="20" rx="9" fill="#6e899b"/>'
   for i in 7:line+='<path d="M%s 44 V53"/>'%(24+i*8)
   if p.get('ornaments',false):
    for i in 5:line+='<circle cx="%s" cy="34" r="4" fill="#a9c3bf"/>'%(26+i*11)
 elif family=='Watch':
  line='<path d="M35 4 H61 V68 H35Z" fill="#765f48"/><rect x="24" y="15" width="48" height="42" rx="%s" fill="#354654" stroke="#c6d5e5" stroke-width="4"/>'%(21 if p.get('case_shape','Round') in ['Round','Oval'] else 5)
  if p.get('face_style','Analog')=='Digital':line+='<path d="M33 30 V43 M40 30 H47 V43 H40Z M54 30 H61 V43 H54Z" stroke="#9ad6c4"/>'
  else:line+='<path d="M48 23 V27 M48 45 V49 M32 36 H36 M60 36 H64 M40 29 L48 36 L58 29" stroke="#e3d9bf"/>'
 elif family in ['Bracelet','Arm band','Anklet']:
  line='<ellipse cx="48" cy="38" rx="29" ry="21" stroke-width="%s"/>'%clampf(float(p.get('width',10.))*.45,2.,9.)
  if p.get('construction','')=='Beads':
   for i in 16:
    var a=TAU*i/16.;line+='<circle cx="%.1f" cy="%.1f" r="4" fill="%s"/>'%[48.+cos(a)*29.,38.+sin(a)*21.,metal]
  if p.get('clasp',false):line+='<rect x="38" y="13" width="20" height="10" fill="#43525d"/>'
 elif family=='Hat':
  var type_=str(p.get('construction','Structured'));var brim=clampf(float(p.get('brim_width',45.))*.25,4.,28.);var height=clampf(float(p.get('crown_height',105.))*.22,13.,38.)
  if type_=='Beanie':line='<path d="M23 49 V28 Q48 %s 73 28 V49Z" fill="%s"/><rect x="22" y="43" width="52" height="12" rx="4" fill="#a4bcca"/>'%[28.-height,cloth]
  else:
   line='<path d="M24 47 L28 %.1f Q48 %.1f 68 %.1f L72 47Z" fill="%s"/>'%[47.-height,40.-height,47.-height,cloth]
   if p.get('brim',true):line+='<path d="M%.1f 48 Q48 59 %.1f 48" stroke-width="6"/>'%[24.-brim if type_!='Cap' else 24.,72.+brim]
   if p.get('band',true):line+='<path d="M25 42 Q48 46 71 42" stroke="#d3ba80" stroke-width="4"/>'
 elif family=='Mask':
  line='<path d="M15 28 Q2 40 15 49 M81 28 Q94 40 81 49"/><path d="M15 27 Q48 11 81 27 L78 51 Q48 67 18 51Z" fill="%s"/>'%cloth
  if p.get('construction','') in ['Full face rigid','Decorative eye mask']:
   var bottom=61 if p.get('construction','')=='Full face rigid' else 43
   line='<path d="M19 17 Q48 3 77 17 L73 %s Q48 70 23 %sZ" fill="%s"/><path d="M26 29 Q34 19 42 29 Q34 36 26 29Z M54 29 Q62 19 70 29 Q62 36 54 29Z" fill="#172333"/><path d="M48 27 L44 43 H52"/>'%[bottom,bottom,cloth]
   if p.get('eye_lenses',false):line+='<ellipse cx="34" cy="28" rx="8" ry="5" fill="#80bfd9" opacity=".5"/><ellipse cx="62" cy="28" rx="8" ry="5" fill="#80bfd9" opacity=".5"/>'
  elif p.get('construction','')=='Pleated cloth':
   for y in [32,39,46]:line+='<path d="M22 %s Q48 %s 74 %s" stroke="#bdced8"/>'%[y,y+4,y]
  elif p.get('filters',false):
   for x in [31,65]:line+='<circle cx="%s" cy="43" r="11" fill="#43525d"/><path d="M%s 39 H%s M%s 44 H%s"/>'%[x,x-7,x+7,x-7,x+7]
  else:line+='<path d="M48 22 V58" stroke="#bdced8"/>'
  if p.get('panel_style','None')!='None' and not p.get('construction','') in ['Full face rigid','Decorative eye mask']:
   line+='<rect x="31" y="32" width="34" height="20" rx="2" fill="#3c505f" stroke="#c4d2dc"/>'
   if p.panel_style=='Mesh insert':
    for x in [36,42,48,54,60]:line+='<path d="M%s 33 V51" stroke-width="1"/>'%x
    for y in [37,43,49]:line+='<path d="M32 %s H64" stroke-width="1"/>'%y
 else:return null
 var svg='<svg xmlns="http://www.w3.org/2000/svg" width="96" height="72"><rect width="96" height="72" rx="8" fill="#172333"/><g fill="none" stroke="%s" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">%s</g></svg>'%[metal,line];var image=Image.new();image.load_svg_from_string(svg);var texture=ImageTexture.create_from_image(image);cache[key]=texture;return texture
static func material(color:String)->Texture2D:
 var key='material:'+color
 if cache.has(key):return cache[key]
 var image=Image.create(40,28,false,Image.FORMAT_RGB8);image.fill(Color(color));var texture=ImageTexture.create_from_image(image);cache[key]=texture;return texture

static func category_icon(title:String)->Texture2D:
 var key='category:'+title
 if cache.has(key):return cache[key]
 var line=''
 match title:
  'Hair':line='<path d="M22 61 V29 Q24 5 48 8 Q73 5 76 29 V61 L63 53 V28 Q48 16 33 28 V53Z" fill="#7d9ba9"/><path d="M34 17 Q43 30 27 48 M49 12 Q57 31 45 53 M63 17 Q73 35 66 48"/>'
  'Face':line='<path d="M25 15 Q48 2 71 15 L67 49 L48 65 L29 49Z"/><path d="M35 32 H42 M54 32 H61 M47 31 L43 43 H52 M37 51 Q48 55 59 51"/><circle cx="59" cy="43" r="4" fill="#79c9dc"/>'
  'Wrists':line='<path d="M34 8 L35 43 L26 57 L35 65 L58 63 L66 49 L60 42 L61 8"/><rect x="31" y="30" width="34" height="14" rx="4" fill="#79c9dc"/>'
  'Torso & Waist':line='<path d="M28 10 L19 26 L32 31 L33 61 H63 L64 31 L77 26 L68 10Z"/><path d="M33 48 H63" stroke="#79c9dc" stroke-width="8"/><rect x="43" y="43" width="10" height="10"/>'
  'Legs & Feet':line='<path d="M30 8 H66 L61 50 L72 60 L70 66 H52 L48 34 L44 66 H26 L24 60 L35 50Z"/><path d="M32 51 L44 53 M52 53 L64 51" stroke="#79c9dc" stroke-width="7"/>'
  _:
   var standard=load('res://character_lab/scripts/ui/option_diagrams.gd').icon(title,'Accessory category')
   if standard!=null:return standard
 if line=='':return null
 var svg='<svg xmlns="http://www.w3.org/2000/svg" width="96" height="72"><rect width="96" height="72" rx="8" fill="#172333"/><g fill="none" stroke="#c6d5e5" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round">%s</g></svg>'%line
 var image=Image.new();image.load_svg_from_string(svg);var texture=ImageTexture.create_from_image(image);cache[key]=texture;return texture

static func tip_icon(profile_:String)->Texture2D:
 var key='tip:'+profile_
 if cache.has(key):return cache[key]
 var shape='<path d="M14 19 H61 Q83 19 83 39 V55 H69 V39 Q69 33 61 33 H14Z" fill="#768997"/>'
 if profile_=='Round':shape='<path d="M14 26 H61 Q76 26 76 42 V55" stroke="#9aacbb" stroke-width="12" stroke-linecap="round"/>'
 elif profile_=='Tapered':shape='<path d="M14 19 H61 Q83 19 79 55 L74 61 L69 52 V39 Q69 33 61 33 H14Z" fill="#9aacbb"/>'
 var svg='<svg xmlns="http://www.w3.org/2000/svg" width="96" height="72"><rect width="96" height="72" rx="8" fill="#172333"/>'+shape+'</svg>';var image=Image.new();image.load_svg_from_string(svg);var texture=ImageTexture.create_from_image(image);cache[key]=texture;return texture

static func clasp_icon(style:String)->Texture2D:
 var key='clasp:'+style
 if cache.has(key):return cache[key]
 var shape='<rect x="17" y="18" width="62" height="36" rx="7" fill="none" stroke="#c5d3db" stroke-width="5"/>'
 if style=='Classic buckle':shape+='<path d="M48 20 V52" stroke="#a9b9c5" stroke-width="4"/>'
 elif style=='Pin buckle':shape+='<path d="M29 20 V52 M29 36 H72" stroke="#a9b9c5" stroke-width="4"/>'
 else:
  shape='<rect x="17" y="18" width="62" height="36" rx="5" fill="#738392" stroke="#c5d3db" stroke-width="2"/><path d="M20 20 V52 M76 20 V52" stroke="#344553" stroke-width="5"/>'
  if style=='Butterfly clasp':shape+='<path d="M48 19 V53" stroke="#233645" stroke-width="2"/><rect x="39" y="28" width="18" height="16" rx="3" fill="#c5d3db"/>'
  else:shape+='<rect x="54" y="28" width="18" height="16" rx="3" fill="#c5d3db"/>'
 var svg='<svg xmlns="http://www.w3.org/2000/svg" width="96" height="72"><rect width="96" height="72" rx="8" fill="#172333"/>'+shape+'</svg>';var image=Image.new();image.load_svg_from_string(svg);var texture=ImageTexture.create_from_image(image);cache[key]=texture;return texture
