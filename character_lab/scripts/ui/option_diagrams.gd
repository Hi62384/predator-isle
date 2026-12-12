extends RefCounted
## Explicit option schematics, not rendered-character previews or generated photos.
static var cache={}
static func icon(label:String,context:String='')->Texture2D:
 var key=context+':'+label
 if cache.has(key):return cache[key]
 var text=label.to_lower();var ctx=context.to_lower();var ink='#c6d5e5';var accent='#79c9dc';var line=''
 if ctx in ['eyes.mode','eyes.pupil_shape']:
  line='<ellipse cx="48" cy="36" rx="36" ry="21" fill="%s"/>'%('#79c9ff' if text=='solid color' else '#d4dce3')
  if text!='solid color':
   line+='<circle cx="48" cy="36" r="18" fill="%s"/>'%('#9b66ca' if text=='fantasy iris' else '#718b79')
   if text=='vertical slit':line+='<path d="M48 19 Q39 36 48 53 Q57 36 48 19Z" fill="#172333"/>'
   elif text=='horizontal slit':line+='<path d="M31 36 Q48 27 65 36 Q48 45 31 36Z" fill="#172333"/>'
   else:line+='<circle cx="48" cy="36" r="7" fill="#172333"/>'
   if text=='fantasy iris':line+='<path d="M48 18 L52 28 L64 25 L58 36 L65 44 L52 44 L48 54 L43 44 L31 44 L38 35 L33 25 L44 28Z" stroke="#c2eaff"/>'
 elif text in ['head','eyes','eye texture','eyelashes','nose','mouth','ears','eyebrows'] or 'face starting' in text or text in ['soft oval','heart-shaped','rounded','angular']:
  var outline='M23 12 Q48 0 73 12 L70 43 Q64 61 48 65 Q31 61 26 43 Z'
  if text=='rounded':outline='M20 15 Q48 -2 76 15 Q85 50 48 65 Q12 50 20 15 Z'
  elif text=='angular':outline='M23 12 L72 12 L76 42 L63 61 L33 61 L20 42 Z'
  elif text=='heart-shaped':outline='M20 14 Q48 -1 76 14 L69 39 L48 65 L27 39 Z'
  line='<path d="%s" fill="#445163"/><path d="M30 30 Q36 26 42 30 M54 30 Q60 26 66 30 M47 31 L43 43 L51 43 M37 51 Q48 55 59 51"/>'%outline
  var area={'eyes':'<ellipse cx="36" cy="31" rx="10" ry="6"/><ellipse cx="60" cy="31" rx="10" ry="6"/>','eyebrows':'<path d="M26 23 Q35 17 44 23 M52 23 Q61 17 70 23"/>','nose':'<path d="M47 29 L42 44 L53 44"/>','mouth':'<path d="M35 52 Q48 46 61 52 Q48 58 35 52"/>','ears':'<ellipse cx="20" cy="33" rx="5" ry="11"/><ellipse cx="76" cy="33" rx="5" ry="11"/>'}.get(text,'')
  if text=='eye texture':area='<ellipse cx="48" cy="33" rx="20" ry="10"/><circle cx="48" cy="33" r="8" fill="#79c9dc"/><circle cx="48" cy="33" r="4" fill="#172333"/>'
  elif text=='eyelashes':area='<path d="M26 30 Q36 23 46 30 M50 30 Q60 23 70 30 M28 27 L25 21 M34 25 L32 18 M40 26 L41 19 M55 26 L54 19 M61 25 L63 18 M67 28 L71 22"/>'
  line+='<g stroke="%s" stroke-width="3">%s</g>'%[accent,area]
 elif 'eye starting' in ctx:
  var height=15. if text=='round' else 8. if text=='almond' or text=='low crease' else 11.
  var tilt=-7. if text=='upturned' else 7. if text=='downturned' else 0.
  line='<path d="M12 38 Q48 %.1f 84 %.1f Q48 %.1f 12 38 Z"/><circle cx="48" cy="37" r="9" fill="#79c9dc"/><circle cx="48" cy="37" r="4" fill="#172333"/>'%[38.-height,38.+tilt,38.+height]
  if text!='low crease':line+='<path d="M17 %.1f Q48 %.1f 79 %.1f" stroke="#91a7bc"/>'%[29. if text=='hooded' else 25.,29.-height if text=='hooded' else 18.-height,25.+tilt]
  if text=='deep-set':line+='<path d="M12 22 Q48 7 84 22" stroke="#445163" stroke-width="9"/>'
  elif text=='projecting':line+='<ellipse cx="48" cy="37" rx="29" ry="23" stroke="#445163"/>'
 elif 'eyelashes' in ctx:
  line='<path d="M12 47 Q48 20 84 47"/>'
  for i in 11:
   var x=15+i*6.5;var y=47.-sin(float(i)/10.*PI)*14.;var extent=13.+(i*.9 if text=='cat eye' else 6.*sin(float(i)/10.*PI) if text=='doll' else 0.);var bend=8. if text=='curled' else 0. if text=='straight' else 4.;var fan=(i-5)*1.2 if text=='fanned' else (i-5)*.5
   line+='<path d="M%.1f %.1f Q%.1f %.1f %.1f %.1f" stroke-width="1.4"/>'%[x,y,x+fan,y-extent*.5,x+fan+bend,y-extent]
 elif 'glasses' in ctx or text in ['round','rectangular','sunglasses','oval','rounded square','cat eye','aviator','wire round','micro round','half rim','frameless','sport']:
  var rx=14 if not 'micro' in text else 10;var ry=13 if 'round' in text else 9
  for x in [28,68]:
   if text in ['rectangular','rounded square','sport']:line+='<rect x="%s" y="24" width="30" height="20" rx="%s"/>'%[x-15,2 if text=='rectangular' else 7]
   elif text=='cat eye':line+='<path d="M%s 22 L%s 43 Q%s 50 %s 27 Z"/>'%[x-18,x-12,x+15,x+17]
   else:line+='<ellipse cx="%s" cy="34" rx="%s" ry="%s"/>'%[x,rx,ry]
  line+='<path d="M42 32 Q48 27 54 32 M12 30 L3 24 M84 30 L93 24"/>'
 elif 'hair' in ctx and not 'body' in ctx and not 'facial' in ctx:
  line='<ellipse cx="43" cy="39" rx="21" ry="25" fill="#445163"/>'
  if text=='cornrows':
   for x in range(25,66,7):line+='<path d="M%s 32 Q%s 3 %s 12" stroke="#a7bdcd" stroke-width="4"/>'%[x,x-6,x]
  elif text in ['pigtails','space buns','boxer braids']:
   for x in [17,72]:
    if text=='space buns':line+='<circle cx="%s" cy="19" r="11" fill="#a7bdcd"/>'%x
    elif text=='pigtails':line+='<path d="M%s 24 Q%s 43 %s 65" stroke="#a7bdcd" stroke-width="10"/>'%[x,x-4,x+2]
    else:
     for j in 7:line+='<ellipse cx="%s" cy="%s" rx="4" ry="5" fill="#a7bdcd"/>'%[x+j%2*3,24+j*6]
  elif text in ['mohawk','faux hawk']:line+='<path d="M39 30 L39 9 L45 1 L51 9 L51 30Z" fill="#a7bdcd"/>'
  elif text=='flat top':line+='<path d="M23 29 L23 7 L63 7 L63 29Z" fill="#a7bdcd"/>'
  elif text in ['pompadour','quiff','slicked back']:line+='<path d="M22 30 C7 0 58 -4 65 19 L61 29 Q46 12 22 30Z" fill="#a7bdcd"/>'
  elif text in ['locs','braided locks','long curly']:
   for x in range(16,76,9):line+='<path d="M%s 16 Q%s 35 %s 45 T%s 67" stroke="#a7bdcd" stroke-width="5"/>'%[x,x+8,x,x+3]
  elif 'bun' in text:line+='<circle cx="73" cy="24" r="14" fill="#a7bdcd"/><path d="M63 19 Q78 9 82 27 Q73 37 65 25" stroke="#425060"/>'
  elif 'ponytail' in text:line+='<path d="M58 20 Q86 17 83 45 L72 66 Q76 41 59 31 Z" fill="#a7bdcd"/>'
  elif text=='fantasy braid':
   line+='<path d="M22 24 Q47 -4 65 24 M24 21 Q48 5 64 21" stroke="#a7bdcd" stroke-width="5"/><circle cx="46" cy="8" r="8" fill="#a7bdcd"/>'
   for x in [18,28,61,72]:
    for j in 7:line+='<ellipse cx="%s" cy="%s" rx="3" ry="4" fill="#a7bdcd"/>'%[x+j%2*2,24+j*6]
  elif 'braid' in text:
   for i in 7:line+='<ellipse cx="%s" cy="%s" rx="6" ry="6" fill="#a7bdcd"/>'%[70+(i%2)*4,23+i*6]
  elif 'coily' in text or 'afro' in text:
   for i in 9:line+='<circle cx="%s" cy="%s" r="10" fill="#a7bdcd"/>'%[20+i*6,16+(i%2)*5]
  elif 'long' in text or 'shoulder' in text or 'bob' in text:line+='<path d="M20 22 Q43 -2 65 22 L72 %s L57 %s L58 27 Q40 18 24 31 L26 %s L13 %s Z" fill="#a7bdcd"/>'%[64 if 'bob' not in text else 45,64 if 'bob' not in text else 45,64 if 'bob' not in text else 45,64 if 'bob' not in text else 45]
  elif text!='bald':line+='<path d="M21 30 Q18 5 45 7 Q71 7 64 31 L55 20 L27 23 Z" fill="#a7bdcd"/>'
 elif text in ['pylon','wooden peg','running blade','anatomical shell','articulated mechanical']:
  line='<path d="M33 8 L62 8 L59 28 Q48 35 36 28 Z" fill="#445163"/>'
  if text=='wooden peg':line+='<path d="M39 29 L57 29 L52 65 L44 65 Z" fill="#96734d"/><path d="M43 34 L46 61 M51 33 L50 60" stroke="#d8b889"/>'
  elif text=='running blade':line+='<path d="M49 30 C27 45 33 62 56 62 L75 62" stroke="#79c9dc" stroke-width="6"/>'
  elif text=='anatomical shell':line+='<path d="M36 28 Q31 44 42 56 L42 64 L72 64 Q67 56 54 56 L59 28 Z" fill="#a7bdcd"/>'
  else:
   line+='<path d="M48 31 V57 L67 62" stroke="#d5c48d" stroke-width="5"/><path d="M35 65 L74 65" stroke-width="5"/>'
   if text=='articulated mechanical':line+='<path d="M36 31 L39 55 M60 31 L56 55" stroke-width="3"/><circle cx="48" cy="55" r="6" fill="#445163"/>'
 elif text in ['both','left','right']:
  line='<path d="M48 7 L48 62" stroke-dasharray="3 3"/><ellipse cx="29" cy="34" rx="14" ry="24" fill="%s"/><ellipse cx="67" cy="34" rx="14" ry="24" fill="%s"/>'%[accent if text in ['both','right'] else '#334155',accent if text in ['both','left'] else '#334155']
 elif text in ['scar','drawing','image'] or 'paint' in ctx:
  line='<rect x="10" y="10" width="76" height="50" rx="7" fill="#81645c"/>'
  if 'scar' in text:line+='<path d="M20 49 Q36 15 52 31 T77 20" stroke="#c37c75" stroke-width="5"/>'
  elif 'image' in text:line+='<rect x="23" y="19" width="48" height="33" fill="#528095"/><circle cx="36" cy="28" r="5" fill="#e0bd68"/><path d="M24 48 L43 33 L54 43 L66 28 L71 51 Z" fill="#71ab8a"/>'
  else:line+='<path d="M20 45 Q25 12 43 31 T76 21 M20 52 Q46 39 76 52" stroke="%s" stroke-width="4"/>'%accent
 elif 'facial' in ctx or text in ['stubble','short beard','full beard','long beard','goatee','van dyke','mustache','handlebar','chinstrap','mutton chops','soul patch']:
  line='<ellipse cx="48" cy="29" rx="23" ry="25" fill="#445163"/>'
  if 'mustache' in text or 'handlebar' in text or 'van dyke' in text:line+='<path d="M24 39 Q38 30 48 38 Q58 30 72 39 Q58 46 48 40 Q38 46 24 39 Z" fill="#a7bdcd"/>'
  if 'beard' in text or 'goatee' in text or 'van dyke' in text:line+='<path d="M%s 36 L%s 51 Q48 %s %s 51 L%s 36 L57 47 L39 47 Z" fill="#a7bdcd"/>'%[26 if 'beard' in text else 35,30 if 'beard' in text else 38,70 if 'long' in text else 63,66 if 'beard' in text else 58,70 if 'beard' in text else 61]
  if 'stubble' in text:
   for i in 35:line+='<circle cx="%s" cy="%s" r=".8" fill="#a7bdcd"/>'%[28+(i*13)%40,37+(i*7)%19]
 elif text in ['chest','abdomen','back','arms','legs','neck','torso','hips','pelvis','hands','feet','shoulders','biceps','triceps','forearms','quadriceps','hamstrings','calves','glutes']:
  line='<circle cx="48" cy="10" r="7"/><path d="M37 23 L25 44 M59 23 L71 44 M37 22 L59 22 L57 44 L39 44 Z M42 44 L38 66 M54 44 L58 66"/>'
  var regions={'chest':[36,23,24,10],'abdomen':[40,34,16,10],'back':[36,23,24,21],'arms':[23,23,14,24],'legs':[34,45,28,21],'neck':[43,16,10,7],'torso':[39,32,18,12],'hips':[37,42,22,7],'pelvis':[37,42,22,7],'hands':[20,42,10,8],'feet':[31,62,12,7],'shoulders':[30,20,13,9],'biceps':[27,28,10,11],'triceps':[27,28,10,11],'forearms':[22,37,10,11],'quadriceps':[36,46,10,12],'hamstrings':[36,46,10,12],'calves':[34,56,9,10],'glutes':[37,40,22,10]};var r=regions[text]
  line+='<rect x="%s" y="%s" width="%s" height="%s" rx="4" fill="%s" stroke="none"/>'%[r[0],r[1],r[2],r[3],accent]
 elif text in ['fine','coarse','wavy','fibrous','suture imprint','smooth healed']:
  if text=='suture imprint':
   line='<path d="M15 35 Q48 27 81 35" stroke="#be8880"/>'
   for i in 7:line+='<path d="M%s 25 L%s 43" stroke="#be8880"/>'%[24+i*8,21+i*8]
  else:
   for i in (5 if text=='coarse' else 11):line+='<path d="M10 %s Q40 %s 85 %s" stroke-width="%s"/>'%[12+i*(10 if text=='coarse' else 4),45 if text in ['wavy','fibrous'] else 12+i*(10 if text=='coarse' else 4),12+i*(10 if text=='coarse' else 4),3 if text=='coarse' else 1]
 elif text in ['round brush','square brush','circle','square','raise','lower','expand','contract','move','smooth','thin','fill','reset','erase','navigate','sculpt','paint'] or 'outward' in text or 'inward' in text:
  if 'square' in text:line='<rect x="28" y="15" width="40" height="40" rx="2" fill="%s"/>'%accent
  elif text in ['move','navigate']:line='<path d="M48 8 V62 M21 35 H75 M48 8 L42 16 M48 8 L54 16 M21 35 L29 29 M21 35 L29 41"/>'
  elif text in ['raise','expand'] or 'outward' in text:line='<path d="M10 48 Q30 48 36 31 Q48 8 60 31 Q66 48 86 48 M48 34 V10 M42 17 L48 10 L54 17"/>'
  elif text in ['lower','contract'] or 'inward' in text:line='<path d="M10 22 Q30 22 36 40 Q48 63 60 40 Q66 22 86 22 M48 16 V46 M42 39 L48 46 L54 39"/>'
  else:line='<circle cx="48" cy="35" r="23" fill="%s" fill-opacity=".35"/><circle cx="48" cy="35" r="11" fill="%s"/>'%[accent,accent]
 elif text in ['none','bald','neutral']:
  line='<circle cx="48" cy="35" r="23"/><path d="M31 52 L65 18"/>'
 elif '2k' in text or '1k' in text or '512' in text or text in ['gameplay','balanced','creator','automatic','fixed']:
  var count=8 if '2k' in text or text=='creator' else 5 if '1k' in text or text=='balanced' else 3
  for x in count:
   for y in count:line+='<rect x="%s" y="%s" width="%s" height="%s" fill="%s"/>'%[19+x*58./count,7+y*58./count,58./count-2,58./count-2,accent if (x+y)%2 else '#435970']
 elif 'earring' in ctx or text in ['hoops','studs','huggies','drop','double hoop','bar drop']:
  line='<path d="M43 9 Q69 4 67 28 Q64 42 52 45 Q42 53 39 39" stroke="#77899a"/>'
  if text=='studs':line+='<circle cx="49" cy="42" r="5" fill="#d5c48d"/>'
  else:
   line+='<ellipse cx="49" cy="47" rx="%s" ry="%s" stroke="#d5c48d"/>'%[6 if text=='huggies' else 11,8 if text=='huggies' else 14]
   if text=='double hoop':line+='<ellipse cx="49" cy="53" rx="7" ry="10"/>'
   if 'drop' in text:line+='<path d="M49 43 V64" stroke="#d5c48d"/><ellipse cx="49" cy="62" rx="4" ry="7" fill="#74b5c6"/>'
 elif any_word(text,['pendant','chain','choker','dog tag','gem drop','cuff','beads','band','gem','nose stud','septum','lip ring','brow bar','barrette','hairpins']):
  if any_word(text,['chain','pendant','choker','dog tag','gem drop']):
   line='<path d="M16 11 Q48 78 80 11" stroke="#d5c48d"/>'
   if text=='double chain':line+='<path d="M18 11 Q48 61 78 11"/>'
   if text in ['pendant','gem drop','dog tag']:line+='<rect x="41" y="45" width="14" height="17" rx="4" fill="%s"/>'%('#75b4c5' if text=='gem drop' else '#d5c48d')
  elif text in ['hairpins','barrette','brow bar']:
   line='<path d="M22 50 L71 18 M28 55 L77 23" stroke="#d5c48d" stroke-width="4"/>'
  else:
   line='<ellipse cx="48" cy="37" rx="25" ry="19" stroke="#d5c48d" stroke-width="%s"/>'%('7' if text=='cuff' else '3')
   if 'gem' in text or 'stud' in text:line+='<path d="M40 15 L48 9 L56 15 L48 24 Z" fill="#75b4c5"/>'
   if text=='beads':
    for i in 12:line+='<circle cx="%.1f" cy="%.1f" r="4" fill="#75b4c5"/>'%[48+25*cos(i*TAU/12),37+19*sin(i*TAU/12)]
 elif text in ['slight smile','smile','frown','anger','surprise','fear','sadness','squint','blink']:
  line='<ellipse cx="48" cy="35" rx="25" ry="29" fill="#445163"/>'
  line+='<path d="M30 %s L41 %s M55 %s L66 %s"/>'%[22 if text=='anger' else 25,29 if text=='anger' else 23,29 if text=='anger' else 23,22 if text=='anger' else 25]
  if text in ['blink','squint']:line+='<path d="M30 34 Q36 37 42 34 M54 34 Q60 37 66 34"/>'
  else:line+='<ellipse cx="36" cy="33" rx="4" ry="%s"/><ellipse cx="60" cy="33" rx="4" ry="%s"/>'%[7 if text in ['surprise','fear'] else 3,7 if text in ['surprise','fear'] else 3]
  line+='<path d="M34 50 Q48 %s 62 50"/>'%[62 if 'smile' in text else 42 if text in ['frown','anger','sadness'] else 51]
 elif text in ['a-pose','t-pose','idle','walk','seated','male','female','custom / androgynous']:
  line='<circle cx="48" cy="10" r="7"/><path d="M48 17 L48 41 M48 23 L%s %s M48 23 L%s %s M48 41 L%s %s M48 41 L%s %s"/>'%[25,23 if text=='t-pose' else 40,71,23 if text=='t-pose' else 40,30 if text=='walk' else 38,57 if text=='seated' else 66,67 if text=='walk' else 58,55 if text=='seated' else 66]
 else:return null
 var svg='<svg xmlns="http://www.w3.org/2000/svg" width="96" height="72" viewBox="0 0 96 72"><rect width="96" height="72" rx="7" fill="#172333"/><g fill="none" stroke="%s" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">%s</g></svg>'%[ink,line]
 var image=Image.new();image.load_svg_from_string(svg);var texture=ImageTexture.create_from_image(image);cache[key]=texture;return texture
static func any_word(text:String,words:Array)->bool:
 for word in words:
  if str(word) in text:return true
 return false
static func decorate(root:Node,context:String)->void:
 if root is OptionButton:
  root.fit_to_longest_item=false;root.clip_text=true;root.size_flags_horizontal=Control.SIZE_EXPAND_FILL
  root.add_theme_constant_override('icon_max_width',64);root.get_popup().add_theme_constant_override('icon_max_width',64)
  for i in root.item_count:
   if root.get_item_icon(i)!=null:continue
   var texture=icon(root.get_item_text(i),str(root.get_meta('diagram_context',context)))
   if texture!=null:root.set_item_icon(i,texture)
 for child in root.get_children():decorate(child,context)

static func paint_layer_icon(layer:Dictionary)->Texture2D:
 var key='paint:'+str(hash([layer.get('image',''),layer.get('tiles',{}),layer.get('color',''),layer.get('kind','')]))
 if cache.has(key):return cache[key]
 var image=Image.new();var encoded=str(layer.get('image','')) if layer.get('kind','')=='Image' else ''
 if encoded=='' and not layer.get('tiles',{}).is_empty():encoded=str(layer.tiles[layer.tiles.keys()[0]])
 if encoded=='' or image.load_png_from_buffer(Marshalls.base64_to_raw(encoded))!=OK:return icon(str(layer.get('kind','Drawing')),'Paint')
 image.convert(Image.FORMAT_RGBA8);var rect=image.get_used_rect()
 if rect.size.x>0 and rect.size.y>0:image=image.get_region(rect)
 var factor=minf(96./image.get_width(),72./image.get_height());image.resize(maxi(1,roundi(image.get_width()*factor)),maxi(1,roundi(image.get_height()*factor)),Image.INTERPOLATE_LANCZOS)
 if layer.get('kind','')!='Image':
  var tint=Color(str(layer.get('color','#ffffff')))
  for y in image.get_height():
   for x in image.get_width():
    var c=image.get_pixel(x,y)
    if layer.get('kind','')=='Scar':c=Color(tint.r,tint.g,tint.b,c.a)
    else:c=Color(c.r/maxf(c.a,.001)*tint.r,c.g/maxf(c.a,.001)*tint.g,c.b/maxf(c.a,.001)*tint.b,c.a)
    image.set_pixel(x,y,c)
 var texture=ImageTexture.create_from_image(image);cache[key]=texture;return texture

static func recipe_icon(recipe:Dictionary)->Texture2D:
 var key='recipe:'+str(recipe.get('id',''))
 if cache.has(key):return cache[key]
 var m:Dictionary=recipe.get('morphs',{});var drawing='';var tone=float(recipe.get('skin',{}).get('tone',.35));var fill=Color('#dcc1ac').lerp(Color('#725341'),tone).to_html(false)
 if str(recipe.get('id','')).begins_with('A') or str(recipe.get('id','')).begins_with('B'):
  var torso=recipe.get('curves',{}).get('torso',{}).get('width',[0,0,0,0,0,0]);var stature=clampf(float(m.get('height_scale',1.)),.6,1.5);var breadth=clampf(float(m.get('frame_breadth',0.)),-.5,1.5);var ybase=66.;var height=56.*clampf(stature,.7,1.05);var head_y=ybase-height;var shoulder_y=head_y+14.;var hip_y=head_y+height*.58;var shoulder=12.+breadth*5.+float(torso[4])*4.;var waist=8.+float(torso[2])*4.;var hip=10.+float(torso[0])*4.
  drawing='<circle cx="48" cy="%.1f" r="6"/><path d="M%.1f %.1f Q%.1f %.1f %.1f %.1f L%.1f %.1f Q%.1f %.1f %.1f %.1f Z"/><path d="M%.1f %.1f L%.1f %.1f M%.1f %.1f L%.1f %.1f M43 %.1f L38 66 M53 %.1f L58 66" fill="none" stroke-width="6"/>'%[head_y+6,48-shoulder,shoulder_y,48-waist,shoulder_y+10,48-hip,hip_y,48+hip,hip_y,48+waist,shoulder_y+10,48+shoulder,shoulder_y,48-shoulder,shoulder_y,30-breadth*3,hip_y+5,48+shoulder,shoulder_y,66+breadth*3,hip_y+5,hip_y,hip_y]
 else:
  var width=17.*clampf(1.+float(m.get('head-scale-horiz-incr',0.))*.2-float(m.get('head-scale-horiz-decr',0.))*.2,.6,1.5);var jaw=11.*float(m.get('jaw_width',1.));var length=26.*float(m.get('face_length',1.));var nose=5.+float(m.get('nose-scale-depth-incr',0.))*4.;var chin=float(m.get('chin-prominent-incr',0.))*3.-float(m.get('chin-prominent-decr',0.))*3.
  drawing='<path d="M%.1f 15 Q28 3 %.1f 15 L%.1f %.1f Q28 %.1f %.1f %.1f Z"/><path d="M65 14 Q82 11 80 27 L%.1f 36 L79 39 L%.1f 49 L75 61 L62 54 Z"/><path d="M19 31 H25 M31 31 H37 M23 48 H33" fill="none" stroke="#344456"/>'%[28-width,28+width,28+jaw,28+length,37+length,28-jaw,28+length,80+nose,79+chin]
 var svg='<svg xmlns="http://www.w3.org/2000/svg" width="96" height="72"><rect width="96" height="72" rx="7" fill="#172333"/><g fill="#%s" stroke="#%s" stroke-width="2" stroke-linejoin="round" stroke-linecap="round">%s</g></svg>'%[fill,fill,drawing];var image=Image.new();image.load_svg_from_string(svg);var texture=ImageTexture.create_from_image(image);cache[key]=texture;return texture
