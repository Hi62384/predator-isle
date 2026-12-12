extends RefCounted
## Repeating-profile exterior artwork only. No projectile feeding, trigger physics or functional mechanics.
const G=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd')
const B=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ArcheryFamilyProfiles.gd')
const C=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/CompoundArcheryProfiles.gd')
const A=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ArcheryAttachments.gd')
const M=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd')
static func supports(id:String)->bool:return id in ['traditional_repeating_backend','compound_repeating_backend']
static func p(c:Dictionary,k:String,d:float)->float:return B.p(c,k,d)
static func part(r:Node3D,c:Dictionary,mesh:Mesh,label:String,key:String,fallback:String)->MeshInstance3D:
 var n=B.part(r,mesh,label,c,key,fallback);n.set_meta('component_id',key);return n
static func feed_scale(length:float,compound:bool)->float:return length/.82*(.8 if compound else 1.0)
static func feed_origin(c:Dictionary,length:float,compound:bool)->float:
 var string_z=length*.83-.191 if compound else length*.84-p(c,'limb_curvature',.09)
 return minf(length*.30,string_z-.030-.285*feed_scale(length,compound))
static func generate(bp:Dictionary,c:Dictionary)->Node3D:
 var id=str(bp.get('id',''));var compound=id=='compound_repeating_backend'
 if not supports(id) or str(c.get('profile_id',''))!='repeating':return null
 var required=['release_exterior']+(['cam_hunting'] if compound else [])
 for name in required:
  if not ResourceLoader.exists('res://studio_sources/PredatorIsleItemGenerator/assets/modules/archery/'+name+'.tscn') or not load('res://studio_sources/PredatorIsleItemGenerator/assets/modules/archery/'+name+'.tscn') is PackedScene:return null
 var cradle='compound_cradle' if compound else 'traditional_cradle'
 if not ResourceLoader.exists('res://studio_sources/PredatorIsleItemGenerator/assets/modules/repeating_archery/'+cradle+'.tscn') or not load('res://studio_sources/PredatorIsleItemGenerator/assets/modules/repeating_archery/'+cradle+'.tscn') is PackedScene or not A.modules_available(c):return null
 var r=Node3D.new();r.name='RepeatingCompoundCrossbow' if compound else 'RepeatingTraditionalCrossbow';r.set_meta('external_game_prop_only',true);r.set_meta('complete',true);r.set_meta('profile_id','repeating');r.set_meta('feed_simulation',false)
 var base=c.duplicate(true);base.attachments={};base.optional_components={'foregrip':false,'stock_padding':false,'lever_reload':false,'crank_reload':false}
 if compound:C.crossbow(r,base,'hunting')
 else:B.crossbow(r,base)
 # Retain only proven limb/cam/string assemblies; the repeating body is NOT the ordinary stock with a box attached.
 for child in r.get_children():
  var label=str(child.name);var keep=label.begins_with('SplitProd') or label.begins_with('AuthoredCam') or label.begins_with('CamAxle') or label in ['String','Cable','LimbBridge','ReleaseAssembly'] if compound else label in ['FlatTaperedLimbBody','SeatedLimbMount','RestingBowString'] or label.begins_with('MountPin') or label.begins_with('LimbCordBinding')
  if not keep:r.remove_child(child);child.free()
 var contacts=[]
 for contact in r.get_meta('intended_contacts',[]):
  if r.has_node(str(contact.target_path)):contacts.append(contact)
 r.set_meta('intended_contacts',contacts)
 body(r,c,compound,cradle)
 return r
static func body(r:Node3D,c:Dictionary,compound:bool,cradle:String)->void:
 var length=p(c,'length',.82);var top=.16 if compound else .15;var thick=p(c,'chassis_width',.058) if compound else p(c,'thickness',.060);var key='chassis' if compound else 'body';var material=B.mid(c,key,'hard_polymer' if compound else 'hardwood');var seed_value=int(c.get('seed',731));var variation=sin(seed_value*.17);var drop=p(c,'stock_drop',.027);var rows=[];var steps=32 if int(c.get('lod',1))>0 else 20
 for j in range(steps+1):
  var t=float(j)/steps;var shoulder=smoothstep(.25,.40,t)*(1-smoothstep(.72,.88,t));var rear=1-smoothstep(.06,.25,t)
  var rx=thick*(.40+.22*shoulder+.06*rear);var ry=thick*(.32+.10*shoulder+.12*rear)
  if material=='bamboo':rx=thick*(.43+.13*shoulder);ry=thick*.43
  elif material in ['aluminum_alloy','titanium_alloy']:rx*=.90;ry*=.90
  rx*=1+.07*variation*sin(t*PI);rows.append(Vector3(t*length,rx,ry))
 var mesh=B.reverse_faces(B.warp_mesh(G.loft(rows,20,0,0,0,2.2 if material=='bamboo' else 3.6 if compound else 3.0),func(v:Vector3)->Vector3:
  var t=v.y/length;return Vector3(v.x,top-thick*.35-drop*(1-smoothstep(.08,.28,t))+v.z,v.y)))
 var stock=part(r,c,mesh,'RepeatingChassis' if compound else 'RepeatingTiller',key,'hard_polymer' if compound else 'hardwood')
 if material=='bamboo':
  for t in [.13,.29,.75,.93]:
   var rad=thick*.46;var center=Vector3(0,top-thick*.35-drop*(1-smoothstep(.08,.28,t)),length*t);var path=[]
   for j in range(33):var a=TAU*j/32;path.append(center+Vector3(cos(a)*rad,sin(a)*rad,0))
   part(r,c,G.tube(path,.0015,6),'BambooJoint'+str(t),key,'bamboo')
 # Dedicated wide receiver saddle: broad seated cheeks integrated with the stock, not a floating tall magazine.
 var scene=load('res://studio_sources/PredatorIsleItemGenerator/assets/modules/repeating_archery/'+cradle+'.tscn') as PackedScene;var receiver=scene.instantiate();receiver.name='IntegratedFeedCradle';r.add_child(receiver);receiver.position=Vector3(0,top-.012,feed_origin(c,length,compound));receiver.scale=Vector3(thick/.058,1,feed_scale(length,compound))
 for node in receiver.find_children('*','MeshInstance3D',true,false):
  var mk='feed_cradle';var fallback='aluminum_alloy' if compound else 'hardwood';var actual=str(node.get_meta('fixed_material',B.mid(c,mk,fallback)));node.material_override=M.make(actual,float(c.get('condition',1)),seed_value,float(c.get('quality',1)));node.set_meta('component_id',mk);node.set_meta('material_id',actual);node.mesh=B.metric_uv(node.mesh)
 var grip_z=length*.25;var grip_rows=[]
 for j in range(17):
  var t=float(j)/16;grip_rows.append(Vector3(t*.115,.018+.003*sin(t*PI),.022+.003*sin(t*PI)))
 var grip_mesh=B.warp_mesh(G.loft(grip_rows,16,0,0,0,2.7),func(v:Vector3)->Vector3:return Vector3(v.x,top-.13+v.y,grip_z+.18*v.y+v.z))
 part(r,c,grip_mesh,'ContouredRepeatingGrip','grip','natural_rubber' if compound else 'leather')
 if not compound:
  var release=C.module(r,c,'release_exterior','ReleaseAssembly','release_assembly','steel');release.position=Vector3(0,top-.006,length*.46)
 if B.enabled(c,'foregrip',true):
  var fore=part(r,c,G.rounded_box(Vector3(thick*.95,.031,length*.18),.007),'SeatedForegrip','foregrip','natural_rubber' if compound else 'hardwood');fore.position=Vector3(0,top-thick*.70-.010,length*.69)
 if B.enabled(c,'stock_padding',true):
  var pad=part(r,c,G.rounded_box(Vector3(thick*.98,thick*.95,.014),.006),'ButtPad','stock_padding','natural_rubber' if compound else 'leather');pad.position=Vector3(0,top-thick*.35-drop,-.004)
 if compound:
  var strut_path=B.rounded_path([Vector3(0,top-.040,length*.03),Vector3(0,top-.095,length*.08),Vector3(0,top-.095,length*.22),Vector3(0,top-.040,length*.30)],6)
  part(r,c,G.tube(strut_path,.013,10),'ConnectedRearStockWeb',key,'hard_polymer')
 else:
  # A traditional repeating tiller has an extended broad tail grip instead of a modern skeletal butt.
  var heel=part(r,c,G.rounded_box(Vector3(thick*.80,.018,length*.18),.006),'PalmHeel',key,'hardwood');heel.position=Vector3(0,top-thick*.68-drop*.75,length*.12)
 A.reload_component(r,c,Vector3(thick*.58,top-.025,length*.48))
 feed(r,c,compound,length,thick,top)
 var limb_names=[]
 for child in r.get_children():
  if str(child.name).begins_with('SplitProd') or str(child.name)=='FlatTaperedLimbBody':limb_names.append(str(child.name))
 r.set_meta('assemblies',{'stock':['RepeatingChassis' if compound else 'RepeatingTiller'],'feed_cradle':['IntegratedFeedCradle'],'grip':['ContouredRepeatingGrip'],'release':['ReleaseAssembly'],'limbs':limb_names})
 r.set_meta('sockets',[{'id':'repeating_feed_mount','position':[0,top+.020,feed_origin(c,length,compound)],'compatible':['bolt_magazine'],'visual_only':true}]);r.set_meta('seed_behavior','Controlled stock shoulder and section variation; no operating mechanics varied');r.set_meta('animation_note','Authored reload component includes an illustrative external motion only, not a functional cycle')
 var string_z=length*.83-.191 if compound else length*.84-p(c,'limb_curvature',.09)
 r.set_meta('static_string_cradle_clearance_m',string_z-feed_origin(c,length,compound)-.285*feed_scale(length,compound))
 B.contact(r,'cradle_to_stock',Vector3(0,top-.010,feed_origin(c,length,compound)+.10*feed_scale(length,compound)),'RepeatingChassis' if compound else 'RepeatingTiller',.025)
static func feed(r:Node3D,c:Dictionary,compound:bool,length:float,thick:float,top:float)->void:
 if not c.get('attachments',{}).get('bolt_magazine',false):return
 var settings=c.get('attachment_settings',{}).get('bolt_magazine',{});var capacity=int(settings.get('capacity',6));var scene=load('res://studio_sources/PredatorIsleItemGenerator/assets/modules/archery/bolt_feed_'+str(capacity)+'.tscn') as PackedScene
 if scene==null:return
 var group=Node3D.new();group.name='bolt_magazine';group.set_meta('attachment_id','bolt_magazine');group.set_meta('socket_id','repeating_feed_mount');group.set_meta('removable',true);group.set_meta('capacity',capacity);r.add_child(group)
 var module=scene.instantiate();module.name='AuthoredFeedExterior';group.add_child(module);module.position=Vector3(0,top+.020,feed_origin(c,length,compound));module.scale=Vector3(1,1,feed_scale(length,compound))
 for node in module.find_children('*','MeshInstance3D',true,false):
  var mat=str(node.get_meta('default_material','steel'))
  if str(node.name).begins_with('Magazine'):mat=B.mid(c,'feed_cradle','aluminum_alloy' if compound else 'hardwood')
  node.material_override=M.make(mat,float(c.get('condition',1)),int(c.get('seed',731)),float(c.get('quality',1)));node.set_meta('material_id',mat);node.set_meta('attachment_part',true)
 var housing_height=.018+capacity*.010
 for z in [.055,.215]:
  var band_material='steel' if compound else 'bronze';var world_z=module.position.z+z*module.scale.z
  var crown=A.part(group,c,G.rounded_box(Vector3(.057,.0035,.012),.001),'CoverRetainer'+str(z),band_material);crown.position=Vector3(0,module.position.y+housing_height+.005,world_z)
  for side in [-1,1]:
   var band=A.part(group,c,G.rounded_box(Vector3(.0035,housing_height+.009,.012),.001),'CaseBinding'+str(z)+str(side),band_material);band.position=Vector3(side*.0265,module.position.y+housing_height*.5,world_z)
 B.contact(r,'feed_floor_seat',Vector3(0,top+.0145,feed_origin(c,length,compound)+.135*feed_scale(length,compound)),'IntegratedFeedCradle/FloorSaddle',.005)
