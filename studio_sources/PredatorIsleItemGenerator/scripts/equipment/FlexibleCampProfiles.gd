extends RefCounted
## Cloth assemblies with geometrically continuous cloth and supported ties.
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
static func supports(id:String)->bool:return id in ["tent","tarp_shelter","bedroll"]
static func p(c:Dictionary,k:String,d:float)->float:return float(c.get("parameters",{}).get(k,d))
static func piece(root:Node3D,mesh:Mesh,label:String,c:Dictionary,key:String="body",fixed:String="")->MeshInstance3D:
	var mid:String=fixed if fixed!="" else str(c.get("materials",{}).get(key,"heavy_fabric" if key=="body" else "woven_rope"))
	var node:=G.mesh_node(root,mesh,label,M.make(mid,float(c.get("condition",1)),int(c.get("seed",0))),mid)
	return node
static func fabric(root:Node3D,vertices:Array,uv:Array,label:String,c:Dictionary)->MeshInstance3D:
	var n:=piece(root,G._mesh(vertices,uv,true),label,c)
	var area:=0.0
	for i in range(0,vertices.size(),3):area+=(vertices[i+1]-vertices[i]).cross(vertices[i+2]-vertices[i]).length()*.5
	n.set_meta("volume_m3",area*.0015)
	n.set_meta("fabric_area_m2",area)
	n.material_override=n.material_override.duplicate();n.material_override.cull_mode=BaseMaterial3D.CULL_DISABLED
	return n
static func generate(root:Node3D,c:Dictionary,id:String)->void:
	if id=="bedroll":bedroll(root,c)
	else:shelter(root,c,id)
static func roof_point(sign_value:float,u:float,t:float,w:float,l:float,h:float,seed_value:float)->Vector3:
	var sag:=.040*sin(u*PI)*sin(t*PI)+.020*u*sin(t*PI)
	var folds:=.006*sin(u*TAU*3+t*TAU*2+seed_value)*sin(u*PI)*sin(t*PI)
	return Vector3(sign_value*w*.5*u,h*(1-u)+.08*u-sag+folds,(t-.5)*l)
static func shelter(root:Node3D,c:Dictionary,id:String)->void:
	var l:=p(c,"length",2);var w:=p(c,"width",1.2);var h:=p(c,"height",1.1);var seed_value:=float(int(c.get("seed",0))%100)*.17
	var rows:=16+clampi(int(c.get("lod",1)),0,2)*4;var cols:=12;var vertices:Array=[];var uv:Array=[]
	for sign_value in [-1.0,1.0]:
		for j in range(rows):
			for i in range(cols):
				var u:=float(i)/cols;var v:=float(i+1)/cols;var t:=float(j)/rows;var q:=float(j+1)/rows
				var a:=roof_point(sign_value,u,t,w,l,h,seed_value);var b:=roof_point(sign_value,u,q,w,l,h,seed_value);var cc:=roof_point(sign_value,v,q,w,l,h,seed_value);var d:=roof_point(sign_value,v,t,w,l,h,seed_value)
				if sign_value<0:G._quad(vertices,uv,a,b,cc,d,Vector2(u,t),Vector2(u,q),Vector2(v,q),Vector2(v,t))
				else:G._quad(vertices,uv,d,cc,b,a,Vector2(v,t),Vector2(v,q),Vector2(u,q),Vector2(u,t))
	for i in range(uv.size()):uv[i]*=Vector2(Vector2(w*.5,h).length(),l)
	fabric(root,vertices,uv,"FabricCanopy",c)
	var contacts:Array=[]
	# The roof is held by two vertical end posts and a continuous ridge.
	for z in [-l*.5,l*.5]:
		var pole:=piece(root,G.tube([Vector3(0,.005,z),Vector3(0,h,z)],.017,12),"SupportPole"+str(z),c,"fittings","hardwood")
		contacts.append({"id":"ridge_post_"+str(z),"point":[0,h,z],"target_path":str(pole.name),"max_gap_m":.001})
	piece(root,G.tube([Vector3(0,h-.012,-l*.5-.018),Vector3(0,h-.012,l*.5+.018)],.013,12),"RidgePole",c,"fittings","hardwood")
	# Sewn perimeter welts follow the deformed cloth, never straight floating rods.
	for side in [-1.0,1.0]:
		var edge:Array=[]
		for j in range(rows+1):edge.append(roof_point(side,1,float(j)/rows,w,l,h,seed_value))
		piece(root,G.tube(edge,.0028,6),"CanopyHem"+str(side),c)
		for endpoint in [0.0,1.0]:
			var seam:Array=[]
			for j in range(13):seam.append(roof_point(side,float(j)/12,endpoint,w,l,h,seed_value))
			piece(root,G.tube(seam,.003,6),"CanopyEndSeam"+str(side)+str(endpoint),c)
			var corner:=roof_point(side,1,endpoint,w,l,h,seed_value)
			var stake:=Vector3(corner.x+side*.34,.012,corner.z+(.26 if endpoint>0 else -.26))
			var rope:Array=[]
			for j in range(13):
				var t:=float(j)/12;var at:=corner.lerp(stake,t);at.y-=.010*sin(t*PI);rope.append(at)
			var line:=piece(root,G.tube(rope,.0035,6),"GuyLine"+str(side)+str(endpoint),c,"fittings")
			var peg:=piece(root,G.tube([stake+Vector3(0,-.012,0),stake+Vector3(side*.018,.08,.015)],.009,10),"GroundPeg"+str(side)+str(endpoint),c,"fittings","hardwood")
			contacts.append({"id":"rope_cloth_"+str(line.name),"point":[corner.x,corner.y,corner.z],"target_path":"FabricCanopy","max_gap_m":.001})
			contacts.append({"id":"rope_peg_"+str(line.name),"point":[stake.x,stake.y,stake.z],"target_path":str(peg.name),"max_gap_m":.012})
	if id=="tent":
		# Overlapping back curtains; slightly parted, folded entrance at the front.
		for sign_z in [-1.0,1.0]:
			for side in [-1.0,1.0]:
				var vv:Array=[];var tt:Array=[]
				for j in range(12):
					for i in range(12):
						var quad:Array=[]
						for off in [Vector2(0,0),Vector2(0,1),Vector2(1,1),Vector2(1,0)]:
							var u:float=(i+off.x)/12;var v:float=(j+off.y)/12
							var inner:float=side*.075 if sign_z>0 else -side*.020
							var x:float=lerpf(side*w*.5,inner,u)*(1-v)
							var y:float=.08+(h-.08)*v-.015*sin(u*PI)*sin(v*PI)
							var z:float=sign_z*l*.5+sign_z*.018*sin(u*PI*3)*sin(v*PI)
							quad.append(Vector3(x,y,z))
						G._quad(vv,tt,quad[0],quad[1],quad[2],quad[3],Vector2(float(i)/12,float(j)/12),Vector2(float(i)/12,float(j+1)/12),Vector2(float(i+1)/12,float(j+1)/12),Vector2(float(i+1)/12,float(j)/12))
				for k in range(tt.size()):tt[k]*=Vector2(w*.5,h)
				fabric(root,vv,tt,"EntranceFlap"+str(sign_z)+str(side),c)
	root.set_meta("intended_contacts",contacts)
static func bedroll(root:Node3D,c:Dictionary)->void:
	var l:=p(c,"length",2);var w:=p(c,"width",1.2);var path:Array=[];var normals:Array=[];var radius:=.11+l*.015;var center_z:=-l*.28;var center_y:=radius+.022
	for j in range(25):
		var t:=float(j)/24;path.append(Vector3(0,.022,lerpf(l*.5,center_z,t)));normals.append(Vector3.UP)
	for j in range(1,81):
		var t:=float(j)/80;var angle:=-TAU*1.55*t;var rr:=lerpf(radius,.035,t)
		path.append(Vector3(0,center_y-rr*cos(angle),center_z+rr*sin(angle)))
		var tangent:Vector3=path[-1]-path[-2];normals.append(Vector3(0,-tangent.z,tangent.y).normalized())
	var rows:=path.size();var cols:=10;var grids:Array=[];var vv:Array=[];var uv:Array=[]
	for layer in [0,1]:
		var grid:Array=[]
		for j in range(rows):
			var row:Array=[]
			for i in range(cols+1):
				var t:=float(i)/cols;var fold:=.0025*sin(t*TAU*3+j*.25)*sin(t*PI)
				row.append(path[j]+Vector3((t-.5)*w,0,0)+normals[j]*(fold-(.010 if layer else 0.0)))
			grid.append(row)
		grids.append(grid)
	for layer in [0,1]:
		for j in range(rows-1):
			for i in range(cols):
				var a:Vector3=grids[layer][j][i];var b:Vector3=grids[layer][j+1][i];var cc:Vector3=grids[layer][j+1][i+1];var d:Vector3=grids[layer][j][i+1]
				if layer==0:G._quad(vv,uv,a,b,cc,d,Vector2(float(i)/cols,float(j)/rows),Vector2(float(i)/cols,float(j+1)/rows),Vector2(float(i+1)/cols,float(j+1)/rows),Vector2(float(i+1)/cols,float(j)/rows))
				else:G._quad(vv,uv,d,cc,b,a,Vector2(float(i+1)/cols,float(j)/rows),Vector2(float(i+1)/cols,float(j+1)/rows),Vector2(float(i)/cols,float(j+1)/rows),Vector2(float(i)/cols,float(j)/rows))
	var border:Array=[]
	for i in range(cols+1):border.append(Vector2i(i,0))
	for j in range(1,rows):border.append(Vector2i(cols,j))
	for i in range(cols-1,-1,-1):border.append(Vector2i(i,rows-1))
	for j in range(rows-2,0,-1):border.append(Vector2i(0,j))
	for j in range(border.size()):
		var a:Vector2i=border[j];var b:Vector2i=border[(j+1)%border.size()]
		G._quad(vv,uv,grids[0][b.y][b.x],grids[1][b.y][b.x],grids[1][a.y][a.x],grids[0][a.y][a.x],Vector2(0,0),Vector2(0,1),Vector2(1,1),Vector2(1,0))
	var distances:Array=[0.0]
	for j in range(1,rows):distances.append(distances[-1]+path[j].distance_to(path[j-1]))
	for i in range(uv.size()):uv[i]=Vector2(uv[i].x*w,distances[clampi(int(round(uv[i].y*rows)),0,rows-1)])
	var blanket:=piece(root,G._mesh(vv,uv,true),"ContinuousRolledBlanketBody",c)
	blanket.set_meta("volume_m3",float(distances[-1])*w*.003)
	blanket.set_meta("visual_loft_thickness_m",.010)
	blanket.set_meta("material_shell_thickness_m",.003)
	for side in [0,cols]:
		var seam:Array=[]
		for j in range(rows):seam.append(grids[0][j][side])
		piece(root,G.tube(seam,.0022,6),"BlanketEdgeSeam"+str(side),c)
	# Loose ties rest on the unrolled blanket rather than intersecting the spiral.
	for x in [-w*.28,w*.28]:
		var cord:Array=[]
		for j in range(21):
			var t:=float(j)/20;cord.append(Vector3(x+sin(t*TAU)*.025,.026,l*.15+t*.32))
		piece(root,G.tube(cord,.003,6),"BlanketTieCord"+str(x),c,"fittings")
	root.set_meta("intended_contacts",[{"id":"blanket_spiral_continuity","point":[0,.022,center_z],"target_path":"ContinuousRolledBlanketBody","max_gap_m":.003}])
