extends RefCounted
const C=preload('res://character_lab/scripts/accessories/components.gd')
static func limits(p:Dictionary)->Vector4:
 var width=float(p.panel_width)*.01;var height=float(p.panel_height)*.01
 var center=lerpf(height*.5+.06,1.-height*.5-.06,(float(p.panel_position)+1.)*.5)
 return Vector4(-width,width,center-height*.5,center+height*.5)
static func coordinates(count:int,start:float,end:float,extra:Array)->Array:
 var values=[]
 for i in count+1:values.append(lerpf(start,end,float(i)/count))
 values.append_array(extra);values.sort();var out=[]
 for value in values:
  if out.is_empty() or absf(float(value)-float(out[-1]))>.000001:out.append(float(value))
 if start>end:out.reverse()
 return out
static func subgrid(rows:Array,left:int,right:int,bottom:int,top:int,offset:float=0.)->Array:
 var out=[]
 for j in range(bottom,top+1):
  var row=PackedVector3Array()
  for i in range(left,right+1):row.append(rows[j][i]+Vector3.BACK*offset)
  out.append(row)
 return out
static func sample(rows:Array,us:Array,vs:Array,u:float,v:float)->Vector3:
 var i=0;var j=0
 while i<us.size()-2 and float(us[i+1])>u:i+=1
 while j<vs.size()-2 and float(vs[j+1])<v:j+=1
 var tx=(float(us[i])-u)/maxf(float(us[i])-float(us[i+1]),.000001);var ty=(v-float(vs[j]))/maxf(float(vs[j+1])-float(vs[j]),.000001)
 return rows[j][i].lerp(rows[j][i+1],tx).lerp(rows[j+1][i].lerp(rows[j+1][i+1],tx),ty)
static func build(rows:Array,us:Array,vs:Array,p:Dictionary,bone:int,detail:int)->Dictionary:
 var bounds=limits(p);var left=us.find(bounds.y);var right=us.find(bounds.x);var bottom=vs.find(bounds.z);var top=vs.find(bounds.w)
 # Exact inserted edges, four contiguous surrounding strips: no T-junctions.
 var grids=[]
 for range_ in [[0,left,0,vs.size()-1],[right,us.size()-1,0,vs.size()-1],[left,right,0,bottom],[left,right,top,vs.size()-1]]:
  grids.append({'rows':subgrid(rows,range_[0],range_[1],range_[2],range_[3]),'reverse':false})
 var body=C.shell_grids(grids,float(p.thickness)*.001,bone);var offset=(float(p.panel_offset)+(float(p.panel_thickness) if p.panel_style=='Solid plate' else float(p.panel_mesh_gauge)*.5))*.001;var patch=subgrid(rows,left,right,bottom,top,offset);var boundary=PackedVector3Array()
 for point in patch[0]:boundary.append(point)
 for j in range(1,patch.size()):boundary.append(patch[j][-1])
 for i in range(patch[-1].size()-2,-1,-1):boundary.append(patch[-1][i])
 for j in range(patch.size()-2,-1,-1):boundary.append(patch[j][0])
 var base_boundary=boundary.duplicate()
 for i in base_boundary.size():base_boundary[i]-=Vector3.BACK*offset
 var frame=C.merge([C.sweep(boundary,float(p.panel_frame_width)*.0005,bone,'Round',detail),C.shell_grid([base_boundary,boundary],minf(float(p.panel_frame_width)*.0003,.001),bone,true,true)]);var meshes=[]
 if p.panel_style=='Solid plate':meshes.append(C.shell_grid(patch,float(p.panel_thickness)*.001,bone,false))
 else:
  var spacing=float(p.panel_mesh_spacing)*.001;var gauge=float(p.panel_mesh_gauge)*.001
  var horizontal=maxi(2,mini(32,int(patch[0][0].distance_to(patch[0][-1])/spacing)));var vertical=maxi(2,mini(32,int(patch[0][0].distance_to(patch[-1][0])/spacing)))
  for axis in 2:
   var count=horizontal if axis==0 else vertical
   for k in range(1,count):
    var path=PackedVector3Array()
    for step in 9:
     var u=lerpf(bounds.y,bounds.x,float(k)/count if axis==0 else float(step)/8.);var v=lerpf(bounds.z,bounds.w,float(step)/8. if axis==0 else float(k)/count)
     path.append(sample(rows,us,vs,u,v)+Vector3.BACK*(offset+(gauge*.55 if axis==1 else 0.)))
    meshes.append(C.sweep(path,gauge*.5,bone,'Round',0))
 return {'Body':body,'Panel':C.merge(meshes),'PanelFrame':frame,'opening_center':sample(rows,us,vs,0.,(bounds.z+bounds.w)*.5)}
