extends RefCounted
## Coordinated expression recipes over authored facial action targets, not new meshes.
const NAMES=['Neutral','Slight smile','Smile','Frown','Anger','Surprise','Fear','Sadness','Squint','Blink']
static func controls()->Array:
 return [
 {'id':'face_pose.preset','label':'Expression','group':'Animation','type':'enum','options':NAMES,'default':'Neutral','hidden':true},
 {'id':'face_pose.intensity','label':'Expression intensity','group':'Animation','type':'float','min':0.,'max':1.,'step':.01,'default':1.,'hidden':true}]
static func weights(preset:String,intensity:float=1.)->Dictionary:
 var shared={};var single={}
 match preset:
  'Slight smile':shared={'mouthSmile':.30,'cheekSquint':.12,'eyeSquint':.04,'mouthDimple':.04}
  'Smile':shared={'mouthSmile':.75,'cheekSquint':.40,'eyeSquint':.12,'mouthUpperUp':.30};single={'jawOpen':.25}
  'Frown':shared={'mouthFrown':.65,'browDown':.35,'mouthPress':.25}
  'Anger':shared={'browDown':1.,'eyeSquint':.55,'cheekSquint':.15,'noseSneer':.32,'mouthPress':.65,'mouthFrown':.22,'mouthLowerDown':.08}
  'Surprise':shared={'browOuterUp':.7,'eyeWide':.65};single={'browInnerUp':.7,'jawOpen':.55,'mouthFunnel':.10}
  'Fear':shared={'browOuterUp':.35,'eyeWide':.65,'mouthStretch':.4,'mouthLowerDown':.08};single={'browInnerUp':.60,'jawOpen':.18}
  'Sadness':shared={'mouthFrown':.5,'eyeSquint':.14,'browDown':.12};single={'browInnerUp':.70,'mouthShrugLower':.12}
  'Squint':shared={'eyeSquint':.65,'cheekSquint':.25}
  'Blink':shared={'eyeBlink':1.}
 var out={};var gain=clampf(intensity,0.,1.)
 for key in shared:
  out[key+'Left']=shared[key]*gain;out[key+'Right']=shared[key]*gain
 for key in single:out[key]=single[key]*gain
 return out
