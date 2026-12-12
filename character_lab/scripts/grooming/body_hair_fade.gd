extends RefCounted
## Overlapping anatomical supports, shared by texture follicles and long-fiber roots.
static func band(value:float,low:float,high:float,feather:float)->float:
 return smoothstep(low-feather,low+feather,value)*(1.-smoothstep(high-feather,high+feather,value))
static func weight(p:Vector3,r:int,fade:float=.5)->float:
 var x=absf(p.x);var f=.008+.060*clampf(fade,0.,1.);var front=smoothstep(-.015,.045,p.z);var back=1.-smoothstep(-.045,.015,p.z)
 if r==0:
  var bottom=1.135+.085*smoothstep(.035,.18,x);var width=.19-.025*smoothstep(1.31,1.43,p.y)
  return band(p.y,bottom,1.395,f)*(1.-smoothstep(width-f,width+f,x))*front
 if r==1:return band(p.y,1.025,1.215,f)*(1.-smoothstep(.145-f,.175+f,x))*front
 if r==2:return band(p.y,1.16,1.425,f)*(1.-smoothstep(.19-f,.23+f,x))*back
 if r==3:return band(p.y,1.025,1.235,f)*(1.-smoothstep(.15-f,.20+f,x))*back
 if r==4:
  var radial=Vector3((x-.195)/.075,(p.y-1.32)/.095,(p.z-.015)/.11).length()
  return 1.-smoothstep(1.-f*5.,1.+f*5.,radial)
 if r==5 or r==6:
  var q=Vector3(x,p.y,p.z);var a=Vector3(.174,1.335,.021) if r==5 else Vector3(.334,1.154,.022)
  var b=Vector3(.334,1.154,.022) if r==5 else Vector3(.456,1.031,.184);var axis=b-a;var length_=axis.length();axis/=length_
  var t=(q-a).dot(axis)/length_;var radial=(q-a-axis*t*length_).length()
  var distance_gate=1.-smoothstep(.065 if r==6 else .080,.090 if r==6 else .115,radial)
  var support=band(t,.035,1.0,minf(.22,f/length_))*distance_gate*smoothstep(.14,.19,x)
  if r==6:support*=1.-smoothstep(.86,1.,t) # Never feather past the wrist into fingers/palm.
  return support
 if r==7 or r==10:return 0. # The five exposed regions do not authorize hands/feet coverage.
 if r==8:return band(p.y,.44,.865,f)*smoothstep(.025,.065,x)
 if r==9:return band(p.y,.115,.525,f)*smoothstep(.025,.065,x)
 return 0.
