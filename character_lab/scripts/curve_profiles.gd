extends RefCounted
const VERSION=1
const SPECS={
 "arms":{"title":"Arms","knots":[0.0,0.30,0.505,0.68,1.0],"labels":["Shoulder","Upper arm","Elbow","Forearm","Wrist"]},
 "legs":{"title":"Legs","knots":[0.0,0.25,0.50,0.67,1.0],"labels":["Hip","Thigh","Knee","Calf","Ankle"]},
 "torso":{"title":"Torso","knots":[0.0,0.283,0.455,0.626,0.808,1.0],"labels":["Hips","Waist","Abs","Ribs/lats","Chest","Traps"]},
 "neck":{"title":"Neck","knots":[0.0,0.226,0.516,0.806,1.0],"labels":["Base","Lower","Middle","Upper","Top"]}}
static func defaults()->Dictionary:
 var out={}
 for key in SPECS:
  out[key]={}
  for channel in ["width","front","back","tissue"]:
   var values=[]
   for i in SPECS[key].knots.size():values.append(0.0)
   out[key][channel]=values
 return out
static func validate(raw)->Dictionary:
 if not raw is Dictionary:return {"ok":false,"error":"Invalid body curve data."}
 var out=defaults()
 for profile in SPECS:
  var p=raw.get(profile,{})
  if not p is Dictionary:return {"ok":false,"error":"Invalid curve profile: "+profile}
  for channel in out[profile]:
   var values=p.get(channel,out[profile][channel])
   if not values is Array or values.size()!=out[profile][channel].size():return {"ok":false,"error":"Invalid curve landmark count: "+profile+"/"+channel}
   for i in values.size():
    if not (values[i] is int or values[i] is float) or not is_finite(float(values[i])):return {"ok":false,"error":"Invalid curve point."}
    out[profile][channel][i]=clampf(float(values[i]),0.0 if channel=="tissue" else -0.75,1.0 if channel=="tissue" else 3.0)
 return {"ok":true,"curves":out}
static func sample(points:Array,knots:Array,t:float)->float:
 for i in range(knots.size()-1):
  if t<=float(knots[i+1]):
   var u=clampf((t-float(knots[i]))/(float(knots[i+1])-float(knots[i])),0.0,1.0)
   return lerpf(float(points[i]),float(points[i+1]),u*u*(3.0-2.0*u))
 return float(points[-1])
static func migrate_legacy(config:Dictionary)->void:
 if not config.has("curves"):config.curves=defaults()
 var m:Dictionary=config.get("morphs",{})
 var soft=float(m.get("body_heavy",0.0))*0.9-float(m.get("body_slim",0.0))*0.35
 var muscle=float(m.get("body_muscular",0.0))
 if soft!=0.0 or muscle!=0.0:
  for profile in ["arms","legs","torso"]:
   for i in range(1,config.curves[profile].width.size()-1):
    for channel in ["width","front","back"]:config.curves[profile][channel][i]=clampf(soft+muscle*0.45,-0.75,3.0)
    config.curves[profile].tissue[i]=clampf(muscle,0.0,1.0)
 for key in ["body_heavy","body_slim","body_muscular"]:m.erase(key)
 # Explicit mapping for old local fields. Unknown old authored targets remain internal.
 var mapping={"deltoid":["arms",0,"width"],"biceps":["arms",1,"front"],"triceps":["arms",1,"back"],"forearm":["arms",3,"width"],"quadriceps":["legs",1,"front"],"hamstrings":["legs",1,"back"],"calf":["legs",3,"back"],"shin":["legs",3,"front"],"pectoral":["torso",4,"front"],"trapezius":["torso",5,"back"],"latissimus":["torso",3,"width"],"midback":["torso",3,"back"],"lowerback":["torso",1,"back"],"oblique":["torso",1,"width"],"hip":["torso",0,"width"],"glute":["torso",0,"back"],"breast":["torso",4,"front"],"belly":["torso",2,"front"],"neck":["neck",2,"width"]}
 for region in mapping:
  var dest=mapping[region]
  for kind in ["fullness","muscle"]:
   var total=0.0;var n=0
   for key in ["l-"+region+"-"+kind,"r-"+region+"-"+kind,region+"-"+kind]:
    if m.has(key):total+=float(m[key]);n+=1;m.erase(key)
   if n>0 and total!=0.0:
    config.curves[dest[0]][dest[2]][dest[1]]=clampf(total/n*(0.3 if kind=="muscle" else 0.6),-0.75,3.0)
    if kind=="muscle":config.curves[dest[0]].tissue[dest[1]]=clampf(total/n,0,1)
 config.morphs=m
