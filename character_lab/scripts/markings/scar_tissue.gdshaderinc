// Original float tissue field; only sampled by explicit skin Scar styles 3/4.
uniform sampler2D paint_scar_tissue : filter_linear_mipmap, repeat_disable;
float scar_tissue_height(int style,float depth,float coverage,float healing,float detail,vec4 field){
 float shape=smoothstep(0.,1.,clamp(coverage,0.,1.));float tissue=(style==3?field.r:field.g)*2.-1.;
 return depth*shape*((style==3?.24:.14)+(style==3?.055:.07)*detail*tissue*(1.-healing*.35));
}
float scar_tissue_pigment(float detail,float healing,vec4 field){return 1.+(field.b-.5)*detail*.24*(1.-healing*.3);}
float scar_tissue_roughness(float base,float detail,float healing,vec4 field){return clamp(base+(field.a-.5)*detail*.20*(1.-healing*.5),0.,1.);}
