extends RefCounted
const D=preload('res://character_lab/scripts/accessories/definitions.gd')
static var lens_shader:Shader
static func apply(node:MeshInstance3D,part:String,item:Dictionary)->void:
 var cfg:Dictionary=item.materials.get(part,item.materials.values()[0])
 var parameters:Dictionary=item.parameters.duplicate()
 if part.ends_with("_Left") or part.ends_with("_Right"):parameters.merge(item.get("side_parameters",{}).get("left" if part.ends_with("_Left") else "right",{}),true)
 if part.begins_with('Glass'):
  parameters.merge({'lens_tint':parameters.get('glass_tint',.08),'lens_transparency':parameters.get('glass_transparency',.96),'lens_roughness':cfg.roughness,'lens_reflectivity':.4,'gradient_tint':0.},true)
 if part.begins_with('Lenses') or part.begins_with('Glass'):
  if lens_shader==null:lens_shader=load('res://character_lab/scripts/accessories/lens.gdshader')
  var mat=node.material_override if node.material_override is ShaderMaterial else ShaderMaterial.new();mat.shader=lens_shader
  for pair in [['lens_color',Color(str(cfg.color))],['tint',float(parameters.lens_tint)],['transparency',float(parameters.lens_transparency)],['surface_roughness',float(cfg.roughness) if cfg.get('manual_roughness',false) else float(parameters.lens_roughness)],['reflectivity',float(parameters.lens_reflectivity)],['gradient',float(parameters.gradient_tint)],['surface_metallic',float(cfg.metallic)]]:mat.set_shader_parameter(pair[0],pair[1])
  node.material_override=mat;return
 if item.family in ['Rings','Toe rings'] and part.begins_with('Band') and parameters.get('engraving','None')!='None':
  load('res://character_lab/scripts/accessories/engraving.gd').apply(node,cfg,parameters);return
 var mat=node.material_override if node.material_override is StandardMaterial3D else StandardMaterial3D.new()
 mat.albedo_color=Color(str(cfg.color));mat.metallic=float(cfg.metallic);mat.roughness=clampf(float(cfg.roughness)+float(cfg.get('wear',0.))*.12,.06,1.);mat.metallic_specular=.4
 var surface='metal' if float(cfg.metallic)>.5 else 'cloth' if cfg.type=='Cloth' else 'leather' if cfg.type=='Leather' else 'wood' if cfg.type in ['Wood','Horn'] else 'stone' if cfg.type in ['Stone','Bone'] else 'polymer'
 mat.albedo_texture=load('res://character_lab/assets/accessories/materials/'+surface+'_color.png');mat.normal_enabled=true;mat.normal_texture=load('res://character_lab/assets/accessories/materials/'+surface+'_normal.png');mat.normal_scale=.12 if cfg.type in ['Glass','Crystal','Ceramic'] else .35 if surface=='metal' else .65;mat.roughness_texture=load('res://character_lab/assets/accessories/materials/'+surface+'_roughness.png');mat.roughness_texture_channel=BaseMaterial3D.TEXTURE_CHANNEL_RED
 mat.cull_mode=BaseMaterial3D.CULL_BACK;mat.clearcoat_enabled=cfg.type in ['Plastic','Ceramic','Glass','Crystal'];mat.clearcoat=.3;mat.clearcoat_roughness=.2
 node.material_override=mat

static func portable_lenses(root:Node)->void:
 # Bake only the UV gradient; retain source RGB and transparency in glTF PBR.
 for child in root.get_children():portable_lenses(child)
 if not root is MeshInstance3D or not root.material_override is ShaderMaterial:return
 var source:ShaderMaterial=root.material_override
 if source.shader==load('res://character_lab/scripts/accessories/engraving.gdshader'):
  root.material_override=load('res://character_lab/scripts/accessories/engraving.gd').portable(source);return
 if source.shader!=load('res://character_lab/scripts/accessories/lens.gdshader'):return
 var color:Color=source.get_shader_parameter('lens_color');var tint=float(source.get_shader_parameter('tint'));var gradient=float(source.get_shader_parameter('gradient'));var transparency=float(source.get_shader_parameter('transparency'))
 var image=Image.create(4,128,false,Image.FORMAT_RGBA8)
 for y in 128:
  var v=float(y)/127.;var shade=lerpf(1.,lerpf(.3,1.,1.-v),gradient);var rgb=Color(.9,.95,.98).lerp(color,tint)*shade
  rgb.a=clampf(1.-transparency+(.04+tint*.55)*(1.-gradient*.6*(1.-v)),.025,1.)
  for x in 4:image.set_pixel(x,y,rgb)
 var mat=StandardMaterial3D.new();mat.albedo_texture=ImageTexture.create_from_image(image);mat.transparency=BaseMaterial3D.TRANSPARENCY_ALPHA_DEPTH_PRE_PASS;mat.roughness=float(source.get_shader_parameter('surface_roughness'));mat.metallic_specular=float(source.get_shader_parameter('reflectivity'));mat.metallic=float(source.get_shader_parameter('surface_metallic'));mat.clearcoat_enabled=true;mat.clearcoat=.6;mat.clearcoat_roughness=.08
 root.material_override=mat
