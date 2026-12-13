extends RefCounted
## Nonfunctional exterior game props. Authored modules are original visual assets.
const G=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd')
const M=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd')
const S=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ShelterTransportProfiles.gd')
const AX=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/MaterialToolConstruction.gd')
static var _torch_texture_cache:Dictionary={}
static func supports(id:String)->bool:return id in ['torch_profile_backend','fishing_profile_backend']
static func p(c:Dictionary,k:String,d:float)->float:return float(c.get('parameters',{}).get(k,d))
static func enabled(c:Dictionary,k:String,d:bool=false)->bool:return bool(c.get('optional_components',{}).get(k,d))
static func mid(c:Dictionary,k:String,d:String)->String:return M.canonical_id(str(c.get('materials',{}).get(k,d)))
static func part(r:Node3D,c:Dictionary,mesh:Mesh,label:String,key:String,fallback:String)->MeshInstance3D:return S.part(r,c,mesh,label,key,fallback)
static func module(r:Node3D,c:Dictionary,id:String,label:String,key:String,fallback:String)->Node3D:
 var scene=load('res://studio_sources/PredatorIsleItemGenerator/assets/modules/light_fishing/'+id+'.tscn') as PackedScene
 if scene==null:return null
 var n=scene.instantiate();n.name=label;r.add_child(n)
 for child in n.find_children('*','MeshInstance3D',true,false):
  var effective_key='head' if id.begins_with('torch_head') and child.name=='ContinuousFiberBundle' else key
  var material_id=mid(c,effective_key,fallback);child.material_override=M.make(material_id,float(c.get('condition',1)),int(c.get('seed',731)),float(c.get('quality',1)));child.set_meta('material_id',material_id);child.set_meta('component_id',effective_key);child.mesh=S.metric_mesh(child.mesh);child.set_meta('uv_units','metres')
 if id=='reel_exterior':
  for child in n.find_children('*','MeshInstance3D',true,false):
   var surface=child.material_override.duplicate() as StandardMaterial3D
   if child.name in ['RoundedHousing','HousingEndCover','ReelStem']:
    surface.albedo_color=Color(.10,.12,.125) if mid(c,'reel','aluminum_alloy')!='hard_polymer' else Color(.065,.072,.055);surface.roughness=.48 if mid(c,'reel','aluminum_alloy')!='hard_polymer' else .67;surface.metallic=.65 if mid(c,'reel','aluminum_alloy')!='hard_polymer' else 0.0
   elif child.name=='CrankKnob':
    surface.albedo_color=Color(.035,.038,.034);surface.roughness=.82;surface.metallic=0
   elif child.name=='WoundLinePack':
    surface.albedo_color=Color(.22,.25,.20);surface.roughness=.72;surface.metallic=0
   else:surface.roughness=maxf(surface.roughness,.38)
   surface=M.age_authored(surface,str(child.get_meta('material_id')),float(c.get('condition',1)),float(c.get('quality',1)),int(c.get('seed',731)))
   surface.set_meta('custom_surface',true);child.material_override=surface
 return n
static func generate(bp:Dictionary,c:Dictionary)->Node3D:
 var id=str(bp.get('id',''));var profile=str(c.get('profile_id',''))
 if not supports(id) or profile not in (['small','large','wall'] if id=='torch_profile_backend' else ['primitive','short','long','manufactured']):return null
 for asset in (['torch_head','torch_head_cordage'] if id=='torch_profile_backend' else ['line_guide','hook_exterior','reel_exterior']):
  if not ResourceLoader.exists('res://studio_sources/PredatorIsleItemGenerator/assets/modules/light_fishing/'+asset+'.tscn'):return null
 var r=Node3D.new();r.name=profile.to_pascal_case();r.set_meta('complete',true);r.set_meta('external_game_prop_only',true)
 if id=='torch_profile_backend':torch(r,c)
 else:fishing(r,c)
 return r
static func bamboo_nodes(r:Node3D,c:Dictionary,key:String,length:float,radius:float,offset:float,curve:float):
 var spacing=.18;var index=0
 while offset<length-.03:
  var x=curve*pow(offset/length,2);var rings=[Vector3(offset-.005,radius*.98,radius*.98),Vector3(offset-.002,radius*1.13,radius*1.13),Vector3(offset+.003,radius*1.13,radius*1.13),Vector3(offset+.006,radius*.98,radius*.98)]
  var node=part(r,c,G.loft(rings,16),'BambooNode%02d'%index,key,'bamboo');node.position.x=x;offset+=spacing;index+=1
static func torch(r:Node3D,c:Dictionary):
 var length=p(c,'length',.65);var diameter=p(c,'grip_diameter',.032);var head_height=p(c,'head_height',.16);var head_width=p(c,'head_width',.09);var shaft_top=length-head_height*.70;var material_id=mid(c,'handle','hardwood');var seed_value=int(c.get('seed',731));var curve=.010*sin(seed_value*.73) if material_id in ['hardwood','softwood','bone'] else 0.0
 var rings=[]
 for i in range(25):
  var t=float(i)/24;var radius=diameter*.5*(1+.10*sin(t*PI)-.10*t)
  if material_id=='bamboo':radius=diameter*.5*(1-.07*t)
  elif M.material_family(material_id)=='metals':radius=diameter*.46
  elif material_id=='bone':radius*=1+.17*exp(-pow((t-.13)*12,2))+.12*exp(-pow((t-.88)*12,2))
  rings.append(Vector3(shaft_top*t,radius,radius*(.91 if material_id=='hardwood' else 1)))
 if material_id=='stick':
  var branch:Dictionary=c.duplicate(true);branch.parameters.length=shaft_top;branch.parameters.thickness=diameter;branch.parameters.curvature=0.0
  var design:=AX.design(branch)
  AX.build_handle(r,branch,design)
  var handle:=r.get_node("Handle") as MeshInstance3D
  handle.name="ShapedTorchHandle";handle.set_meta("component_id","handle")
 else:part(r,c,G.loft(rings,16,curve,.012 if material_id=='hardwood' else 0,seed_value),'ShapedTorchHandle','handle','hardwood')
 if material_id=='bamboo':bamboo_nodes(r,c,'handle',shaft_top,diameter*.5,.11,0)
 var base=length-head_height;var head_id='torch_head_cordage' if M.material_family(mid(c,'covering','cloth'))=='cordage' else 'torch_head';var head=module(r,c,head_id,'AuthoredBoundHead','covering','cloth');head.position=Vector3(curve*.75,base,0);scale_module(head,Vector3(head_width,head_height,head_width));torch_textile_maps(head,c,head_width,head_height)
 var collar=part(r,c,G.pipe([Vector3(curve*.75,base+.004,0),Vector3(curve*.75,base+.029,0)],head_width*.535,.004,24),'HeadRetainingCollar','retainer','iron');collar.scale.z=.9
 S.contact(r,'shaft_entry_in_head',Vector3(curve*.75,base,0),'AuthoredBoundHead/ContinuousFiberBundle',.002)
 if enabled(c,'handguard'):
  var guard=part(r,c,G.loft([Vector3(base-.025,diameter*.55,diameter*.55),Vector3(base-.019,head_width*.48,head_width*.48),Vector3(base-.013,head_width*.48,head_width*.48)],24),'HeatGuard','handguard','iron');guard.position.x=curve*.75
 if enabled(c,'protective_cage'):
  for j in range(4):
   var angle=TAU*j/4;var path=[]
   for k in range(17):
    var t=float(k)/16;var rr=head_width*(lerpf(.49,.42,t)+.10*sin(t*PI));path.append(Vector3(curve*.75+cos(angle)*rr,lerpf(base+.02,length-.012,t),sin(angle)*rr))
   part(r,c,G.tube(path,.003,8),'CageRib%d'%j,'protective_cage','iron')
  part(r,c,G.pipe([Vector3(curve*.75,length-.016,0),Vector3(curve*.75,length-.009,0)],head_width*.42,.003,24),'CageCrown','protective_cage','iron')
 if str(c.profile_id)=='wall' or c.get('attachments',{}).get('wall_bracket',false):
  var bracket=part(r,c,G.rounded_box(Vector3(.065,.18,.012),.006),'WallPlate','retainer','iron');bracket.position=Vector3(0,length*.40,-.072)
  for y in [length*.31,length*.47]:part(r,c,G.tube([Vector3(0,y,-.071),Vector3(0,y,-diameter*.45)],.006,10),'BracketArm'+str(y),'retainer','iron')
  part(r,c,G.pipe([Vector3(0,length*.30,0),Vector3(0,length*.34,0)],diameter*.56,.004,20),'BracketLowerSocket','retainer','iron')
 if c.get('attachments',{}).get('carry_loop',false):
  var path=[]
  for j in range(33):
   var a=TAU*j/32;path.append(Vector3(sin(a)*diameter*.6,.045+cos(a)*.040,-diameter*.5))
  part(r,c,G.tube(path,.0025,6),'CarryLoop','carry_loop','braided_natural_rope')
 r.set_meta('assemblies',{'handle':['ShapedTorchHandle'],'head':['AuthoredBoundHead'],'retainer':['HeadRetainingCollar']});r.set_meta('light_state','unlit exterior prop; no burn simulation');r.set_meta('sockets',[{'id':'handle_base','position':[0,.045,-diameter*.5],'compatible':['carry_loop']},{'id':'shaft_mount','position':[0,length*.40,-.072],'compatible':['wall_bracket']}])
static func center(c:Dictionary,t:float,length:float)->Vector3:
 var material_id=mid(c,'rod','bamboo');var seed_value=int(c.get('seed',731));var organic=.012*sin(seed_value*.37) if material_id in ['hardwood','softwood','bamboo'] else .003*sin(seed_value*.37)
 return Vector3(length*(p(c,'display_flex',.035)*pow(t,3)+organic*sin(t*PI)*t),t*length,0)
static func fishing(r:Node3D,c:Dictionary):
 var length=p(c,'length',2.1);var diameter=p(c,'base_diameter',.018);var taper=p(c,'taper',.15);var material_id=mid(c,'rod','bamboo');var segments=[24,36,48][clampi(int(c.get('lod',1)),0,2)];var rings=[];var seed_value=int(c.get('seed',731))
 for j in range(segments+1):
  var t=float(j)/segments;var radius=diameter*.5*lerpf(1,taper,pow(t,.83));rings.append(Vector3(t*length,radius,radius))
 var mesh=G.loft(rings,12,0,.006 if material_id in ['hardwood','softwood'] else 0,seed_value)
 mesh=warp(mesh,func(v:Vector3)->Vector3:return v+Vector3(center(c,v.y/length,length).x,0,0))
 part(r,c,mesh,'TaperedRod','rod','bamboo')
 if material_id=='bamboo':
  var pos=.16
  while pos<length-.025:
   var rr=diameter*.5*lerpf(1,taper,pow(pos/length,.83));var node=part(r,c,G.loft([Vector3(pos-.004,rr,rr),Vector3(pos-.001,rr*1.15,rr*1.15),Vector3(pos+.003,rr*1.15,rr*1.15),Vector3(pos+.006,rr,rr)],12),'CulmNode'+str(pos),'rod','bamboo');node.mesh=warp(node.mesh,func(v:Vector3)->Vector3:return v+Vector3(center(c,v.y/length,length).x,0,0));pos+=.22
 var grip_length=p(c,'grip_length',.24);var grip_radius=maxf(diameter*.60,.013);part(r,c,G.loft([Vector3(.015,grip_radius*.80,grip_radius*.80),Vector3(.03,grip_radius,grip_radius),Vector3(grip_length-.02,grip_radius*.94,grip_radius*.94),Vector3(grip_length,grip_radius*.78,grip_radius*.78)],20),'ContouredGrip','grip','natural_rubber')
 var section_count=int(p(c,'section_count',2))
 for index in range(1,section_count):
  var t=float(index)/section_count;var rr=diameter*.5*lerpf(1,taper,pow(t,.83));var sleeve=part(r,c,G.pipe([center(c,t-.012/length,length),center(c,t+.015/length,length)],rr*1.13,.0008,16),'SectionCollar%d'%index,'guides','stainless_steel')
 var count=4 if str(c.profile_id)=='primitive' else 6;var line_path=[]
 for index in range(count):
  var t=lerpf(.22,.995,float(index)/float(count-1));var rr=diameter*.5*lerpf(1,taper,pow(t,.83));var guide_radius=lerpf(.013,.004,t);var position=center(c,t,length)+Vector3(0,0,rr+guide_radius*1.8)
  var guide=module(r,c,'line_guide','LineGuide%d'%index,'guides','stainless_steel');guide.rotation.x=PI*.5;scale_module(guide,Vector3.ONE*guide_radius);guide.position=position
  S.contact(r,'guide_foot%d'%index,center(c,t,length)+Vector3(0,0,rr),'TaperedRod',.002)
  line_path.append(position)
 var tip:Vector3=line_path[-1]
 for j in range(1,25):
  var t=float(j)/24;line_path.append(tip+Vector3(.11*t*t,.10*t*(1-t)-.28*t*t,.055*t*t))
 var line_radius=.00025 if str(c.profile_id) in ['primitive','long'] else .00015
 part(r,c,G.tube(line_path,line_radius,6),'VisibleSlackLine','line','synthetic_rope')
 var hook=module(r,c,'hook_exterior','HookExterior','guides','stainless_steel');hook.position=line_path[-1]+Vector3(0,-.010,0);scale_module(hook,Vector3.ONE*.020)
 if enabled(c,'reel'):
  var y=p(c,'reel_position',.15);var reel=module(r,c,'reel_exterior','ReelExterior','reel','aluminum_alloy');reel.rotation.x=-PI*.5;reel.position=Vector3(0,y,-.055-grip_radius)
  S.contact(r,'reel_stem_to_grip',Vector3(0,y+.031,-grip_radius),'ContouredGrip',.003)
  var feed=[];var start=Vector3(.020,y+.010,-.098-grip_radius);var finish:Vector3=line_path[0];var control=(start+finish)*.5+Vector3(.004,-.008,0)
  for j in range(17):
   var t=float(j)/16;feed.append(start*(1-t)*(1-t)+control*2*t*(1-t)+finish*t*t)
  part(r,c,G.tube(feed,line_radius,6),'ReelFeedLine','line','synthetic_rope')
 r.set_meta('assemblies',{'rod':['TaperedRod'],'grip':['ContouredGrip'],'line':['VisibleSlackLine'],'guides':['LineGuide0','HookExterior']});r.set_meta('display_flex_note','Static presentation curve, not simulated or load-rated flexibility')
static func warp(mesh:Mesh,fn:Callable)->ArrayMesh:
 var output=ArrayMesh.new()
 for surface in mesh.get_surface_count():
  var a=mesh.surface_get_arrays(surface);var vertices:PackedVector3Array=a[Mesh.ARRAY_VERTEX]
  for i in vertices.size():vertices[i]=fn.call(vertices[i])
  a[Mesh.ARRAY_VERTEX]=vertices;var temp=ArrayMesh.new();temp.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,a);var st=SurfaceTool.new();st.create_from(temp,0);st.generate_normals();st.generate_tangents();st.commit(output)
 return output

static func scale_module(node:Node3D,factor:Vector3):
 for child in node.find_children('*','MeshInstance3D',true,false):
  var output=ArrayMesh.new()
  for surface in child.mesh.get_surface_count():
   var a=child.mesh.surface_get_arrays(surface);var vertices:PackedVector3Array=a[Mesh.ARRAY_VERTEX]
   var normals:PackedVector3Array=a[Mesh.ARRAY_NORMAL]
   for i in vertices.size():
    vertices[i]*=factor
    normals[i]=(normals[i]/factor).normalized()
   a[Mesh.ARRAY_VERTEX]=vertices;a[Mesh.ARRAY_NORMAL]=normals;var temporary=ArrayMesh.new();temporary.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,a);var st=SurfaceTool.new();st.create_from(temporary,0);st.generate_tangents();st.commit(output)
  child.mesh=S.metric_mesh(output);child.position*=factor

static func torch_textile_maps(head:Node3D,c:Dictionary,width:float,height:float)->void:
 # Local UV atlas/material: never recolor all cloth assets in the catalog.
 for child in head.find_children('*','MeshInstance3D',true,false):
  var is_core=child.name=='ContinuousFiberBundle'
  var material_id=mid(c,'head' if is_core else 'covering','canvas' if is_core else 'cloth')
  if not is_core and M.material_family(material_id)=='cordage':continue
  var output=ArrayMesh.new()
  for surface in child.mesh.get_surface_count():
   var arrays=child.mesh.surface_get_arrays(surface);var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL];var ids:PackedInt32Array=arrays[Mesh.ARRAY_INDEX]
   var st=SurfaceTool.new();st.begin(Mesh.PRIMITIVE_TRIANGLES)
   for j in range(0,ids.size(),3):
    var coords=[]
    for k in range(3):
     var v=vertices[ids[j+k]];var n=normals[ids[j+k]]
     var uv=Vector2(atan2(v.z,v.x)/TAU+.5,v.y/height)
     if absf(n.y)>.75:uv=Vector2(v.x/(width*PI)+.5,v.z/(width*PI)+.5)
     coords.append(uv)
    if maxf(coords[0].x,maxf(coords[1].x,coords[2].x))-minf(coords[0].x,minf(coords[1].x,coords[2].x))>.5:
     for k in range(3):
      if coords[k].x<.5:coords[k].x+=1.0
    for k in range(3):st.set_uv(coords[k]);st.set_normal(normals[ids[j+k]]);st.add_vertex(vertices[ids[j+k]])
   st.generate_tangents();st.index();st.commit(output)
  child.mesh=output;child.set_meta('uv_units','torch_surface_atlas')
  var base=M.make(material_id,1,int(c.get('seed',731)),1).duplicate()
  for key in ['physical_tile_m','physical_tile_m_uv']:
   if base.has_meta(key):base.remove_meta(key)
  base.albedo_color=Color.WHITE;base.roughness=.94;base.metallic=0;base.metallic_specular=.18;base.uv1_scale=Vector3.ONE;base.normal_enabled=true;base.normal_scale=.40
  base.albedo_texture=torch_texture('core_albedo' if is_core else 'wrap_albedo');base.normal_texture=torch_texture('textile_normal');base.roughness_texture=torch_texture('textile_roughness')
  var aged=M.age_authored(base,material_id,float(c.get('condition',1)),float(c.get('quality',1)),int(c.get('seed',731)));aged.set_meta('custom_surface',true);aged.set_meta('surface_source','torch_local_coarse_fabric');child.material_override=aged
static func torch_texture(name:String)->Texture2D:
 if _torch_texture_cache.has(name):return _torch_texture_cache[name]
 var path='res://studio_sources/PredatorIsleItemGenerator/assets/textures/torch/'+name+'.png'
 var texture:Texture2D
 if ResourceLoader.exists(path):texture=load(path)
 else:
  var img=Image.load_from_file(path);img.generate_mipmaps();texture=ImageTexture.create_from_image(img)
 _torch_texture_cache[name]=texture;return texture
