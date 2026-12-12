shader_type spatial;
render_mode unshaded, cull_back, depth_draw_always;
uniform sampler2DArray paint_pool : filter_linear_mipmap, repeat_disable;
uniform int paint_lookup[512];
uniform int selected_layer=0;
void fragment(){
 vec2 tile=floor(clamp(UV,vec2(0.),vec2(.999999))*8.);int id=selected_layer*64+int(tile.y)*8+int(tile.x);int slot=paint_lookup[id];
 vec4 p=vec4(0.);
 if(slot>=0)p=textureGrad(paint_pool,vec3(fract(UV*8.),float(slot)),dFdx(UV*8.),dFdy(UV*8.));
 ALBEDO=p.rgb/max(p.a,.001);ALPHA=p.a;
}
