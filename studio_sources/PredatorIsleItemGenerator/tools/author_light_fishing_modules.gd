extends SceneTree
const G=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd')
func add(r:Node3D,m:Mesh,n:String):
 var x=MeshInstance3D.new();x.name=n;x.mesh=m;r.add_child(x);x.owner=r;return x
func save(r:Node3D,id:String):
 var scene=PackedScene.new();scene.pack(r);ResourceSaver.save(scene,'res://studio_sources/PredatorIsleItemGenerator/assets/modules/light_fishing/'+id+'.tscn');r.free()
func radii(y:float)->Vector2:
 var rows=[Vector3(0,.43,.38),Vector3(.05,.46,.40),Vector3(.18,.50,.44),Vector3(.78,.46,.42),Vector3(.95,.36,.34),Vector3(1,.28,.27)]
 for i in range(rows.size()-1):
  if y<=rows[i+1].x:
   var t=(y-rows[i].x)/(rows[i+1].x-rows[i].x);return Vector2(lerpf(rows[i].y,rows[i+1].y,t),lerpf(rows[i].z,rows[i+1].z,t))
 return Vector2(.28,.27)
func wrapped_strip()->ArrayMesh:
 var vertices=[];var uv=[];var rings=[];var count=240
 for j in range(count+1):
  var t=float(j)/count;var a=t*TAU*5.5;var y=.055+t*.86;var row=[]
  for pair in [Vector2(-.058,0),Vector2(-.058,.004),Vector2(.058,.004),Vector2(.058,0)]:
   var edge_scale=1.0+.050*sin(a*7.0)+.027*sin(a*19.0+.5)
   var height=clampf(y+pair.x*edge_scale,.004,.987)
   var uneven=1.0+.018*(sin(a*3.0+height*5.0+41*.13)*.6+cos(a*5.0-height*3.0)*.4)
   var rr=radii(height)*uneven+Vector2.ONE*(.006+pair.y+.0015*sin(a*11.0))
   row.append(Vector3(cos(a)*rr.x,height,sin(a)*rr.y))
  rings.append(row)
 for j in range(count):
  for k in range(4):
   G._quad(vertices,uv,rings[j][k],rings[j+1][k],rings[j+1][(k+1)%4],rings[j][(k+1)%4],Vector2(float(j)/count,0),Vector2(float(j+1)/count,0),Vector2(float(j+1)/count,1),Vector2(float(j)/count,1))
 var side_count=vertices.size()
 for k in [1,2]:
  G._tri(vertices,uv,rings[0][0],rings[0][k],rings[0][k+1],Vector2.ZERO,Vector2.RIGHT,Vector2.ONE)
  G._tri(vertices,uv,rings[-1][0],rings[-1][k+1],rings[-1][k],Vector2.ZERO,Vector2.RIGHT,Vector2.ONE)
 var st=SurfaceTool.new();st.begin(Mesh.PRIMITIVE_TRIANGLES)
 for i in vertices.size():
  st.set_smooth_group(int(i/6)%4 if i<side_count else -1);st.set_uv(uv[i]);st.add_vertex(vertices[i])
 st.generate_normals();st.generate_tangents();st.index();return st.commit()
func _init():
 DirAccess.make_dir_recursive_absolute('res://studio_sources/PredatorIsleItemGenerator/assets/modules/light_fishing')
 var r:Node3D
 for cordage in [false,true]:
  r=Node3D.new();r.name='BoundTextileTorchHead'
  add(r,G.loft([Vector3(0,.43,.38),Vector3(.05,.46,.40),Vector3(.18,.50,.44),Vector3(.78,.46,.42),Vector3(.95,.36,.34),Vector3(1,.28,.27)],24,0,.018,41),'ContinuousFiberBundle')
  if cordage:
   var path=[]
   for j in range(289):
    var t=float(j)/288;var a=t*TAU*7;var y=.055+t*.87;var rr=radii(y)+Vector2.ONE*.012
    path.append(Vector3(cos(a)*rr.x,y,sin(a)*rr.y))
   add(r,G.tube(path,.022,8),'ContinuousCordCovering')
  else:add(r,wrapped_strip(),'ContinuousTextileCovering')
  save(r,'torch_head_cordage' if cordage else 'torch_head')
 r=Node3D.new();r.name='GuideExterior'
 var path=[]
 for j in range(33):
  var a=TAU*j/32;path.append(Vector3(sin(a),cos(a),0))
 add(r,G.tube(path,.115,8),'SmoothGuideRing')
 add(r,G.tube([Vector3(-.5,-.85,0),Vector3(-.45,-1.3,0),Vector3(0,-1.8,0)],.13,8),'SeatedGuideFoot')
 save(r,'line_guide')
 r=Node3D.new();r.name='HookVisualOnly';path=[]
 for j in range(25):
  var t=float(j)/24;var a=t*PI*1.45;path.append(Vector3(.5*sin(a),.5*cos(a),0))
 add(r,G.tube(path,.045,8),'RoundedJExterior');save(r,'hook_exterior')
 r=Node3D.new();r.name='ReelVisualOnly'
 # Compact gearbox shell, defined side cover and distinct spool exterior. Visual only.
 add(r,G.loft([Vector3(-.024,.015,.012),Vector3(-.020,.025,.020),Vector3(-.008,.027,.022),Vector3(.014,.025,.020),Vector3(.020,.020,.016)],24,0,0,0,3.4),'RoundedHousing')
 add(r,G.loft([Vector3(-.025,.019,.015),Vector3(-.023,.019,.015)],24),'HousingEndCover')
 add(r,G.pipe([Vector3(0,.020,0),Vector3(0,.043,0)],.021,.005,32),'RecessedSpool')
 add(r,G.pipe([Vector3(0,.022,0),Vector3(0,.024,0)],.025,.010,32),'SpoolRearFlange')
 add(r,G.pipe([Vector3(0,.041,0),Vector3(0,.044,0)],.025,.010,32),'SpoolFrontFlange')
 add(r,G.pipe([Vector3(0,.025,0),Vector3(0,.040,0)],.022,.002,32),'WoundLinePack')
 add(r,G.loft([Vector3(.038,.006,.006),Vector3(.044,.007,.007),Vector3(.046,.006,.006)],20),'SpoolDragCap')
 add(r,G.tube([Vector3(0,-.02,0),Vector3(0,-.045,.008),Vector3(0,-.055,.031)],.005,10),'ReelStem')
 add(r,G.tube([Vector3(.022,-.004,0),Vector3(.038,-.004,0),Vector3(.045,.012,0)],.0028,8),'CrankExterior')
 add(r,G.loft([Vector3(.008,.004,.005),Vector3(.010,.006,.007),Vector3(.027,.006,.007),Vector3(.030,.004,.005)],16),'CrankKnob').position.x=.045
 save(r,'reel_exterior');print('LIGHT_FISHING_MODULES_AUTHORED');quit()
