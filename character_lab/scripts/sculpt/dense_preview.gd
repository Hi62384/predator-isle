extends RefCounted
static var refs:ImageTexture
static var weights:ImageTexture
static var positions:ImageTexture
static var normals:ImageTexture
static func initialize()->void:
 if refs!=null:return
 var data=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/dense_stencil_texture.json'))
 refs=ImageTexture.create_from_image(Image.create_from_data(data.width,data.height,false,Image.FORMAT_RGBAF,FileAccess.get_file_as_bytes('res://character_lab/assets/anatomy/dense_stencil_refs.bin')))
 weights=ImageTexture.create_from_image(Image.create_from_data(data.width,data.height,false,Image.FORMAT_RGBAF,FileAccess.get_file_as_bytes('res://character_lab/assets/anatomy/dense_stencil_weights.bin')))
static func source_image(values:PackedVector3Array)->Image:
 var height=ceili(values.size()/256.);var bytes=values.to_byte_array();bytes.resize(256*height*12);return Image.create_from_data(256,height,false,Image.FORMAT_RGBF,bytes)
static func update(material:ShaderMaterial,vertices:PackedVector3Array,source_normals:PackedVector3Array)->void:
 initialize();var p=source_image(vertices);var n=source_image(source_normals)
 if positions==null:positions=ImageTexture.create_from_image(p);normals=ImageTexture.create_from_image(n)
 else:positions.update(p);normals.update(n)
 material.set_shader_parameter('dense_stencil_refs',refs);material.set_shader_parameter('dense_stencil_weights',weights);material.set_shader_parameter('dense_source_positions',positions);material.set_shader_parameter('dense_source_normals',normals);material.set_shader_parameter('dense_preview',true)
