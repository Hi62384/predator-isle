extends RefCounted
## One retained mesh with independently shaded anatomical sides; no geometry
## rebuild for material edits. glTF splits material surfaces only during export.
static func property(config:Dictionary,key:String,side:String,fallback):
 var value=config.get('facial_hair',{});var tail=key.trim_prefix('facial_hair.')
 for part in tail.split('.'):
  if not value is Dictionary or not value.has(part):value=fallback;break
  value=value[part]
 return config.get('side_overrides',{}).get(key,{}).get(side,value)
static func texture_path(region:String,undercoat:bool,config:Dictionary,side:String)->String:
 if undercoat:return 'res://character_lab/assets/grooming/beard_undercoat'
 var style=str(property(config,'facial_hair.zones.'+region+'.texture',side,'Fine'))
 return 'res://character_lab/assets/grooming/beard_clumps'+('_'+style.to_lower() if style!='Fine' else '')
static func create(region:String,undercoat:bool,base:Color,config:Dictionary)->ShaderMaterial:
 var mat=ShaderMaterial.new();mat.shader=load('res://character_lab/scripts/grooming/beard_surface.gdshader');mat.set_meta('beard_surface',true);mat.set_meta('beard_region',region);mat.set_meta('beard_undercoat',undercoat);mat.set_shader_parameter('vertex_base',base);update(mat,config);return mat
static func update(mat:ShaderMaterial,config:Dictionary)->void:
 var region=str(mat.get_meta('beard_region'));var undercoat=bool(mat.get_meta('beard_undercoat'))
 for side in ['left','right']:
  var color=Color(str(property(config,'facial_hair.color',side,'#39291b')))*Color(str(property(config,'facial_hair.zones.'+region+'.color',side,'#ffffff')))
  mat.set_shader_parameter(side+'_tint',color);mat.set_shader_parameter(side+'_roughness',float(property(config,'facial_hair.roughness',side,.72)))
  var path=texture_path(region,undercoat,config,side)
  for pair in [['color',''],['normal','_normal'],['surface','_roughness']]:mat.set_shader_parameter(side+'_'+pair[0],load(path+pair[1]+'.png'))
static func portable(root:Node)->void:
 for child in root.get_children():portable(child)
 if not root is MeshInstance3D or root.mesh==null or root.mesh.get_surface_count()==0:return
 var source=root.mesh.surface_get_material(0)
 if not source is ShaderMaterial or not source.has_meta('beard_surface'):return
 var arrays:Array=root.mesh.surface_get_arrays(0);var ids:PackedInt32Array=arrays[Mesh.ARRAY_INDEX];var side_uv:PackedVector2Array=arrays[Mesh.ARRAY_TEX_UV2];var next=ArrayMesh.new();var base:Color=source.get_shader_parameter('vertex_base');base=base.srgb_to_linear()
 for side in ['left','right']:
  var selected=PackedInt32Array()
  for k in range(0,ids.size(),3):
   var left=(side_uv[ids[k]].x+side_uv[ids[k+1]].x+side_uv[ids[k+2]].x)>1.5
   if left==(side=='left'):selected.append_array(PackedInt32Array([ids[k],ids[k+1],ids[k+2]]))
  if selected.is_empty():continue
  var a=arrays.duplicate();a[Mesh.ARRAY_INDEX]=selected;var colors:PackedColorArray=arrays[Mesh.ARRAY_COLOR].duplicate();var tint:Color=source.get_shader_parameter(side+'_tint');tint=tint.srgb_to_linear()
  var ratio=Color(tint.r/maxf(base.r,.0001),tint.g/maxf(base.g,.0001),tint.b/maxf(base.b,.0001),1.)
  for i in colors.size():colors[i]*=ratio
  a[Mesh.ARRAY_COLOR]=colors;next.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,a)
  var mat=StandardMaterial3D.new();mat.albedo_color=Color.WHITE;mat.vertex_color_use_as_albedo=true;mat.albedo_texture=source.get_shader_parameter(side+'_color');mat.normal_enabled=true;mat.normal_texture=source.get_shader_parameter(side+'_normal');mat.normal_scale=.65;mat.roughness=float(source.get_shader_parameter(side+'_roughness'));mat.roughness_texture=source.get_shader_parameter(side+'_surface');mat.roughness_texture_channel=BaseMaterial3D.TEXTURE_CHANNEL_RED;mat.metallic_specular=.24;mat.cull_mode=BaseMaterial3D.CULL_DISABLED;mat.transparency=BaseMaterial3D.TRANSPARENCY_ALPHA;next.surface_set_material(next.get_surface_count()-1,mat)
 root.mesh=next
