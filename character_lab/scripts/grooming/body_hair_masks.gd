extends RefCounted
## Continuous independently seeded follicle fields. No repeated multi-hair card stamps.
const Fade=preload('res://character_lab/scripts/grooming/body_hair_fade.gd')
const Regions=preload('res://character_lab/scripts/grooming/body_hair_regions.gd')
const SIZE=1024
const TILE=.16
static var texture:Texture2DArray
static var images:Array[Image]=[]
static var signatures:Array[String]=[]
static var generation_count=0
static var bake_images:Array[Image]=[]
static var interactive=false
static var worker:Thread
static var worker_region=-1
static var worker_signature=''
static var pending:Dictionary={}
static var desired:Dictionary={}
static var worker_ms=0.
static var completed_updates=0
static func signature(cfg:Dictionary)->String:return JSON.stringify([float(cfg.length_mm),float(cfg.thickness),float(cfg.curl)])
static func poll()->void:
 if worker!=null and not worker.is_alive():
  var result=worker.wait_to_finish();worker=null
  if desired.get(worker_region,worker_signature)==worker_signature and worker_signature!=signatures[worker_region]:
   images[worker_region]=result.image;texture.update_layer(result.image,worker_region);signatures[worker_region]=worker_signature
  worker_ms=result.ms;generation_count+=1;completed_updates+=1
 if worker==null and not pending.is_empty():
  worker_region=int(pending.keys()[0]);var cfg=pending[worker_region];pending.erase(worker_region);worker_signature=signature(cfg)
  if signatures[worker_region]==worker_signature:return
  var region=worker_region;worker=Thread.new();worker.start(func():
   var start=Time.get_ticks_usec();var image=generate(cfg,region%11)
   return {'image':image,'ms':(Time.get_ticks_usec()-start)/1000.})
static func finish_pending()->void:
 while worker!=null or not pending.is_empty():
  if worker!=null and worker.is_alive():OS.delay_msec(1)
  poll()
static func shutdown()->void:
 pending.clear()
 if worker!=null:worker.wait_to_finish();worker=null

static func ensure(settings:Dictionary)->void:
 var count=22 if settings.get('asymmetric',false) or images.size()>11 else 11
 if images.size()<count:
  while images.size()<count:
   var im=Image.create(SIZE,SIZE,false,Image.FORMAT_RGBA8);im.generate_mipmaps();images.append(im);signatures.append('')
  texture=Texture2DArray.new();texture.create_from_images(images)
 for i in count:
  var r=i%11;var cfg=Regions.effective_region(settings,Regions.REGIONS[r],'left' if i<11 else 'right')
  if float(cfg.density)<=.001:continue
  var sig=signature(cfg);desired[i]=sig
  if signatures[i]==sig:pending.erase(i);continue
  if sig==signature(Regions.defaults(Regions.REGIONS[r])) and ResourceLoader.exists('res://character_lab/assets/grooming/body_fields/'+Regions.REGIONS[r]+'.png'):
   images[i]=load('res://character_lab/assets/grooming/body_fields/'+Regions.REGIONS[r]+'.png').get_image();images[i].generate_mipmaps();texture.update_layer(images[i],i);signatures[i]=sig
  elif interactive:
   if worker_region!=i or worker_signature!=sig or worker==null:pending[i]=cfg.duplicate(true)
  else:images[i]=generate(cfg,r);texture.update_layer(images[i],i);signatures[i]=sig;generation_count+=1
 if interactive:poll()
static func generate(cfg:Dictionary,region:int)->Image:
 var im=Image.create(SIZE,SIZE,false,Image.FORMAT_RGBA8)
 var rng=RandomNumberGenerator.new();rng.seed=19471+region*167
 # Independent follicles across the entire periodic tile; no cluster centers.
 for hair in int(clampf(1100./sqrt(maxf(1.,float(cfg.length_mm)/10.)),550.,1250.)):
  var root=Vector2(rng.randf()*SIZE,rng.randf()*SIZE)
  var length_=float(cfg.length_mm)*.001/TILE*SIZE*rng.randf_range(.55,1.25)
  var bend=rng.randf_range(-.55,.55)*float(cfg.curl)*length_
  var slope=rng.randf_range(-.20,.20)
  var width=float(cfg.thickness)*rng.randf_range(.35,.55)
  var seed_=rng.randf_range(.005,.995);var shade=rng.randf_range(.6,1.15)
  var steps=maxi(4,int(length_*1.4))
  for j in steps:
   var t=float(j)/float(steps-1);var p=root+Vector2(slope*length_*t+bend*sin(t*PI),length_*t)
   var radius=width*(1.-.70*t)
   for yy in range(int(floor(p.y))-1,int(floor(p.y))+3):
    for xx in range(int(floor(p.x))-1,int(floor(p.x))+3):
     var alpha=clampf(radius+.65-Vector2(xx+.5,yy+.5).distance_to(p),0.,1.)*.88
     if alpha<=.001:continue
     var x=posmod(xx,SIZE);var y=posmod(yy,SIZE);var old=im.get_pixel(x,y)
     if alpha>old.a:im.set_pixel(x,y,Color(seed_*alpha,minf(shade,1.)*alpha,0,alpha))
 im.generate_mipmaps();return im
static func apply(mat:ShaderMaterial,settings:Dictionary)->void:
 var active=Regions.any_enabled(settings);mat.set_shader_parameter('body_hair_enabled',active)
 if not active:return
 ensure(settings);mat.set_shader_parameter('body_hair_masks',texture)
 var density=PackedFloat32Array();var colors=PackedVector3Array();var angles=PackedFloat32Array();var distribution=PackedFloat32Array();var fades=PackedFloat32Array()
 for side in ['left','right']:
  for region in Regions.REGIONS:
   var cfg=Regions.effective_region(settings,region,side)
   density.append(float(cfg.density));var c=Color(str(cfg.color));colors.append(Vector3(c.r,c.g,c.b));angles.append(deg_to_rad(float(cfg.direction)));distribution.append(float(cfg.distribution));fades.append(float(cfg.get('fade',.5)))
 mat.set_shader_parameter('body_hair_separate_tiles',images.size()>11)
 mat.set_shader_parameter('body_hair_density',density);mat.set_shader_parameter('body_hair_colors',colors);mat.set_shader_parameter('body_hair_angles',angles);mat.set_shader_parameter('body_hair_distribution',distribution);mat.set_shader_parameter('body_hair_fade',fades)
static func region_id(p:Vector3)->int:
 var x=absf(p.x)
 if p.y>1.435:return -1
 if x>.44 and p.y>.85:return 7 if p.z<.035 else -1
 if x>.32 and p.y>.9:return 6
 if x>.215 and p.y>1.10:return 5
 if x>.14 and p.y>1.32:return 4
 if p.y<.14:return 10 if p.y>.055 else -1
 if p.y<.48:return 9
 if p.y<.81:return 8
 if p.y<1.04:return -1
 if p.z<0.:return 2 if p.y>1.18 else 3
 return 0 if p.y>1.18 else 1
static func coordinates(p:Vector3,r:int,angle:float)->Vector2:
 var uv=Vector2(p.x,-p.y)
 if (r>=4 and r<=6) or r==8 or r==9:
  var start=Vector3(.174,1.335,.021);var finish=Vector3(.334,1.154,.022);var radius=.045
  if r==6:start=Vector3(.334,1.154,.022);finish=Vector3(.456,1.031,.184)
  elif r==8:start=Vector3(.103,.877,.007);finish=Vector3(.144,.478,.039);radius=.07
  elif r==9:start=Vector3(.144,.478,.039);finish=Vector3(.181,.070,.024);radius=.055
  var axis=(finish-start).normalized();var q=Vector3(absf(p.x),p.y,p.z)-start;var along=q.dot(axis);var radial=q-axis*along
  var forward=(Vector3.BACK-axis*axis.z).normalized();var wide=axis.cross(forward).normalized()
  uv=Vector2(atan2(radial.dot(forward),radial.dot(wide))*radius,along)
 elif r==7:uv=Vector2(p.y,absf(p.x))
 elif r==10:uv=Vector2(p.x,p.z)
 if r==0:uv.y+=.55*absf(p.x)
 return uv.rotated(angle)/TILE
static func bake_settings(settings:Dictionary)->Array:
 finish_pending()
 var was_interactive=interactive;interactive=false;ensure(settings);interactive=was_interactive;var out=[]
 bake_images.clear()
 for image in images:
  var filtered=image.duplicate();filtered.clear_mipmaps();filtered.resize(256,256,Image.INTERPOLATE_LANCZOS);bake_images.append(filtered)
 for side in ['left','right']:
  for region in Regions.REGIONS:
   var cfg=Regions.effective_region(settings,region,side)
   cfg.color_value=Color(str(cfg.color));cfg.angle=deg_to_rad(float(cfg.direction));out.append(cfg)
 return out
static func sample_region(c:Color,p:Vector3,settings:Array,r:int)->Color:
 if r<0:return c
 var slot=r+(11 if p.x<0. else 0);var cfg=settings[slot];var density=edge_density(p,r,settings)
 if density<.001:return c
 var size_=256
 var uv=coordinates(p,r,float(cfg.angle))*size_-Vector2(.5,.5)
 var ix=int(floor(uv.x));var iy=int(floor(uv.y));var fx=uv.x-floor(uv.x);var fy=uv.y-floor(uv.y);var im=bake_images[slot if bake_images.size()>11 else r]
 var a=im.get_pixel(posmod(ix,size_),posmod(iy,size_)).lerp(im.get_pixel(posmod(ix+1,size_),posmod(iy,size_)),fx)
 var b=im.get_pixel(posmod(ix,size_),posmod(iy+1,size_)).lerp(im.get_pixel(posmod(ix+1,size_),posmod(iy+1,size_)),fx)
 var sample_=a.lerp(b,fy);var seed_=sample_.r/maxf(sample_.a,.001)
 var field=.5+.5*sin(p.y*23.+p.x*17.)*sin(p.z*19.-p.y*11.)
 density*=1.-float(cfg.distribution)*(1.-field)*.65
 var coverage=sample_.a*smoothstep(seed_-.025,seed_+.025,density)
 var col:Color=cfg.color_value;col*=sample_.g/maxf(sample_.a,.001)
 return c.lerp(col,coverage)
static func position_at(pixels:PackedFloat32Array,x:int,y:int)->Vector3:
 var uv=Vector2((x+.5)/4.-.5,(y+.5)/4.-.5)
 var ix=int(floor(uv.x));var iy=int(floor(uv.y));var fx=uv.x-floor(uv.x);var fy=uv.y-floor(uv.y)
 var points=[]
 for dy in 2:
  for dx in 2:
   var i=(clampi(iy+dy,0,511)*512+clampi(ix+dx,0,511))*3
   points.append(Vector3(pixels[i],pixels[i+1],pixels[i+2]))
 return points[0].lerp(points[1],fx).lerp(points[2].lerp(points[3],fx),fy)

static func blend(c:Color,p:Vector3,settings:Array)->Color:
 var out=c
 for r in 11:
  if float(settings[r+(11 if p.x<0. else 0)].density)>.001 and Fade.weight(p,r,float(settings[r+(11 if p.x<0. else 0)].get('fade',.5)))>.001:out=sample_region(out,p,settings,r)
 return out
static func edge_density(p:Vector3,r:int,settings:Array)->float:
 var cfg=settings[r+(11 if p.x<0. else 0)]
 return float(cfg.density)*Fade.weight(p,r,float(cfg.get('fade',.5)))
