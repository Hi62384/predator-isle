extends RefCounted
## Build only the facial groom off the SceneTree; installation/binding is main-thread.
static func prepare(config:Dictionary)->Node3D:
 var builder=load('res://character_lab/scripts/grooming/groom_builder.gd');var cfg=builder.defaults();cfg.merge(builder._normalize(config),true)
 cfg.only_beard_region='';var surface=builder._surface(null,cfg);var bounds:AABB=cfg.head_bounds
 var h={'bounds':bounds,'center':bounds.get_center(),'top':bounds.end.y,'chin':bounds.position.y,'eye':cfg.get('eye_height',bounds.position.y+bounds.size.y*.53),'brow':cfg.get('brow_height',bounds.position.y+bounds.size.y*.6),'scale':bounds.size.y/.25}
 if cfg.get('landmarks',{}).has('oris05'):h.upper_lip=cfg.landmarks.oris05
 var root=Node3D.new();root.name='BeardReplacement';var head=Node3D.new();head.name='HeadGroom';head.set_meta('attachment_bone',cfg.get('head_bone','head'));root.add_child(head)
 builder._add_beard(head,builder._triangles(surface,h,'face'),h,cfg,RandomNumberGenerator.new(),clampi(int(cfg.quality),0,2))
 root.set_meta('material_base_color',cfg.color);root.set_meta('material_base_beard',cfg.beard_color)
 return root
