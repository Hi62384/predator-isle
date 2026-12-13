"""Handgun-specific measured grain orientation; preserves BakeAtlas and all geometry."""
from math import sin,cos,radians
from lane_handguns_realism import finish as base_finish

def finish(w,notes):
    record=base_finish(w,notes);a=radians(16);c=cos(a);s=sin(a)
    for ob in w.collection.objects:
        if ob.type!='MESH':continue
        uv=ob.data.uv_layers.active
        for p in ob.data.polygons:
            if not any(t in ob.data.materials[p.material_index].name.lower() for t in ('walnut','wood')):continue
            n=p.normal
            for li in p.loop_indices:
                v=ob.matrix_world@ob.data.vertices[ob.data.loops[li].vertex_index].co
                if abs(n.x)>=max(abs(n.y),abs(n.z)):
                    uv.data[li].uv=((v.y*c+v.z*s)/.042,(v.z*c-v.y*s)/.125)
                elif abs(n.z)>=abs(n.y):uv.data[li].uv=(v.x/.042,v.y/.125)
                else:uv.data[li].uv=(v.x/.042,v.z/.125)
    return record
