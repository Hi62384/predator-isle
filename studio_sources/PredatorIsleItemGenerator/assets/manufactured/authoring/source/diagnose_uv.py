import bpy,sys,json
bpy.ops.wm.open_mainfile(filepath=sys.argv[-1]);bad=[]
for o in bpy.data.objects:
 if o.type!='MESH':continue
 for uv in o.data.uv_layers:
  for f in o.data.polygons:
   pts=[uv.data[i].uv for i in f.loop_indices];a=abs(sum(pts[j].x*pts[(j+1)%len(pts)].y-pts[(j+1)%len(pts)].x*pts[j].y for j in range(len(pts))))*.5
   if a<1e-12:bad.append({'mesh':o.name,'uv':uv.name,'face':f.index,'normal':list(f.normal),'area':f.area,'uv_area':a,'material':o.data.materials[f.material_index].name})
print(json.dumps(bad,indent=2))
