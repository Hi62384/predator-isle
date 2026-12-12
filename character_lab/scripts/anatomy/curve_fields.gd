class_name PredatorLabAnatomicalCurveFields
extends RefCounted
## Smooth, continuous source-vertex deformation in anatomical coordinates.
## Channels are dimensions; tissue redistributes the same tissue into muscle heads.
const ROOT := 'res://character_lab/assets/anatomy/regions/'
var proportion_masks:Dictionary=JSON.parse_string(FileAccess.get_file_as_string(ROOT+'proportion_masks.json'))
var deltoid_shapes:Dictionary=JSON.parse_string(FileAccess.get_file_as_string(ROOT+'deltoid_shapes.json'))
var upperarm_shapes:Dictionary=JSON.parse_string(FileAccess.get_file_as_string(ROOT+'upperarm_shapes.json'))
var forearm_shapes:Dictionary=JSON.parse_string(FileAccess.get_file_as_string(ROOT+'forearm_shapes.json'))
var wrist_shapes:Dictionary=JSON.parse_string(FileAccess.get_file_as_string(ROOT+'wrist_shapes.json'))
var leg_shapes:Dictionary=JSON.parse_string(FileAccess.get_file_as_string(ROOT+'leg_shapes.json'))
var neck_muscle_shapes:Dictionary=JSON.parse_string(FileAccess.get_file_as_string(ROOT+'neck_muscle_shapes.json'))
var applied_cache:Dictionary={}
var regional_compiled:Dictionary={}
var torso_stage_cache:Dictionary={}
var joint_guard_cache:Dictionary={}
var weights_cache:Dictionary={}
var override_cache:Dictionary={}
var authored_arm_details:Dictionary=JSON.parse_string(FileAccess.get_file_as_string(ROOT+'authored_arm_details.json'))
var tissue_support:Dictionary=JSON.parse_string(FileAccess.get_file_as_string(ROOT+"curve_tissue_support.json"))
var tissue_support_payload:PackedByteArray=FileAccess.get_file_as_bytes(ROOT+"curve_tissue_support.bin")
var profiles:Dictionary
var payload:PackedByteArray
var packed_indices:PackedInt32Array
var packed_values:PackedFloat32Array
var packed_vectors:PackedVector3Array
var limb_front:Dictionary={}
var limb_indices:PackedInt32Array
var limb_values:PackedFloat32Array
var tissue_values:PackedFloat32Array
var adjacency:Dictionary
var expanded_support:Dictionary={}
var joint_clearance:PackedFloat32Array
var joint_radius:PackedFloat32Array
var source_sides=PackedByteArray()
var source_depth=PackedFloat32Array()
var source_rest=PackedVector3Array()
var limb_envelopes:Dictionary=JSON.parse_string(FileAccess.get_file_as_string(ROOT+'limb_envelopes.json'))
var limb_payload:PackedByteArray=FileAccess.get_file_as_bytes(ROOT+'limb_envelopes.bin')
func _init():
 var anatomy=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/anatomy_meta.json'))
 for p in anatomy.source_positions:source_rest.append(Vector3(p[0],p[1],p[2]))
 joint_clearance.resize(anatomy.source_positions.size());joint_radius.resize(anatomy.source_positions.size());source_sides.resize(anatomy.source_positions.size());source_depth.resize(anatomy.source_positions.size())
 for i in joint_clearance.size():
  var p:Array=anatomy.source_positions[i];source_sides[i]=1 if float(p[0])>=0. else 0;source_depth[i]=float(p[2])
  var radius=sqrt(pow((absf(float(p[0]))-.185)/.065,2.)+pow((float(p[1])-1.305)/.065,2.)+pow((float(p[2])-.012)/.095,2.))
  joint_radius[i]=radius; joint_clearance[i]=1.-smoothstep(.65,1.75,radius)
 profiles=JSON.parse_string(FileAccess.get_file_as_string(ROOT+'curve_profiles.json'))
 payload=FileAccess.get_file_as_bytes(ROOT+'curve_fields.bin')
 packed_indices=payload.to_int32_array();packed_values=payload.to_float32_array();packed_vectors.resize(packed_values.size())
 for row in profiles.values():
  for k in int(row.count):
   var p=int(row.offset)+k*int(row.stride)
   for field in [8,20,32,44,56,68,80]:
    var index=(p+field)>>2;packed_vectors[index]=Vector3(packed_values[index],packed_values[index+1],packed_values[index+2])
 limb_indices=limb_payload.to_int32_array();limb_values=limb_payload.to_float32_array();tissue_values=tissue_support_payload.to_float32_array()
 for name in limb_envelopes:
  var front_map={};var row:Dictionary=limb_envelopes[name]
  for k in int(row.count):
   var p=int(row.offset)+k*32;front_map[limb_indices[p>>2]]=limb_values[(p+24)>>2]
  limb_front[name]=front_map
 adjacency=JSON.parse_string(FileAccess.get_file_as_string(ROOT+'curve_adjacency.json'))
 for name in profiles:
  var row:Dictionary=profiles[name];var active={}
  for k in int(row.count):active[packed_indices[(int(row.offset)+k*int(row.stride))>>2]]=true
  for layer in 3:
   var expanded=active.duplicate()
   for vi in active:
    for j in range(int(adjacency.indptr[vi]),int(adjacency.indptr[vi+1])):expanded[int(adjacency.indices[j])]=true
   active=expanded
  expanded_support[name]=PackedInt32Array(active.keys())
func sample(values:Array, knots:Array, t:float, fallback:float=0.) -> float:
 if values.size()!=knots.size():return fallback
 if t<=float(knots[0]):return float(values[0])
 for k in range(knots.size()-1):
  if t<=float(knots[k+1]):
   var u=clampf((t-float(knots[k]))/(float(knots[k+1])-float(knots[k])),0.,1.)
   u=u*u*(3.-2.*u)
   return lerpf(float(values[k]),float(values[k+1]),u)
 return float(values[-1])
func vector_at(p:int)->Vector3:
 return packed_vectors[p>>2]
func apply(source:PackedVector3Array, curves:Dictionary, preserve_joint_space:bool=false, joint_bias:float=1.0)->PackedVector3Array:
 var settings=[curves,preserve_joint_space,joint_bias,source.size()]
 if applied_cache.get('settings',[])!=settings:
  # The geometry fields are additive in fixed source-rest coordinates.
  # Compile only the changed anatomical profile; joint clearance remains a
  # shared dependency so overlapping shoulder fields keep identical treatment.
  var clearance=maxf(joint_bias,_clearance_scale(curves))
  var guard_settings=curves.get('arms',{})
  if joint_guard_cache.get('settings',null)!=guard_settings:
   var guard={}
   if profiles.has('arms'):
    var row:Dictionary=profiles.arms
    for k in int(row.count):
     var at=int(row.offset)+k*int(row.stride);var vi=int(packed_indices[at>>2]);var t=float(packed_values[(at+4)>>2])
     var cfg:Dictionary=guard_settings.get('left' if source_sides[vi]==1 else 'right',guard_settings)
     if cfg.get('modern',false) or (cfg.get('modern_top',false) and t>.808):guard[vi]=.20
   joint_guard_cache={'settings':guard_settings.duplicate(true),'guard':guard}
  var merged={}
  for name in profiles:
   if not curves.has(name):continue
   var regional_settings=[curves[name],preserve_joint_space,clearance,joint_guard_cache.guard]
   if regional_compiled.get(name,{}).get('settings',[])!=regional_settings:
    var only={name:curves[name]}
    var baseline=source_rest.duplicate()
    var deformed=_apply_uncached(baseline.duplicate(),only,preserve_joint_space,joint_bias,clearance,joint_guard_cache.guard)
    var indices=PackedInt32Array();var deltas=PackedVector3Array()
    for i in deformed.size():
     var delta=deformed[i]-baseline[i]
     if delta!=Vector3.ZERO:indices.append(i);deltas.append(delta)
    regional_compiled[name]={'settings':regional_settings.duplicate(true),'indices':indices,'deltas':deltas}
   var cached:Dictionary=regional_compiled[name]
   for k in cached.indices.size():merged[int(cached.indices[k])]=merged.get(int(cached.indices[k]),Vector3.ZERO)+cached.deltas[k]
  var indices=PackedInt32Array(merged.keys());var deltas=PackedVector3Array();deltas.resize(indices.size())
  for k in indices.size():deltas[k]=merged[indices[k]]
  applied_cache={'settings':settings.duplicate(true),'indices':indices,'deltas':deltas}
 for k in applied_cache.indices.size():source[applied_cache.indices[k]]+=applied_cache.deltas[k]
 return source

func _apply_uncached(source:PackedVector3Array, curves:Dictionary, preserve_joint_space:bool=false, joint_bias:float=1.0,shared_clearance:float=-1.,shared_guard:Dictionary={})->PackedVector3Array:
 var clearance_scale=maxf(joint_bias,_clearance_scale(curves)) if shared_clearance<0. else shared_clearance
 var stage_key=[]
 if curves.size()==1 and curves.has('torso') and curves.torso.has('core'):
  var early=curves.duplicate(true);var core:Dictionary=curves.torso.core
  early.torso.core={'glutes':core.get('glutes',0.),'hip_reach':core.get('hip_reach',0.)}
  stage_key=[early,preserve_joint_space,joint_bias,clearance_scale,shared_guard,hash(source)]
  if torso_stage_cache.get('key',[])==stage_key:
   source=torso_stage_cache.source.duplicate()
   load('res://character_lab/scripts/anatomy/trapezius_fields.gd').apply(source,source_rest,core)
   load('res://character_lab/scripts/anatomy/torso_volume_fields.gd').apply(source,source_rest,core,curves.torso.get('local_tissue',{}))
   return source
 var before=source.duplicate()
 var active=false
 var affected={};var modern_guard=shared_guard.duplicate()
 for name in profiles:
  if not curves.has(name) or not curves[name] is Dictionary:continue
  var config:Dictionary=curves[name]
  var row:Dictionary=profiles[name]
  var knots:Array=row.knots
  var widths:Array=config.get('width',[])
  var fronts:Array=config.get('front',[])
  var backs:Array=config.get('back',[])
  var tissues:Array=config.get('tissue',[])
  var nonzero=false
  for values in [widths,fronts,backs,tissues]:
   for value in values:
    if absf(float(value))>.000001:nonzero=true;break
  if config.has('left'):nonzero=nonzero or config.left.get('modern',false) or config.right.get('modern',false)
  nonzero=nonzero or not config.get('local_tissue',{}).is_empty() or (config.has('core') and not is_zero_approx(float(config.core.get('glutes',0.))))
  if not nonzero:continue
  for vi in expanded_support[name]:affected[vi]=true
  for k in int(row.count):
   var p=int(row.offset)+k*int(row.stride)
   var vi=packed_indices[p>>2]
   var t=packed_values[(p+4)>>2]
   var local_config:Dictionary=config.get('left' if source_sides[vi]==1 else 'right',config)
   widths=local_config.get('width',widths);fronts=local_config.get('front',fronts);backs=local_config.get('back',backs);tissues=local_config.get('tissue',tissues)
   var modern=bool(local_config.get('modern',false)) or (bool(local_config.get('modern_top',false)) and t>.808)
   if modern and name=='arms':modern_guard[vi]=.20
   var width=clampf(sample(widths,knots,t),-.75,3.)
   var front=clampf(sample(fronts,knots,t),-.75,3.)
   var back=clampf(sample(backs,knots,t),-.75,3.)
   var core_bulk=Vector3.ZERO
   if name=='torso' and config.has('core'):
    var channels=core_channels(config.core,source_rest[vi])
    # Explicit local mass is independent of definition. Legacy profile widths
    # retain their stored tissue response, but glute projection must not shrink.
    core_bulk=vector_at(p+32)*channels.z if channels.z>=0. else vector_at(p+80)*-channels.z
   var tissue=local_tissue(local_config,knots,t,vi)
   if not is_finite(width+front+back+tissue):continue
   if absf(width)+absf(front)+absf(back)+tissue>.00001:active=true
   var bulk=(vector_at(p+8)*width if width>=0 else vector_at(p+56)*-width)
   # Modern neck thickness is independent of muscle definition. Contractile
   # SCM/splenius redistribution is a separate volume-neutral field below.
   var bulk_tissue=0. if modern and name=='neck' else tissue
   bulk*=lerpf(1.,.85 if modern else .25,bulk_tissue) if width>=0 else 1.
   bulk+=(vector_at(p+20)*front*lerpf(1.,.85 if modern else .25,bulk_tissue) if front>=0 else vector_at(p+68)*-front)
   bulk+=(vector_at(p+32)*back*lerpf(1.,.85 if modern else .25,bulk_tissue) if back>=0 else vector_at(p+80)*-back)
   bulk+=core_bulk
   # Muscle definition scales with circumference, not character stature. Its
   # precompiled zero-mean contour adds heads/grooves rather than generic fat.
   var detail_scale=clampf(1.+(1.35*maxf(width,maxf(front,back)) if modern else .85*(width+front+back)/3.),.35,3.55)
   if name=='torso' and config.has('core'):
    # New local volume fields do not inherit the old weight target's vertical
    # sag component, which created chest/abdomen shelves at large settings.
    bulk.y=0.
   var region_origin=source[vi]
   source[vi]+=bulk
   # Do not stack macro muscle, authored coarse muscle and amplified proxy bellies.
   if name=='torso' and config.has('core'):
    # Dedicated authored pec/dorsi and rectus fields already supply coarse form.
    # Retain detailed proxy offsets, but do not add the old Gaussian torso lobes.
    pass
   elif modern and name=='arms':
    # The old curve basis contains these same local arm muscle targets. Modern
    # arms have one dedicated soft/contractile basis below, not duplicate mass.
    pass
   elif modern and name=='legs':
    # Dedicated equal-volume thigh/calf fields below own this silhouette once.
    pass
   elif modern and name=='neck':
    # The legacy four-lobed radial cosine is not neck muscle anatomy.
    pass
   else:source[vi]+=vector_at(p+44)*tissue*minf(detail_scale,1.3)*(1.-float(local_config.get('fat',0.))*.9)
   if name=='neck':
    var rest=source_rest[vi];var jaw_guard=1.-smoothstep(1.445,1.49,rest.y)*smoothstep(.045,.085,rest.z)
    source[vi]=region_origin+(source[vi]-region_origin)*jaw_guard*(1.-smoothstep(1.49,1.525,rest.y))
 if active:
  var delta=PackedVector3Array();delta.resize(source.size())
  for i in affected:delta[i]=source[i]-before[i]
  for iteration in 3:
   var next=delta.duplicate()
   for i in affected:
    var start:int=adjacency.indptr[i];var end:int=adjacency.indptr[i+1]
    if end>start:
     var average=Vector3.ZERO
     for j in range(start,end):average+=delta[int(adjacency.indices[j])]
     next[i]=delta[i]*.65+average*.35/float(end-start)
   delta=next
  for i in affected:source[i]=before[i]+delta[i]*(1.-_joint_mask(i,clearance_scale)*float(modern_guard.get(i,1.)) if preserve_joint_space else 1.)
 if not stage_key.is_empty():torso_stage_cache={'key':stage_key.duplicate(true),'source':source.duplicate()}
 if curves.get('torso',{}).has('core'):
  load('res://character_lab/scripts/anatomy/trapezius_fields.gd').apply(source,source_rest,curves.torso.core)
  load('res://character_lab/scripts/anatomy/torso_volume_fields.gd').apply(source,source_rest,curves.torso.core,curves.torso.get('local_tissue',{}))
 _apply_limb_envelopes(source,curves)
 _apply_authored_arm_details(source,curves)
 _apply_deltoid_shapes(source,curves)
 _apply_upperarm_shapes(source,curves)
 _apply_forearm_shapes(source,curves)
 _apply_leg_shapes(source,curves)
 _apply_leg_contact(source,curves)
 _apply_neck_shapes(source,curves)

 return source

func _tissue_dependency(config:Dictionary)->Dictionary:
 var out={}
 for key in ['tissue','local_tissue','profile_name','modern','modern_top']:out[key]=config.get(key,null)
 out['thickness']=config.get('mass',{}).get('thickness',0.)
 for side in ['left','right']:
  if config.has(side):out[side]=_tissue_dependency(config[side])
 return out

func tissue_weights(curves:Dictionary, count:int, preserve_joint_space:bool=false, joint_bias:float=1.0)->PackedFloat32Array:
 var dependencies={}
 for name in profiles:dependencies[name]=_tissue_dependency(curves.get(name,{}))
 var settings=[dependencies,count,preserve_joint_space,maxf(joint_bias,_clearance_scale(curves))]
 if weights_cache.get('settings',[])!=settings:weights_cache={'settings':settings.duplicate(true),'values':_tissue_weights_uncached(curves,count,preserve_joint_space,joint_bias)}
 return weights_cache['values']
func _tissue_weights_uncached(curves:Dictionary, count:int, preserve_joint_space:bool=false, joint_bias:float=1.0)->PackedFloat32Array:
 var clearance_scale=maxf(joint_bias,_clearance_scale(curves));var result=PackedFloat32Array();result.resize(count);var modern_guard={}
 var weighted=false
 for name in profiles:
  var config:Dictionary=curves.get(name,{})
  weighted=weighted or config.get('modern',false) or config.get('modern_top',false) or config.get('left',{}).get('modern',false) or config.get('right',{}).get('modern',false)
 var coverage=PackedFloat32Array()
 if weighted:coverage.resize(count)
 for name in profiles:
  if not curves.has(name) or not curves[name] is Dictionary:continue
  var row:Dictionary=profiles[name];var config:Dictionary=curves[name]
  for k in int(row.count):
   var p=int(row.offset)+k*int(row.stride);var vi=packed_indices[p>>2];var t=packed_values[(p+4)>>2]
   var local_config:Dictionary=config.get('left' if source_sides[vi]==1 else 'right',config)
   var tissue=local_tissue(local_config,row.knots,t,vi)
   if local_config.get('modern',false) or (local_config.get('modern_top',false) and t>.808):
    var mass=maxf(0.,maxf(sample(local_config.width,row.knots,t),maxf(sample(local_config.front,row.knots,t),sample(local_config.back,row.knots,t))))
    tissue*=1.+.12*maxf(0.,float(local_config.get('mass',{}).get('thickness',0.))) if name in ['arms','legs'] else 1.15
    if name=='arms':modern_guard[vi]=.20
   if weighted:
    var support:float=tissue_values[(int(tissue_support[name].offset)>>2)+k]
    result[vi]+=tissue*support;coverage[vi]+=support
   else:result[vi]=maxf(result[vi],tissue)
 if weighted:
  for i in count:result[i]/=maxf(1.,coverage[i])
 if preserve_joint_space:
  for i in count:result[i]*=1.-_joint_mask(i,clearance_scale)*float(modern_guard.get(i,1.))
 return result

func _clearance_scale(curves:Dictionary)->float:
 var maximum=.65
 for name in ['arms','torso']:
  for channel in ['width','front','back']:
   for value in curves.get(name,{}).get(channel,[]):maximum=maxf(maximum,float(value))
 return 1.+(maximum-.65)*.8
func _joint_mask(index:int,scale_:float)->float:
 if is_equal_approx(scale_,1.):return joint_clearance[index]
 return 1.-smoothstep(.65*scale_,1.75*scale_,joint_radius[index])

func local_tissue(config:Dictionary,knots:Array,t:float,vi:int)->float:
 var old:float=clampf(sample(config.get('tissue',[]),knots,t),0.,1.);var regions:Dictionary=config.get('local_tissue',{})
 if regions.is_empty():return old
 var front:float=smoothstep(-.025,.045,source_depth[vi]);var values:Array=config.get('tissue',[]).duplicate();var name:String=config.get('profile_name','')
 if limb_front.has(name):front=float(limb_front[name].get(vi,front))
 if name=='arms':
  values[0]=regions.get('Shoulders',values[0]);values[1]=lerpf(float(regions.get('Triceps',values[1])),float(regions.get('Biceps',values[1])),front);values[3]=regions.get('Forearms',values[3])
  values[2]=minf(float(values[1]),float(values[3]))*.35
 elif name=='legs':
  values[1]=lerpf(float(regions.get('Hamstrings',values[1])),float(regions.get('Quadriceps',values[1])),front);values[3]=regions.get('Calves',values[3]);values[2]=minf(float(values[1]),float(values[3]))*.35
 elif name=='torso':
  values[0]=lerpf(float(regions.get('Glutes',values[0])),float(values[0]),front)
  for i in [1,2]:values[i]=lerpf(float(regions.get('Back',values[i])),float(regions.get('Abdomen',values[i])),front)
  for i in [3,4]:values[i]=lerpf(float(regions.get('Back',values[i])),float(regions.get('Chest' if i==4 else 'Abdomen',values[i])),front)
 return clampf(sample(values,knots,t),0.,1.)

func _apply_limb_envelopes(source:PackedVector3Array,curves:Dictionary)->void:
 for name in limb_envelopes:
  if not curves.has(name):continue
  var row:Dictionary=limb_envelopes[name]
  for k in int(row.count):
   var p:int=int(row.offset)+k*32;var vi:int=limb_indices[p>>2];var t:float=clampf(limb_values[(p+4)>>2],0.,1.);var support:float=limb_values[(p+8)>>2];var front:float=limb_values[(p+24)>>2];var side:String='left' if limb_values[(p+28)>>2]>0. else 'right'
   var profile:Dictionary=curves[name].get(side,curves[name])
   if not profile.get('modern',false):continue
   var mass:Dictionary=profile.get('mass',{});var overall:float=float(mass.get('thickness',0.));var upper:float=lerpf(float(mass.get('triceps' if name=='arms' else 'hamstrings',0.)),float(mass.get('biceps' if name=='arms' else 'quads',0.)),front);var lower:float=float(mass.get('forearms' if name=='arms' else 'calves',0.));var shoulder:float=0. if name=='arms' else upper*.65
   upper=0.;lower=0.;shoulder=0. # Local limb mass uses authored compartments, not this cylinder.
   var local:float=sample([shoulder,upper,(upper+lower)*.34,lower,0.],[0.,.25,.5,.7,1.],t)
   # Positive sliders share one area envelope; their radii are never added.
   var amount:float=overall+local*.85
   var taper:float=lerpf(1.,.12,smoothstep(.78,1.,t))
   var radius_scale:float=sqrt(maxf(.22,1.+1.25*amount*taper))-1.
   var radial=Vector3(limb_values[(p+12)>>2],limb_values[(p+16)>>2],limb_values[(p+20)>>2])
   # Joint roots cannot inherit a full shaft-radius increase through the steep
   # skin-weight boundary. Blend across the anatomical collar/ankle instead;
   # the useful midshaft gain and independent authored muscle masses stay intact.
   var attachment=smoothstep(.015,.21,t) if name=='arms' else smoothstep(-.035,.14,t)
   attachment*=1.-smoothstep(.78,.98,t)
   var delta=radial*radius_scale*support*attachment
   source[vi]+=delta

func _apply_leg_contact(source:PackedVector3Array,curves:Dictionary)->void:
 if not curves.has('legs'):return
 var row:Dictionary=limb_envelopes.legs
 for k in int(row.count):
  var at=int(row.offset)+k*32;var vi=int(limb_indices[at>>2]);var t=float(limb_values[(at+4)>>2])
  if t>=.65:continue
  var side='left' if source_sides[vi]==1 else 'right';var profile:Dictionary=curves.legs.get(side,curves.legs)
  if not profile.get('modern',false):continue
  # Overall thickness and authored quad/hamstring heads must share the same
  # medial clearance, once, after their composition. Independent protections
  # still allow their summed inward offsets to pass through the opposite leg.
  var sign_x=signf(source_rest[vi].x);var inward=(source_rest[vi].x-source[vi].x)*sign_x
  if inward>0.:
   var room=maxf(absf(source_rest[vi].x)-.003,.000001)
   var contact=source_rest[vi].x-sign_x*room*(1.-exp(-inward/room))
   source[vi].x=lerpf(source[vi].x,contact,1.-smoothstep(.42,.62,t))

func _apply_authored_arm_details(source:PackedVector3Array,curves:Dictionary)->void:
 if not curves.has('arms'):return
 for record in authored_arm_details.records:
  var vi=int(record[0]);var profile:Dictionary=curves.arms.get('left' if source_sides[vi]==1 else 'right',curves.arms)
  if not profile.get('modern',false):continue
  var tissue=local_tissue(profile,profiles.arms.knots,float(record[1]),vi)
  if tissue<=.00001:continue
  source[vi]+=Vector3(float(record[3]),float(record[4]),float(record[5]))*tissue*float(record[2])

func muscle_override_weights(curves:Dictionary,count:int)->PackedFloat32Array:
 var dependencies={}
 for name in limb_envelopes:
  var profile=curves.get(name,{})
  dependencies[name]=[profile.get('modern',false),profile.get('left',{}).get('modern',false),profile.get('right',{}).get('modern',false)]
 var settings=[dependencies,count]
 if override_cache.get('settings',[])!=settings:override_cache={'settings':settings.duplicate(true),'weights':_muscle_override_uncached(curves,count)}
 return override_cache.weights
func _muscle_override_uncached(curves:Dictionary,count:int)->PackedFloat32Array:
 var result=PackedFloat32Array();result.resize(count);result.fill(1.)
 for name in limb_envelopes:
  if not curves.has(name):continue
  var row:Dictionary=limb_envelopes[name]
  for k in int(row.count):
   var p:int=int(row.offset)+k*32;var vi:int=limb_indices[p>>2];var side:String='left' if limb_values[(p+28)>>2]>0. else 'right';var profile:Dictionary=curves[name].get(side,curves[name])
   if profile.get('modern',false):result[vi]*=1.-limb_values[(p+8)>>2]
 return result

func core_band(y:float,start:float,rise:float,fall:float,end:float)->float:
 return smoothstep(start,rise,y)*(1.-smoothstep(fall,end,y))
func core_channels(v:Dictionary,p:Vector3)->Vector3:
 # Chest/breast/rib dimensions are owned by ChestFields. Waist, belly, abdomen
 # and fat use the shared adipose envelope, not the old weight-target vectors.
 # Preserve the independent glute channel and all legacy authored curves.
 var hip_extent=clampf(float(v.get('hip_reach',0.)),0.,3.)
 var hip=core_band(p.y,lerpf(.74,.54,hip_extent/3.),.91,.96,1.10)
 var rear=float(v.get('glutes',0.))*hip*.85
 rear=signf(rear)*(sqrt(1.+2.*absf(rear))-1.)
 return Vector3(0.,0.,rear)

func _apply_deltoid_shapes(source:PackedVector3Array,curves:Dictionary)->void:
 if not curves.has('arms'):return
 for side in ['left','right']:
  var profile:Dictionary=curves.arms.get(side,curves.arms)
  if not profile.get('modern',false):continue
  var size=float(profile.get('mass',{}).get('shoulders',0.))
  var tissue=clampf(float(profile.get('local_tissue',{}).get('Shoulders',profile.get('tissue',[0.])[0])),0.,1.)
  # Size controls added cross-sectional area, not linearly stacked radius.
  # Definition changes the matched-volume contour; it adds no second cap.
  var amount=1.75*(sqrt(1.+2.*maxf(size,0.))-1.)/(sqrt(3.)-1.)
  for row in deltoid_shapes.sides[side].increase:
   var soft=Vector3(row[1],row[2],row[3]);var detailed=Vector3(row[4],row[5],row[6])
   source[int(row[0])]+=soft.lerp(detailed,tissue)*amount+(detailed-soft)*tissue*.70
  if size<0.:
   for row in deltoid_shapes.sides[side].decrease:source[int(row[0])]+=Vector3(row[1],row[2],row[3])*-size

func _apply_upperarm_shapes(source:PackedVector3Array,curves:Dictionary)->void:
 if not curves.has('arms'):return
 for side in ['left','right']:
  var profile:Dictionary=curves.arms.get(side,curves.arms)
  if not profile.get('modern',false):continue
  var mass:Dictionary=profile.get('mass',{});var regions:Dictionary=profile.get('local_tissue',{})
  var fallback=clampf(float(mass.get('tissue',-1.)),0.,1.)
  if float(mass.get('tissue',-1.))<0.:fallback=clampf(float(profile.get('tissue',[0.,0.])[1]),0.,1.)
  var front_tissue=clampf(float(regions.get('Biceps',fallback)),0.,1.);var rear_tissue=clampf(float(regions.get('Triceps',fallback)),0.,1.)
  for row in upperarm_shapes.sides[side]:
   var front=float(row[1]);var size=lerpf(float(mass.get('triceps',0.)),float(mass.get('biceps',0.)),front)
   var tissue=lerpf(rear_tissue,front_tissue,front)
   var soft=Vector3(row[2],row[3],row[4]);var muscle=Vector3(row[5],row[6],row[7])
   var amount=1.45*(sqrt(1.+2.*maxf(size,0.))-1.)/(sqrt(3.)-1.) if size>=0. else size*1.45
   source[int(row[0])]+=soft.lerp(muscle,tissue)*amount+(muscle-soft)*tissue*.70

func _apply_forearm_shapes(source:PackedVector3Array,curves:Dictionary)->void:
 if not curves.has('arms'):return
 for side in ['left','right']:
  var profile:Dictionary=curves.arms.get(side,curves.arms)
  if not profile.get('modern',false):continue
  var mass:Dictionary=profile.get('mass',{});var size=float(mass.get('forearms',0.))
  var fallback=clampf(float(mass.get('tissue',-1.)),0.,1.)
  if float(mass.get('tissue',-1.))<0.:fallback=clampf(float(profile.get('tissue',[0.,0.,0.,0.])[3]),0.,1.)
  var tissue=clampf(float(profile.get('local_tissue',{}).get('Forearms',fallback)),0.,1.)
  var amount=1.45*(sqrt(1.+2.*maxf(size,0.))-1.)/(sqrt(3.)-1.) if size>=0. else size*1.45
  for row in forearm_shapes.sides[side]:
   var soft=Vector3(row[2],row[3],row[4]);var muscle=Vector3(row[5],row[6],row[7])
   source[int(row[0])]+=soft.lerp(muscle,tissue)*amount+(muscle-soft)*tissue*.70
  var wrist=float(mass.get('wrist_size',0.))
  if not is_zero_approx(wrist):
   for row in wrist_shapes[side]:source[int(row[0])]+=Vector3(row[1],row[2],row[3])*wrist

func _apply_leg_shapes(source:PackedVector3Array,curves:Dictionary)->void:
 if not curves.has('legs'):return
 for side in ['left','right']:
  var profile:Dictionary=curves.legs.get(side,curves.legs)
  if not profile.get('modern',false):continue
  var mass:Dictionary=profile.get('mass',{});var regions:Dictionary=profile.get('local_tissue',{})
  for group in ['thigh','calf']:
   var fallback=clampf(float(mass.get('tissue',-1.)),0.,1.)
   if float(mass.get('tissue',-1.))<0.:fallback=clampf(float(profile.get('tissue',[0.,0.,0.,0.])[1 if group=='thigh' else 3]),0.,1.)
   for row in leg_shapes.groups[group][side]:
    var front=float(row[1]);var size=float(mass.get('calves',0.));var tissue=clampf(float(regions.get('Calves',fallback)),0.,1.)
    if group=='thigh':
     size=lerpf(float(mass.get('hamstrings',0.)),float(mass.get('quads',0.)),front)
     tissue=lerpf(float(regions.get('Hamstrings',fallback)),float(regions.get('Quadriceps',fallback)),front)
    var soft=Vector3(row[2],row[3],row[4]);var muscle=Vector3(row[5],row[6],row[7])
    # Signed size and contractile redistribution are independent. The positive
    # response is cross-sectional area, with the existing complete slider range.
    var volume=sqrt(1.+2.*size)-1. if size>=0. else size
    source[int(row[0])]+=soft.lerp(muscle,tissue)*volume+(muscle-soft)*tissue*.70

func _apply_neck_shapes(source:PackedVector3Array,curves:Dictionary)->void:
 var profile:Dictionary=curves.get('neck',{})
 if not profile.get('modern',false):return
 var definition=0.
 for amount in profile.get('tissue',[]):definition=maxf(definition,clampf(float(amount),0.,1.))
 if definition<=.00001:return
 for row in neck_muscle_shapes.records:
  # Authoring includes the same jaw/front guard and head cutoff as the profile.
  source[int(row[0])]+=Vector3(row[1],row[2],row[3])*definition
