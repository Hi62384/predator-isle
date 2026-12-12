extends RefCounted
## Local eye-groom worker: never rebuilds unrelated scalp/body/facial hair.
static func prepare(config:Dictionary)->Node3D:
 var builder=load('res://character_lab/scripts/grooming/groom_builder.gd');var cfg=builder.defaults();cfg.merge(builder._normalize(config),true);var surface=builder._surface(null,cfg)
 var components:Array=config.get('_eye_components',['lashes'])
 var root=Node3D.new();root.name='EyeGroomReplacement';root.set_meta('eye_components',components)
 var head=Node3D.new();head.name='HeadGroom';head.set_meta('attachment_bone',cfg.get('head_bone','head'));root.add_child(head)
 if 'lashes' in components:load('res://character_lab/scripts/grooming/eyelashes.gd').build(head,surface,cfg.get('eyelashes',{}))
 if 'brows' in components:builder._authored(head,'brows',cfg.get('source_positions',PackedVector3Array()),cfg)
 return root
