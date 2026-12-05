uniform sampler2D cave_ground_height : filter_nearest, repeat_disable;
uniform sampler2D cave_ground_lookup : filter_nearest, repeat_disable;
uniform int cave_ground_lookup_size = 0;

bool dry_cave_ground(vec3 position) {
    if(cave_ground_lookup_size<=0)return false;
    ivec2 cell=ivec2(floor(position.xz/64.0));
    uint hash=(uint(cell.x)*2376512323u)^(uint(cell.y)*2891336453u);
    for(uint probe=0u;probe<16u;probe++) {
        int slot=int((hash+probe)&uint(cave_ground_lookup_size-1));
        vec4 entry=texelFetch(cave_ground_lookup,ivec2(slot,0),0);
        if(entry.a<0.5)return false;
        if(all(equal(ivec2(entry.xy),cell))) {
            int index=int(entry.z);
            ivec2 offset=ivec2(index%32,index/32)*8;
            ivec2 local=ivec2(floor((position.xz-vec2(cell)*64.0)/8.0));
            return texelFetch(cave_ground_height,offset+clamp(local,ivec2(0),ivec2(7)),0).r>position.y;
        }
    }
    return false;
}
