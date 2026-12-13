extends RefCounted
const C=preload('res://character_lab/scripts/accessories/components.gd')
static func build(item:Dictionary,fit:Dictionary,parts:Array=[])->Dictionary:
 var out={};var detail=int(item.detail);var steps=[32,48,64][detail]
 for side in (['Left','Right'] if item.symmetrical else [item.side]):
  var p:Dictionary=item.parameters.duplicate();p.merge(item.side_parameters.get(side.to_lower(),{}),true)
  var toe=item.family=='Toe rings';var names=['Big','Second','Middle','Fourth','Little'] if toe else ['Thumb','Index','Middle','Ring','Little'];var key=str(names.find(p.toe if toe else p.finger)+1)+side.left(1);var anchors:Dictionary=fit.toes if toe else fit.fingers
  if not anchors.has(key):continue
  var finger:Dictionary=anchors[key];var center:Vector3=finger.a.lerp(finger.b,float(p.toe_position if toe else p.finger_position));var axis:Vector3=(finger.b-finger.a).normalized();var bone=int(finger.bone);var x=axis.cross(Vector3.UP).normalized()
  if x.length_squared()<.1:x=axis.cross(Vector3.RIGHT).normalized()
  var y=axis.cross(x).normalized();var path=PackedVector3Array();var directions=PackedVector3Array();var groups={'Band':[],'Setting':[],'Stones':[],'Prongs':[]}
  for i in steps+1:
   var angle=TAU*i/steps;var direction=x*cos(angle)+y*sin(angle);var hit:Dictionary=fit.query.intersect_segment(center,center+direction*.025)
   if hit.is_empty():hit=fit.query.intersect_segment(center+direction*.025,center)
   var radius=(hit.position-center).length() if not hit.is_empty() else .008
   path.append(center+direction*(radius+float(p.diameter)*.0005));directions.append(direction)
  var width=float(p.band_width)*.001;var thickness=float(p.band_thickness)*.001
  if parts.is_empty() or 'Band' in parts:
   var st=SurfaceTool.new();st.begin(Mesh.PRIMITIVE_TRIANGLES)
   # Closed sectional band: retain the fitted inner contour and rounded outer crown.
   var rows=8
   for i in steps:
    for j in rows:
     for corner in [[0,0],[1,1],[1,0],[0,0],[0,1],[1,1]]:
      var k=i+corner[0];var ring=(j+corner[1])%rows;var angle=TAU*ring/rows;var axial=cos(angle)*width*.5;var radial=(sin(angle)*.5+.5)*thickness
      if p.cross_section=='Flat':radial=thickness if sin(angle)>0 else 0.
      elif p.cross_section=='Grooved' and sin(angle)>0:radial*=1.-.35*exp(-pow(axial/maxf(width*.18,.0001),2.))
      radial+=float(p.crown)*thickness*.35*maxf(0.,sin(angle))
      st.set_uv(Vector2(float(k)/steps,float(ring)/rows));st.set_bones(PackedInt32Array([bone,0,0,0]));st.set_weights(PackedFloat32Array([1.,0.,0.,0.]));st.add_vertex(path[k]+axis*axial+directions[k]*radial)
   st.generate_normals();st.generate_tangents();st.index();groups.Band.append(st.commit())
  var top=0
  for i in steps:
   if (path[i].y>path[top].y if toe else path[i].z<path[top].z):top=i
  var normal=directions[top];var base=path[top]+normal*(thickness+float(p.setting_height)*.001)
  var orient=Basis(axis.cross(normal).normalized(),axis,normal).orthonormalized()
  if p.setting and (parts.is_empty() or 'Setting' in parts):
   var size_=float(p.setting_size)*.0005;var rim=PackedVector3Array()
   for i in 33:
    var angle=TAU*i/32.;var u=cos(angle);var v=sin(angle)
    if p.setting_shape in ['Square','Signet']:u=signf(u)*pow(absf(u),.3);v=signf(v)*pow(absf(v),.3)
    rim.append(base+orient*Vector3(u*size_,v*size_*(1.35 if p.setting_shape=='Oval' else 1.),0))
   # The oriented surface is authored in its local plane then transformed.
   var local_rim=PackedVector3Array()
   for point in rim:local_rim.append(orient.inverse()*(point-base))
   var mesh=C.sheet(local_rim,Vector3.ZERO,.0015,.0005,bone);groups.Setting.append(_transform(mesh,Transform3D(orient,base)))
  if p.gems:
   var size_=float(p.gem_size)*.0005;var count=int(p.gem_count)
   for i in count:
    var a=TAU*(float(top)/steps+float(p.gem_offset)+(i-(count-1)*.5)*size_*2.2/maxf((base-center).length(),.001)/TAU);var direction=x*cos(a)+y*sin(a);var gem_center=center+direction*((base-center).length()+size_*.45)
    if parts.is_empty() or 'Stones' in parts:
     var radii=Vector3(size_,size_*(1.35 if p.gem_shape=='Oval' else 1.),size_*.65);groups.Stones.append(_transform(C.ellipsoid(Vector3.ZERO,radii,bone,detail if p.gem_shape=='Cabochon' else 0),Transform3D(orient,gem_center)))
    if p.prongs and (parts.is_empty() or 'Prongs' in parts):
     for j in 4:
      var a2=TAU*j/4.;var offset=orient*Vector3(cos(a2)*size_,sin(a2)*size_,0)
      groups.Prongs.append(C.sweep(PackedVector3Array([gem_center+offset-normal*size_*.7,gem_center+offset*.9+normal*size_*.25]),.00045,bone,'Round',detail))
  for part in groups:
   if not parts.is_empty() and not part in parts:continue
   out[part+'_'+side]=C.merge(groups[part]) if not groups[part].is_empty() else null
 return out
static func _transform(mesh:ArrayMesh,transform:Transform3D)->ArrayMesh:
 var st=SurfaceTool.new();st.begin(Mesh.PRIMITIVE_TRIANGLES);st.append_from(mesh,0,transform);var result=st.commit()
 if result.surface_get_arrays(0)[Mesh.ARRAY_INDEX]==mesh.surface_get_arrays(0)[Mesh.ARRAY_INDEX]:load('res://character_lab/scripts/accessories/shell_lods.gd').propagate(mesh,result)
 return result
