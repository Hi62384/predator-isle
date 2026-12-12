extends RefCounted
## Single visual arrow/bolt assets with distinct component geometry, no ballistics.
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
const B=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ArcheryFamilyProfiles.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
static func supports(id:String)->bool:return id in ["arrows","crossbow_bolts"]
static func generate(bp:Dictionary,c:Dictionary)->Node3D:
 if not supports(str(bp.get("id",""))) or str(c.get("profile_id","")) not in ["arrow","bolt"]:return null
 var sides=8+int(c.get("lod",1))*4
 var root=Node3D.new();root.name="Arrow" if c.profile_id=="arrow" else "Bolt";root.set_meta("complete",true);root.set_meta("external_game_prop_only",true)
 var length=B.p(c,"length",.70);var radius=B.p(c,"diameter",.008)*.5;var taper=B.p(c,"shaft_taper",.07);var tip_length=minf(.08,length*.17);var shaft_length=length-tip_length
 var shaft_material=B.mid(c,"shaft","hardwood");var bamboo=shaft_material=="bamboo";var rows=[]
 for j in range(25):
  var t=float(j)/24;rows.append(Vector3(.012+t*(shaft_length-.012),radius*(1-taper*t),radius*(1-taper*t)))
 B.part(root,G.loft(rows,sides),"TaperedProjectileShaft",c,"shaft","hardwood")
 if bamboo:
  for t in [.28,.64]:B.part(root,G.loft([Vector3(shaft_length*t-.002,radius*1.02,radius*1.02),Vector3(shaft_length*t,radius*1.10,radius*1.10),Vector3(shaft_length*t+.003,radius*1.02,radius*1.02)],12),"CulmNode"+str(t),c,"shaft","bamboo")
 var style:String=str(c.get("parameters",{}).get("tip_shape","leaf"));var stone=M.material_family(B.mid(c,"tip","steel"))=="stone";var tip_rows=[]
 for j in range(17):
  var t=float(j)/16;var shape=pow(sin(t*PI),.72)
  if style=="bodkin":shape=(1-t)*.70+.04
  elif style=="broadhead":shape=pow(sin(t*PI),.43)
  var width=radius*(1.1 if style=="bodkin" else 2.6 if style=="broadhead" else 1.8)
  tip_rows.append(Vector3(shaft_length-.012+t*(tip_length+.012),maxf(.00025,width*shape),maxf(.00025,radius*.52*shape)))
 B.part(root,G.loft(tip_rows,4 if stone else 8,0,0,0,1.0),"ShapedProjectilePoint",c,"tip","steel")
 var size=B.p(c,"fletching_size",.065);var count=int(B.p(c,"fletching_count",3));var seed=int(c.get("seed",731));var curve=.05*sin(seed*.43)
 var outline=PackedVector2Array();var segments=8+int(c.get("lod",1))*4
 for j in range(segments+1):
  var t=float(j)/segments;outline.append(Vector2(radius+.001+size*.27*pow(sin(t*PI),.72)*(1+curve),.03+t*size))
 for j in range(segments,-1,-1):outline.append(Vector2(radius-.0003,.03+float(j)/segments*size))
 for k in range(count):
  var fin=B.part(root,G.profile(outline,.0008,.00015),"Fletching"+str(k),c,"fletching","hard_polymer");fin.rotation.y=TAU*k/count
 # Two nock cheeks leave a real open rear notch instead of a flat capped cylinder.
 B.part(root,G.loft([Vector3(.006,radius*1.1,radius*1.1),Vector3(.022,radius*1.02,radius*1.02)],12),"NockShoulder",c,"nock","bone")
 for side in [-1.0,1.0]:
  var cheek=B.part(root,G.rounded_box(Vector3(radius*.65,.012,radius*1.7),radius*.18),"NockCheek"+str(side),c,"nock","bone");cheek.position=Vector3(side*radius*.70,.004,0)
 if B.enabled(c,"shaft_reinforcement",false):B.part(root,G.loft([Vector3(shaft_length-.035,radius*1.05,radius*1.05),Vector3(shaft_length-.006,radius*1.05,radius*1.05)],12),"PointCollar",c,"shaft_reinforcement","bronze")
 if B.enabled(c,"wrapping",false):
  var cord=[]
  for j in range(65):
   var t=float(j)/64;var angle=TAU*8*t;cord.append(Vector3(cos(angle)*(radius+.0007),.024+t*.018,sin(angle)*(radius+.0007)))
  B.part(root,G.tube(cord,.0008,5),"FletchingBinding",c,"wrapping","sinew_cord")
 root.set_meta("sockets",[]);root.set_meta("assemblies",{"body":["TaperedProjectileShaft","ShapedProjectilePoint"],"shaft":["TaperedProjectileShaft"],"tip":["ShapedProjectilePoint"],"nock":["NockShoulder","NockCheek-1","NockCheek1"]})
 return root
