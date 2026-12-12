extends RefCounted
const Fade=preload('res://character_lab/scripts/grooming/body_hair_fade.gd')
const SurfaceQuery=preload('res://character_lab/scripts/surface_query.gd')
## Canonical region membership and sparse individual long fibers; dense coverage is on skin.
const REGIONS=['chest','abdomen','upper_back','lower_back','shoulders','upper_arms','forearms','hands','thighs','lower_legs','feet']
static var _regions:Dictionary={}
static func defaults(region:String)->Dictionary:
 return {'density':0.,'length_mm':12. if region in ['chest','abdomen','upper_back','lower_back'] else (4. if region in ['hands','feet'] else 8.),'thickness':1.,'curl':.25,'direction':0.,'distribution':.25,'fade':.5,'color':'#39291b'}
static func controls()->Array[Dictionary]:
 var result:Array[Dictionary]=[]
 for region in REGIONS:
  var d=defaults(region)
  for row in [['density','Density',0.,1.,.01],['length_mm','Length (mm)',1.,30.,1.],['thickness','Fiber thickness',.5,2.,.25],['curl','Curl',0.,1.,.01],['direction','Comb direction (degrees)',-180.,180.,1.],['distribution','Patchiness',0.,1.,.01],['fade','Fade profile: tight → broad',0.,1.,.01]]:
   result.append({'id':'body_hair.regions.'+region+'.'+row[0],'label':row[1],'group':'Body Hair','type':'float','min':row[2],'max':row[3],'step':row[4],'default':d[row[0]],'hidden':true})
  result.append({'id':'body_hair.regions.'+region+'.color','label':'Region hair color','group':'Body Hair','type':'color','default':d.color,'hidden':true})
 return result
static func migrate(output:Dictionary,original:Dictionary)->void:
 if not output.has('body_hair'):output.body_hair={}
 if not output.body_hair.has('regions'):output.body_hair.regions={}
 for region in REGIONS:
  if not output.body_hair.regions.has(region):output.body_hair.regions[region]=defaults(region)
 if original.get('body_hair',{}).has('regions'):return
 var old=original.get('body_hair',{});var density=float(old.get('density',0.));var zones=old.get('zones',{})
 for region in REGIONS:
  var legacy='arms' if region in ['upper_arms','forearms','hands','shoulders'] else ('legs' if region in ['thighs','lower_legs','feet'] else ('back' if region in ['upper_back','lower_back'] else region))
  output.body_hair.regions[region].density=clampf(density*float(zones.get(legacy,1.)),0.,1.)
  output.body_hair.regions[region].color=original.get('hair',{}).get('color','#39291b')
static func normalized_settings(config:Dictionary)->Dictionary:
 var output={'body_hair':config.get('body_hair',{}).duplicate(true)}
 if not output.body_hair.has('regions'):migrate(output,config)
 var settings:Dictionary=output.body_hair;settings.sides={};settings.asymmetric=false
 for side in ['left','right']:
  settings.sides[side]={'regions':settings.regions.duplicate(true)}
  for key in config.get('side_overrides',{}):
   if not str(key).begins_with('body_hair.regions.'):continue
   var pair=config.side_overrides[key]
   if not pair.has(side):continue
   var parts=str(key).split('.')
   settings.sides[side].regions[parts[2]][parts[3]]=pair[side];settings.asymmetric=true
 return settings
static func effective_region(settings:Dictionary,region:String,side:String)->Dictionary:
 var cfg=defaults(region);cfg.merge(settings.get('regions',{}).get(region,{}),true)
 cfg.merge(settings.get('sides',{}).get(side,{}).get('regions',{}).get(region,{}),true)
 if region in ['hands','feet']:cfg.density=0. # Retain legacy values in saves, but do not render unsupported coverage.
 return cfg
static func any_enabled(settings:Dictionary)->bool:
 for region in REGIONS:
  for side in ['left','right']:
   if float(effective_region(settings,region,side).density)>.001:return true
 return false
static func classify(p:Vector3,n:Vector3)->String:
 var x=absf(p.x)
 if p.y>1.435:return ''
 if x>.44 and p.y>.85:return 'hands' if n.z<.3 else '' # Exclude palmar-facing surface.
 if x>.32 and p.y>.9:return 'forearms'
 if x>.215 and p.y>1.10:return 'upper_arms'
 if x>.14 and p.y>1.32:return 'shoulders'
 if p.y<.14:return 'feet' if n.y>0.1 and p.y>.04 else ''
 if p.y<.48:return 'lower_legs'
 if p.y<.81:return 'thighs'
 if p.y<1.04:return '' # Underwear-covered pelvis/buttocks.
 if p.z<0.:return 'upper_back' if p.y>1.18 else 'lower_back'
 return 'chest' if p.y>1.18 else 'abdomen'
static func _region_triangles(body:MeshInstance3D)->Dictionary:
 var mesh:ArrayMesh=body.get_meta('anatomy_base_mesh');var key=str(mesh.get_rid().get_id())
 if _regions.has(key):return _regions[key]
 var arrays=mesh.surface_get_arrays(0);var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL];var indices:PackedInt32Array=arrays[Mesh.ARRAY_INDEX];var result={}
 for region in REGIONS:result[region]={'triangles':[],'cdf':PackedFloat32Array(),'area':0.}
 for i in range(0,indices.size(),3):
  var ids=Vector3i(indices[i],indices[i+1],indices[i+2]);var p=(vertices[ids.x]+vertices[ids.y]+vertices[ids.z])/3.
  var area=(vertices[ids.y]-vertices[ids.x]).cross(vertices[ids.z]-vertices[ids.x]).length()*.5
  for r in REGIONS.size():
   if Fade.weight(p,r,1.)<=.001:continue
   var region=REGIONS[r];result[region].area+=area;result[region].triangles.append(ids);result[region].cdf.append(result[region].area)
 for region in REGIONS:result[region].canonical=vertices
 _regions[key]=result
 return result
static func replace_region(root:Node3D,body:MeshInstance3D,skeleton:Skeleton3D,settings:Dictionary,region:String,tier:int,seed_value:int)->Dictionary:
 var name_='BodyHair_'+region;var old=root.get_node_or_null(name_)
 if old:root.remove_child(old);old.free()
 var left_cfg=effective_region(settings,region,'left');var right_cfg=effective_region(settings,region,'right');var cfg=left_cfg
 var peak=maxf(float(left_cfg.density),float(right_cfg.density))
 if peak<=.001 or maxf(float(left_cfg.length_mm),float(right_cfg.length_mm))<14.:return {'region':region,'cards':0,'triangles':0}
 var data=_region_triangles(body)[region]
 if data.triangles.is_empty():return {'region':region,'cards':0,'triangles':0}
 var arr=body.mesh.surface_get_arrays(0);var vertices:PackedVector3Array=arr[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=arr[Mesh.ARRAY_NORMAL]
 var bvh=SurfaceQuery.for_mesh(body.mesh)
 var count=int(data.area*150.*[.35,.65,1.][clampi(tier,0,2)])
 var rng=RandomNumberGenerator.new();rng.seed=seed_value+REGIONS.find(region)*9173
 var colors=PackedColorArray();var vv=PackedVector3Array();var nn=PackedVector3Array();var uv=PackedVector2Array();var ii=PackedInt32Array();var bones=PackedInt32Array();var weights=PackedFloat32Array();var cards=0;var anchor_indices=PackedInt32Array();var anchor_weights=PackedFloat32Array()
 for card in count:
  rng.seed=seed_value+REGIONS.find(region)*9173+card*7907
  var index=data.cdf.bsearch(rng.randf()*float(data.area));index=mini(index,data.triangles.size()-1);var ids:Vector3i=data.triangles[index]
  var u=sqrt(rng.randf());var v=rng.randf();var bary=Vector3(1.-u,u*(1.-v),u*v)
  var p=vertices[ids.x]*bary.x+vertices[ids.y]*bary.y+vertices[ids.z]*bary.z;var n=(normals[ids.x]*bary.x+normals[ids.y]*bary.y+normals[ids.z]*bary.z).normalized()
  var canonical:Vector3=data.canonical[ids.x]*bary.x+data.canonical[ids.y]*bary.y+data.canonical[ids.z]*bary.z
  cfg=left_cfg if canonical.x>=0. else right_cfg
  if float(cfg.length_mm)<14. or rng.randf()>float(cfg.density):continue
  if rng.randf()>Fade.weight(canonical,REGIONS.find(region),float(cfg.get('fade',.5))):continue
  var patch=.5+.5*sin(canonical.y*23.+canonical.x*17.)*sin(canonical.z*19.-canonical.y*11.)
  if rng.randf()<float(cfg.distribution)*(1.-patch)*.65:continue
  var flow=Vector3(signf(p.x)*.55,-1,0) if region=='chest' else Vector3.DOWN
  var direction=flow-n*n.dot(flow)
  if direction.length_squared()<.01:direction=Vector3.BACK-n*n.dot(Vector3.BACK)
  direction=direction.normalized().rotated(n,deg_to_rad(float(cfg.direction)+rng.randf_range(-12.,12.)));var side=direction.cross(n).normalized()
  var length_=float(cfg.length_mm)*.001*rng.randf_range(.75,1.15);var width=.00032*float(cfg.thickness)
  var ww={}
  for j in 3:
   var vertex=ids[j]
   for k in 4:
    var bone=int(arr[Mesh.ARRAY_BONES][vertex*4+k]);ww[bone]=float(ww.get(bone,0.))+float(arr[Mesh.ARRAY_WEIGHTS][vertex*4+k])*bary[j]
  var keys=ww.keys();keys.sort_custom(func(a,b):return ww[a]>ww[b]);var total=0.
  for j in mini(4,keys.size()):total+=ww[keys[j]]
  var first=vv.size();var variant=0;var flip=false
  for j in 3:
   var t=j/2.;var center=p+n*(.00045+sin(t*PI)*length_*.12)+direction*(length_*t)+side*sin(t*PI)*length_*.25*float(cfg.curl)
   for sign_ in [-1.,1.]:
    var point=center+side*width*.5*sign_*(1.-.15*t)
    var hit=SurfaceQuery.project(bvh,point,n)
    if not hit.is_empty():point=hit.position+hit.normal*(.0006+sin(t*PI)*length_*.08)
    colors.append(Color(str(cfg.color)));vv.append(point);nn.append(n);uv.append(Vector2((variant+((1.-sign_)*.5 if flip else (sign_+1.)*.5)),t))
    # Retain the exact sampled root, independent of the projected fiber shape.
    anchor_indices.append_array(PackedInt32Array([ids.x,ids.y,ids.z]));anchor_weights.append_array(PackedFloat32Array([bary.x,bary.y,bary.z]))
    for k in 4:
     bones.append(int(keys[k]) if k<keys.size() else 0);weights.append(float(ww[keys[k]])/maxf(total,.0001) if k<keys.size() else 0.)
  for j in 2:
   var a=first+j*2;ii.append_array(PackedInt32Array([a,a+2,a+1,a+1,a+2,a+3]))
  cards+=1
 if cards==0:return {'region':region,'cards':0,'triangles':0}
 var arrays=[];arrays.resize(Mesh.ARRAY_MAX);arrays[Mesh.ARRAY_COLOR]=colors;arrays[Mesh.ARRAY_VERTEX]=vv;arrays[Mesh.ARRAY_NORMAL]=nn;arrays[Mesh.ARRAY_TEX_UV]=uv;arrays[Mesh.ARRAY_INDEX]=ii;arrays[Mesh.ARRAY_BONES]=bones;arrays[Mesh.ARRAY_WEIGHTS]=weights
 var mesh=ArrayMesh.new();mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays)
 var material=StandardMaterial3D.new();material.albedo_color=Color.WHITE;material.vertex_color_use_as_albedo=true;material.albedo_texture=load('res://character_lab/assets/grooming/body_single_fiber.png');material.transparency=BaseMaterial3D.TRANSPARENCY_ALPHA;material.alpha_scissor_threshold=.06;material.cull_mode=BaseMaterial3D.CULL_DISABLED;material.roughness=.85;material.metallic_specular=.12;mesh.surface_set_material(0,material)
 var node=MeshInstance3D.new();node.name=name_;node.mesh=mesh;node.set_meta('body_hair_region',region);root.add_child(node)
 node.set_meta('root_vertex_indices',anchor_indices);node.set_meta('root_vertex_weights',anchor_weights)
 # Incremental region replacement does not pass through GroomBuilder binding.
 # Use its native packed base representation, not unquantized source arrays.
 node.set_meta('groom_base_arrays',mesh.surface_get_arrays(0))
 if skeleton!=null:
  node.skin=body.skin;node.skeleton=node.get_path_to(skeleton) if node.is_inside_tree() else root.get_meta('body_hair_skeleton_path',NodePath())
 return {'region':region,'cards':cards,'triangles':cards*4,'canonical_area_m2':data.area}
static func update_color(root:Node,region:String,color:String)->void:
 var node=root.get_node_or_null('BodyHair_'+region)
 if node is MeshInstance3D:node.mesh.surface_get_material(0).albedo_color=Color(color)
static func region_bounds(body:MeshInstance3D,region:String)->AABB:
 var triangles=_region_triangles(body)[region].triangles;var vertices:PackedVector3Array=body.mesh.surface_get_arrays(0)[Mesh.ARRAY_VERTEX];var bounds=AABB();var found=false
 for ids in triangles:
  for i in 3:
   var p=vertices[ids[i]]
   if not found:bounds=AABB(p,Vector3.ZERO);found=true
   else:bounds=bounds.expand(p)
 return bounds

static func texture_for_thickness(value:float)->Texture2D:
 var amount=int(round(clampf(value,.5,2.)*4.))*25
 return load('res://character_lab/assets/grooming/body_fiber_'+str(amount)+'.png')
static func update_thickness(root:Node,region:String,value:float)->void:
 var node=root.get_node_or_null('BodyHair_'+region)
 if node is MeshInstance3D:node.mesh.surface_get_material(0).albedo_texture=texture_for_thickness(value)
