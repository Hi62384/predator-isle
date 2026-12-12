extends SceneTree
const S=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/SpearShieldProfiles.gd")
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ProfileBackendRegistry.gd")
var errors=[]
func _init():call_deferred("run")
func run():
 for profile in S.SHIELDS:
  for scale in [Vector2(.3,.45),Vector2(.65,.9),Vector2(1.0,1.5)]:
   for grip in [.3,.5,.7]:
    var cfg=R.default_config("round_shield");cfg.profile_id=profile;cfg.parameters={"width":scale.x,"height":scale.y,"grip_position":grip};cfg.optional_components={};cfg.materials={"body":"hardwood","backing":"hardwood","grip":"leather","straps":"leather","rim":"leather"}
    var root=S.generate(R.get_blueprint("round_shield"),cfg)
    var w=scale.x
    if profile in ["kite","heater"]:w*=1+(float(int(cfg.seed)%17)/16-.5)*.07
    for node in root.get_children():
     if not node is MeshInstance3D:continue
     if not (str(node.name).begins_with("RearBacking") or str(node.name).begins_with("StrapAnchor")):continue
     for surface in node.mesh.get_surface_count():
      for vertex in node.mesh.surface_get_arrays(surface)[Mesh.ARRAY_VERTEX]:
       var point=node.transform*vertex
       if absf(point.x)>S.shield_half_width(profile,point.y,w,scale.y)+.001:errors.append([profile,scale,grip,node.name,point]);break
    root.free()
 print("SHIELD_BOUNDARY errors ",errors)
 quit(0 if errors.is_empty() else 1)
