extends RefCounted
## One shared soft-tissue envelope, distinct from contractile chest/back fields.
## Canonical semantic support keeps arms/legs and the rib/hip attachments intact.
static var support:Array=[]
static func smooth(a:float,b:float,x:float)->float:
 var t=clampf((x-a)/maxf(b-a,.000001),0.,1.)
 return t*t*t*(t*(t*6.-15.)+10.)
static func span(y:float,a:float,b:float,c:float,d:float)->float:
 return smooth(a,b,y)*(1.-smooth(c,d,y))
static func combined(a:float,b:float,c:float=0.)->float:
 # Independent deposits share cross-sectional area; three controls no longer
 # add three separate inflated radii over the same abdominal vertices.
 return sqrt(pow(maxf(a,0.),2.)+pow(maxf(b,0.),2.)+pow(maxf(c,0.),2.))+minf(a,0.)+minf(b,0.)+minf(c,0.)
static func initialize(rest:PackedVector3Array)->void:
 if not support.is_empty():return
 var masks=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/proportion_masks.json'))
 for i in mini(13380,rest.size()):
  var p=rest[i]
  if p.y<.80 or p.y>1.37 or absf(p.x)>.25:continue
  var semantic=(1.-smooth(.008,.22,float(masks.arm[i])))*(1.-smooth(.22,.72,float(masks.leg[i])))
  if semantic<.000001:continue
  var flank=absf(p.x)/maxf(.025,sqrt(p.x*p.x+p.z*p.z*1.4))
  support.append([i,semantic,flank,smooth(-.025,.055,p.z),1.-smooth(-.045,.015,p.z)])
static func apply(source:PackedVector3Array,rest:PackedVector3Array,core:Dictionary)->void:
 var waist=float(core.get('waist',0.));var abdomen=float(core.get('abdomen',0.));var belly=float(core.get('belly',0.));var fat=clampf(float(core.get('fat',0.)),0.,1.)
 if absf(waist)+absf(abdomen)+absf(belly)+fat<.000001:return
 initialize(rest)
 var waist_extent=clampf((float(core.get('waist_falloff',0.))+1.)/3.,0.,1.)
 var belly_extent=clampf((float(core.get('belly_falloff',0.))+1.)/3.,0.,1.)
 var height=clampf(float(core.get('belly_height',0.)),-1.,1.)
 var heaviness=clampf((maxf(waist,0.)/3.+maxf(abdomen,0.)/1.8+maxf(belly,0.)/1.8+fat)/4.,0.,1.)
 # Heavy tissue needs a longer attachment transition, even when its peak is
 # localized. Falloff still independently controls its broadness and plateau.
 var attachment=.025+.055*heaviness
 var belly_center=1.055+height*.070
 var belly_half=lerpf(.055,.205,belly_extent)+.025*heaviness
 for row in support:
  var i=int(row[0]);var p=rest[i];var semantic=float(row[1]);var flank=float(row[2]);var front=float(row[3]);var rear=float(row[4])
  var broad=span(p.y,.81,.955,1.16,1.36)
  var waist_shape=span(p.y,lerpf(.92,.80,waist_extent)-attachment,1.005-attachment*.3,1.105+attachment*.25,lerpf(1.22,1.37,waist_extent)+attachment*.2)
  var abdomen_shape=span(p.y,.84,.965,1.145,1.30)
  var belly_shape=span(p.y,belly_center-belly_half,belly_center-belly_half*.42,belly_center+belly_half*.28,belly_center+belly_half)
  # The lower pelvis is a soft attachment, not a hard crop of a translated ball.
  belly_shape*=smooth(.80,.93,p.y)
  var side_amount=combined(maxf(waist,0.)*.055*waist_shape,fat*.075*broad,maxf(belly,0.)*.022*belly_shape)
  var front_amount=combined(abdomen*.070*abdomen_shape,belly*.105*belly_shape,fat*.080*broad)
  var back_amount=combined(maxf(waist,0.)*.012*waist_shape,fat*.045*broad)
  var edge=smooth(.010,.040,absf(p.x))
  # Negative width contracts a cross-section monotonically. Subtracting a
  # fixed radius behind a narrow midline fade reversed vertex order and
  # produced posterior folds at the permitted minimum.
  if waist<0.:source[i].x*=exp(waist*.65*waist_shape*semantic)
  source[i].x+=signf(p.x)*side_amount*flank*edge*semantic
  source[i].z+=(front_amount*front-back_amount*rear)*semantic
  # Belly height positions its mass; lowering also drapes the anterior tissue,
  # once, rather than shifting the band then adding a second mass-scaled sag.
  var hanging=minf(height,0.)*.037*sqrt(maxf(belly,0.))*belly_shape*front*(1.-smooth(.105,.19,absf(p.x)))
  source[i].y+=hanging*semantic
