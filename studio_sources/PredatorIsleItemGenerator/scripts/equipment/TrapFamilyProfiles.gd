extends RefCounted
## Static exterior game art only; no triggers, capture simulation or mechanism design.
const G=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd')
const S=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ShelterTransportProfiles.gd')
const A=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/MaterialToolConstruction.gd')
const M=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd')
static func supports(id:String)->bool:return id=='trap_profile_backend'
static func p(c:Dictionary,k:String,d:float)->float:return float(c.get('parameters',{}).get(k,d))
static func mid(c:Dictionary,k:String,d:String)->String:return M.canonical_id(str(c.get('materials',{}).get(k,d)))
static func part(r:Node3D,c:Dictionary,mesh:Mesh,label:String,key:String,fallback:String)->MeshInstance3D:return S.part(r,c,mesh,label,key,fallback)
static func tube(r:Node3D,c:Dictionary,path:Array,radius:float,label:String,key:String,fallback:String)->MeshInstance3D:
 return part(r,c,G.tube(path,radius,8 if int(c.get('lod',1))>0 else 5),label,key,fallback)
static func ring(center:Vector3,ry:float,rz:float,axis:int=0)->Array:
 var points=[]
 for j in range(33):
  var a=TAU*j/32;points.append(center+(Vector3(0,cos(a)*ry,sin(a)*rz) if axis==0 else Vector3(cos(a)*ry,0,sin(a)*rz)))
 return points
static func frame(r:Node3D,c:Dictionary,path:Array,radius:float,label:String)->void:
 var material=mid(c,'frame','bamboo');var frame_node=tube(r,c,path,radius,label,'frame','bamboo')
 if material=='bamboo':
  if path.size()>10:
   for j in range(1,path.size()-1,5):
    var normal=(path[j+1]-path[j-1]).normalized();tube(r,c,[path[j]-normal*.004,path[j]+normal*.004],radius*1.14,label+'Node'+str(j),'frame','bamboo')
  else:
   for segment in range(path.size()-1):
    var delta:Vector3=path[segment+1]-path[segment];var normal=delta.normalized();var count=maxi(1,int(delta.length()/.16))
    for j in range(1,count+1):
     var pt:Vector3=path[segment].lerp(path[segment+1],float(j)/(count+1));tube(r,c,[pt-normal*.004,pt+normal*.004],radius*1.14,label+'Node%d_%d'%[segment,j],'frame','bamboo')
 elif material in ['hardwood','softwood']:
  # Wooden construction uses broad squared framing, not metallic wire recoloring.
  frame_node.mesh=G.tube(path,radius,4)
static func strand(r:Node3D,c:Dictionary,path:Array,radius:float,label:String)->void:
 var material=mid(c,'enclosure','primitive_plant_cord')
 if material in ['canvas','cloth','plant_fiber']:
  part(r,c,A.band(path,radius*3.5,radius*.65),label,'enclosure','plant_fiber')
 else:tube(r,c,path,radius,label,'enclosure','primitive_plant_cord')
static func module(r:Node3D,c:Dictionary,id:String,position:Vector3,scale_value:Vector3)->bool:
 var scene=load('res://studio_sources/PredatorIsleItemGenerator/assets/modules/traps/'+id+'.tscn') as PackedScene
 if scene==null:return false
 var n=scene.instantiate();n.name='ClosureModule';r.add_child(n);n.position=position;n.scale=scale_value
 for child in n.find_children('*','MeshInstance3D',true,false):
  child.material_override=M.make(mid(c,'closure','hardwood'),float(c.get('condition',1)),int(c.get('seed',731)),float(c.get('quality',1)));child.set_meta('component_id','closure');child.set_meta('material_id',mid(c,'closure','hardwood'))
 return true
static func generate(bp:Dictionary,c:Dictionary)->Node3D:
 var profile=str(c.get('profile_id',''))
 if not supports(str(bp.get('id',''))) or profile not in ['fish','cage','net','alarm']:return null
 var asset=('round_opening_small' if int(p(c,'entrance_class',1))==0 else 'round_opening_large' if int(p(c,'entrance_class',1))==2 else 'round_opening') if profile in ['fish','net'] else 'framed_panel'
 if not ResourceLoader.exists('res://studio_sources/PredatorIsleItemGenerator/assets/modules/traps/'+asset+'.tscn'):return null
 var r=Node3D.new();r.name=profile.to_pascal_case()+'Exterior';r.set_meta('external_game_prop_only',true);r.set_meta('complete',true)
 var length=p(c,'length',.70);var width=p(c,'width',.38);var height=p(c,'height',.38);var spacing=p(c,'mesh_spacing',.035);var seed_value=int(c.get('seed',731));var variation=sin(seed_value*.731);var rr=.009
 if profile=='fish':
  var count=clampi(int(length/spacing),8,32);var longitudinal=clampi(int(PI*width/spacing),12,40)
  for i in range(5):
   var t=float(i)/4;var bulge=.78+.22*pow(sin(t*PI),.8+.25*variation);frame(r,c,ring(Vector3((t-.5)*length,height*.5,0),height*.5*bulge,width*.5*bulge),rr,'Hoop%d'%i)
  for i in range(longitudinal):
   var a=TAU*i/longitudinal;var path=[]
   for j in range(count+1):
    var t=float(j)/count;var bulge=.78+.22*pow(sin(t*PI),.8+.25*variation);var wave=.0015*sin(j*PI+i*PI+variation);path.append(Vector3((t-.5)*length,height*.5+cos(a)*(height*.5*bulge+wave),sin(a)*(width*.5*bulge+wave)))
   strand(r,c,path,.0027,'WovenLong%d'%i)
  for j in range(count+1):
   var t=float(j)/count;var bulge=.78+.22*pow(sin(t*PI),.8+.25*variation);strand(r,c,ring(Vector3((t-.5)*length,height*.5,0),height*.5*bulge+.002,width*.5*bulge+.002),.0024,'WovenCross%d'%j)
  module(r,c,asset,Vector3(-length*.5,height*.5,0),Vector3(.018,height*.78,width*.78))
  # Rear woven disk has radial ribs; entrance is deliberately an open exterior collar.
  for j in range(12):
   var a=TAU*j/12;tube(r,c,[Vector3(length*.5,height*.5,0),Vector3(length*.5,height*.5+cos(a)*height*.39,sin(a)*width*.39)],.003,'RearWeave%d'%j,'enclosure','plant_fiber')
 elif profile=='cage':
  var y0=.025;var y1=height
  for y in [y0,y1]:frame(r,c,[Vector3(-length*.5,y,-width*.5),Vector3(length*.5,y,-width*.5),Vector3(length*.5,y,width*.5),Vector3(-length*.5,y,width*.5),Vector3(-length*.5,y,-width*.5)],rr,'LowerFrame' if y==y0 else 'UpperFrame')
  for x in [-length*.5,length*.5]:
   for z in [-width*.5,width*.5]:frame(r,c,[Vector3(x,y0,z),Vector3(x,y1,z)],rr,'Corner'+str(x)+str(z))
  var nx=clampi(int(length/spacing)+int(abs(seed_value)%3)-1,6,28);var nz=clampi(int(width/spacing),4,18);var ny=clampi(int(height/spacing),4,18)
  for i in range(nx+1):
   var x=lerpf(-length*.5,length*.5,float(i)/nx)
   strand(r,c,[Vector3(x,y0,-width*.5),Vector3(x,y1,-width*.5),Vector3(x,y1,width*.5),Vector3(x,y0,width*.5)],.002,'CageLong%d'%i)
   strand(r,c,[Vector3(x,y0,-width*.5),Vector3(x,y0,width*.5)],.002,'Floor%d'%i)
  for j in range(ny+1):
   var y=lerpf(y0,y1,float(j)/ny);strand(r,c,[Vector3(-length*.5,y,-width*.5),Vector3(length*.5,y,-width*.5),Vector3(length*.5,y,width*.5),Vector3(-length*.5,y,width*.5)],.002,'CageCross%d'%j)
  for j in range(nz+1):
   var z=lerpf(-width*.5,width*.5,float(j)/nz);strand(r,c,[Vector3(length*.5,y0,z),Vector3(length*.5,y1,z)],.002,'Rear%d'%j)
   strand(r,c,[Vector3(-length*.5,y1,z),Vector3(length*.5,y1,z)],.002,'RoofGrid%d'%j)
   strand(r,c,[Vector3(-length*.5,y0,z),Vector3(length*.5,y0,z)],.002,'FloorCross%d'%j)
  module(r,c,asset,Vector3(-length*.5,height*.5,0),Vector3(.015,height,width))
 elif profile=='net':
  var steps=clampi(int(height/spacing),8,24);var strands=clampi(int(PI*width/spacing),12,36)
  frame(r,c,ring(Vector3(0,height,0),length*.5,width*.5,1),rr,'UpperHoop')
  for i in range(strands):
   var a=TAU*i/strands;var path=[]
   for j in range(steps+1):
    var t=float(j)/steps;var radius=.12+.88*sin(t*PI*.5);path.append(Vector3(cos(a)*length*.5*radius+.035*length*variation*(1-t),height*t,sin(a)*width*.5*radius))
   strand(r,c,path,.0028,'NetDrop%d'%i)
  for j in range(steps+1):
   var t=float(j)/steps;var radius=.12+.88*sin(t*PI*.5);strand(r,c,ring(Vector3(.035*length*variation*(1-t),height*t,0),length*.5*radius,width*.5*radius,1),.0025,'NetRing%d'%j)
  var closure=part(r,c,G.loft([Vector3(-.006,length*.06,width*.06),Vector3(.006,length*.06,width*.06)],16),'GatheredBase','enclosure','primitive_plant_cord');closure.position.x=.035*length*variation
  module(r,c,asset,Vector3(0,height,0),Vector3(.016,length,width));r.get_node('ClosureModule').rotation.z=PI*.5
 else:
  var body=part(r,c,G.rounded_box(Vector3(width*.70,height*.80,length*.38),.018),'AlarmHousing','frame','hard_polymer');body.position.y=height*.50
  module(r,c,asset,Vector3(-width*.35,height*.50,0),Vector3(.012,height*.70,length*.34))
  for x in [-width*.25,width*.25]:
   var foot=part(r,c,G.rounded_box(Vector3(.026,height*.12,length*.54),.004),'Support'+str(x),'supports','steel');foot.position=Vector3(x,height*.06,0)
  var roof=part(r,c,G.rounded_box(Vector3(width*.86,.025,length*.52),.009),'RainHood','frame','hard_polymer');roof.position.y=height*.92;roof.scale.x=1+.08*variation
  for j in range(5):
   var slot=part(r,c,G.rounded_box(Vector3(.005,.008,length*.22),.002),'SoundGrille%d'%j,'supports','steel');slot.position=Vector3(width*.353,height*(.43+j*.055),0)
  var panel=part(r,c,G.rounded_box(Vector3(width*.48,height*.37,.008),.008),'RecessedSpeakerBezel','supports','steel');panel.position=Vector3(0,height*.58,length*.195)
  for j in range(7):
   var grille=part(r,c,G.rounded_box(Vector3(width*.36,.004,.004),.001),'SpeakerLouvre%d'%j,'frame','hard_polymer');grille.position=Vector3(0,height*(.46+.035*j),length*.218)
  for x in [-width*.27,width*.27]:
   for y in [height*.25,height*.78]:
    var screw=part(r,c,G.loft([Vector3(-.002,.004,.004),Vector3(.002,.004,.004)],12),'CasingFastener'+str(x)+str(y),'supports','steel');screw.rotation.x=PI*.5;screw.position=Vector3(x,y,length*.194)
  var indicator=part(r,c,G.rounded_box(Vector3(.018,.008,.004),.002),'UnlitStatusWindow','closure','hard_polymer');indicator.position=Vector3(0,height*.28,length*.196)
  r.set_meta('alarm_note','Static weatherproof alarm exterior; no detection or trigger simulation')
 if profile in ['fish','cage']:
  for x in [-length*.32,length*.32]:
   var foot=part(r,c,G.rounded_box(Vector3(.025,.025,width*.78),.005),'SupportFoot'+str(x),'supports','hardwood');foot.position=Vector3(x,.0125,0)
 extras(r,c,length,width,height)
 if profile=='fish':S.contact(r,'authored_collar_to_hoop',Vector3(-length*.5,height*.89,0),'Hoop0',.012)
 if profile=='net':S.contact(r,'authored_collar_to_hoop',Vector3(length*.5,height,0),'UpperHoop',.012)
 if profile=='alarm':S.contact(r,'hood_to_housing',Vector3(0,height*.9,0),'AlarmHousing',.012)
 if profile=='cage':
  S.contact(r,'closure_to_lower_frame',Vector3(-length*.5,.025,0),'LowerFrame',.012)
  if c.get('attachments',{}).get('marker',false):S.contact(r,'marker_mount',Vector3(0,height,-width*.5),'UpperFrame',.012)
  if c.get('optional_components',{}).get('reinforcement',false):S.contact(r,'brace_lower_seat',Vector3(-length*.4,.025,width*.5),'LowerFrame',.012)
 if profile=='cage':r.set_meta('sockets',[{'id':'bait_holder_mount','position':[0,.026,0],'compatible':['bait_holder']},{'id':'marker_mount','position':[0,height,-width*.5],'compatible':['marker']},{'id':'alarm_mount','position':[0,height*.7,width*.5],'compatible':['alarm']}])
 r.set_meta('capacity_litres',length*width*height*650 if profile!='alarm' else 0);r.set_meta('capacity_basis','Approximate exterior envelope less framing; not a capture rating');r.set_meta('assemblies',{'frame':['Hoop0'] if profile=='fish' else ['LowerFrame'] if profile=='cage' else ['UpperHoop'] if profile=='net' else ['AlarmHousing'],'closure':['ClosureModule']});return r
static func extras(r:Node3D,c:Dictionary,length:float,width:float,height:float)->void:
 var optional=c.get('optional_components',{});var attachments=c.get('attachments',{})
 if optional.get('protective_cover',false):
  var points=[]
  for j in range(7):
   var row=[]
   for i in range(9):
    var u=float(i)/8;var v=float(j)/6;row.append(Vector3((u-.5)*length,height+.008-.005*sin(u*PI)*sin(v*PI),(v-.5)*width))
   points.append(row)
  part(r,c,S.sheet(points,.002),'ProtectiveCover','protective_cover','canvas')
 if optional.get('reinforcement',false):
  for sign_value in [-1,1]:tube(r,c,[Vector3(-length*.4,.025,sign_value*width*.5),Vector3(length*.4,height,sign_value*width*.5)],.005,'Brace'+str(sign_value),'reinforcement','steel')
 if optional.get('camouflage',false):
  for i in range(9):
   var x=lerpf(-length*.35,length*.35,float(i)/8);var path=[Vector3(x,height,0),Vector3(x+.015,height*.86,width*.22),Vector3(x-.010,height*.65,width*.35)];part(r,c,A.band(path,.025,.0015),'CamouflageStrip%d'%i,'camouflage','canvas')
 if attachments.get('bait_holder',false):
  var cup=part(r,c,G.pipe([Vector3(0,.027,0),Vector3(0,.027+height*.12,0)],minf(width,length)*.10,.003,20),'RemovableHolder','bait_holder','steel')
  var base=part(r,c,G.loft([Vector3(.026-.002,width*.10,width*.10),Vector3(.026+.002,width*.10,width*.10)],20),'HolderBase','bait_holder','steel');base.scale.x=minf(width,length)/width
 if attachments.get('marker',false):
  tube(r,c,[Vector3(0,height,-width*.5),Vector3(0,height*1.3,-width*.5)],.004,'MarkerStem','supports','hardwood')
  var tag=part(r,c,G.rounded_box(Vector3(.065,.08,.004),.004),'MarkerTag','marker','canvas');tag.position=Vector3(.028,height*1.23,-width*.5)
 if attachments.get('alarm',false):
  var n=part(r,c,G.rounded_box(Vector3(.055,.075,.035),.008),'AttachedAlarmExterior','alarm','hard_polymer');n.position=Vector3(0,height*.7,width*.5)
  var bracket=part(r,c,G.rounded_box(Vector3(.070,.09,.008),.003),'AlarmMount','supports','steel');bracket.position=Vector3(0,height*.7,width*.5-.018)
