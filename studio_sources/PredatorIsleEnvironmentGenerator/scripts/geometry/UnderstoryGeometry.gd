extends RefCounted
## Original continuous curved surfaces for ground vegetation; no tiny detached leaf chips.
const G=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/BotanicalGeometry.gd")
static func material(kind:String, tint:Color=Color.WHITE) -> Dictionary:
	return {"color":tint,"albedo_texture_path":"res://studio_sources/PredatorIsleEnvironmentGenerator/assets/understory/"+kind+"_albedo.png","double_sided":true,"alpha_scissor":.4,"roughness":.86,"normal_strength":0.0,"atlas":true}
static func generate(name:String, form:String,p:Dictionary,dna:Dictionary,h:float,size:float,q:int,rng:RandomNumberGenerator) -> Dictionary:
	var leaf_kind: String="monstera" if "monstera" in name else ("rosette" if form in ["agave","succulent"] else "leaf")
	if form=="grass":leaf_kind="grass"
	if "moss" in name or form in ["moss","ground_cover"]:leaf_kind="moss"
	var tint:=Color.WHITE
	if G.has_any(name,["dry","dead","yellow","savanna"]):tint=Color(1.65,1.18,.63)
	if G.has_any(name,["frost","snow"]):tint=Color(1.4,1.35,1.35)
	var leaf=G.part("curved_living_surfaces",material(leaf_kind,tint))
	var leaf_scale:float=clampf(float(p.get("leaf_size",.28))/.28,.35,2)
	var stem=G.part("attached_stems",G.biological_material(Color(.20,.22,.09),"fiber"))
	var fruit=G.part("berry_clusters",G.biological_material(Color(.22,.025,.06),"smooth",.6))
	if leaf_kind=="moss":_moss(leaf,h,size,q,rng)
	elif form=="grass":_grass(leaf,p,h,size,q,rng)
	elif form=="shrub":_shrub(leaf,stem,fruit,name,p,h,size,q,rng,dna,leaf_scale)
	elif form in ["agave","succulent"]:_rosette(leaf,h,size,q,rng,leaf_scale)
	else:_broadleaf(leaf,stem,name,h,size,q,rng,leaf_scale)
	var min_y:float=INF
	for part in [leaf,stem,fruit]:
		for v in part.vertices:min_y=minf(min_y,v.y)
	if is_finite(min_y) and absf(min_y)>.000001:
		for part in [leaf,stem,fruit]:
			for i in part.vertices.size():part.vertices[i].y-=min_y
	return {"parts":G.clean_parts([leaf,stem,fruit]),"components":[],"metadata":{"growth_form":form,"placement":"ground","lod_quality":q,"construction":"curved attached blades and coherent plant architecture","generator_version":"understory-096","wind_response":float(p.get("wind_response",.65))}}

# Curved blade grid. The transverse fold is geometry, and the tip is tapered.
static func blade(part:Dictionary,base:Vector3,dir:Vector3,length:float,width:float,arch:float,roll:float,rows:int=6,columns:int=2,thickness:float=0.0) -> void:
	var forward:=dir.normalized();var side:=Vector3.UP.cross(forward).normalized()
	if side.length_squared()<.2:side=Vector3.RIGHT
	side=side.rotated(forward,roll);var up:=forward.cross(side).normalized()
	if up.y<0:up=-up
	var start:int=part.vertices.size();var stride:=columns+1
	for underside in range(2 if thickness>0 else 1):
		for j in range(rows+1):
			var t:=float(j)/rows
			var center:=base+forward*length*t+Vector3.UP*arch*sin(PI*t)-Vector3.UP*length*.13*t*t
			var w:=width*(.09+.91*pow(maxf(0,sin(PI*t)),.65))*(1.0-.92*pow(t,12))
			if thickness>0 and (j==0 or j==rows):w=0.0
			for k in range(columns+1):
				var s:=float(k)/columns*2.0-1.0
				var fold:float=w*.16*(1.0-s*s)
				var thick:float=thickness*sin(PI*t)*(1.0-s*s)
				var pos:=center+side*w*s+up*(fold+thick*(1.0 if underside==0 else -1.0))
				var along:Vector3=forward*length+Vector3.UP*(arch*PI*cos(PI*t)-length*.26*t)
				var across:Vector3=side*w-up*(w*.32*s+thickness*sin(PI*t)*2*s*(1.0 if underside==0 else -1.0))
				var normal:=along.cross(across).normalized()*(1.0 if underside==0 else -1.0)
				if normal.length_squared()<.5:normal=up*(1.0 if underside==0 else -1.0)
				G.vertex(part,pos,normal,Vector2(float(k)/columns,1.0-t))
		var offset:=start+underside*(rows+1)*stride
		for j in rows:
			for k in columns:G.quad(part,offset+j*stride+k,offset+(j+1)*stride+k,offset+(j+1)*stride+k+1,offset+j*stride+k+1)

static func _grass(leaf:Dictionary,p:Dictionary,h:float,size:float,q:int,rng:RandomNumberGenerator) -> void:
	var count:int=clampi(int(float(p.get("blade_count",28))*3.5)+q*18,45,[70,120,170][q])
	var radius:float=size*.18
	for i in count:
		var a:float=rng.randf()*TAU;var r:float=sqrt(rng.randf())*radius
		var base:=Vector3(cos(a)*r,0,sin(a)*r)
		var length:float=h*rng.randf_range(.65,1.28)
		var direction:=Vector3(cos(a)*rng.randf_range(.2,.65),1.0,sin(a)*rng.randf_range(.2,.65)).normalized()
		var w:float=clampf(float(p.get("blade_width",.035))*.18,.003,.014)*size
		blade(leaf,base,direction,length,w, length*(.025+.08*float(p.get("blade_curvature",.4))),a*.13,3+q,2)

static func _moss(leaf:Dictionary,h:float,size:float,q:int,rng:RandomNumberGenerator) -> void:
	var sides:int=24+q*8;var rings:int=5+q*2;var radius:float=size*.36
	var center:int=G.vertex(leaf,Vector3(0,h*.45,0),Vector3.UP,Vector2(.5,.5));var starts:Array[int]=[]
	for j in range(1,rings+1):
		starts.append(leaf.vertices.size());var t:=float(j)/rings
		for k in sides:
			var a:=TAU*k/sides;var r:=radius*t*(1+.10*sin(a*5)+.06*cos(a*3))
			var yy:=h*.45*pow(maxf(0,1-t*t),.6)+h*.12*sin(a*9+t*8)*sin(PI*t)
			G.vertex(leaf,Vector3(cos(a)*r,yy,sin(a)*r),Vector3(cos(a)*t*.18,1,sin(a)*t*.18),Vector2(.5+cos(a)*t*.5,.5+sin(a)*t*.5))
	for k in sides:G.face(leaf,center,starts[0]+k,starts[0]+(k+1)%sides)
	for j in range(rings-1):
		for k in sides:G.quad(leaf,starts[j]+k,starts[j+1]+k,starts[j+1]+(k+1)%sides,starts[j]+(k+1)%sides)
	for i in range(45+q*25):
		var a:=rng.randf()*TAU;var t:=sqrt(rng.randf())*.94;var r:=radius*t*(1+.10*sin(a*5)+.06*cos(a*3))
		var yy:=h*.45*pow(maxf(0,1-t*t),.6)+h*.12*sin(a*9+t*8)*sin(PI*t)
		for k in 3:
			var b:=a+k*TAU/3;blade(leaf,Vector3(cos(a)*r,yy,sin(a)*r),Vector3(cos(b)*.45,1,sin(b)*.45),size*rng.randf_range(.015,.032),size*.004,.005,b,2,2)

static func _rosette(leaf:Dictionary,h:float,size:float,q:int,rng:RandomNumberGenerator,leaf_scale:float) -> void:
	for i in range(14+q*5):
		var a:=i*2.399963;var t:=float(i)/(14+q*5)
		var length:float=h*lerpf(.95,.38,t)*rng.randf_range(.9,1.08)
		var direction:=Vector3(cos(a)*(1-t*.75),.32+t*1.2,sin(a)*(1-t*.75)).normalized()
		blade(leaf,Vector3.UP*.015*size,direction,length,size*lerpf(.10,.047,t)*leaf_scale,length*.08,0,5+q,4,size*.012)

static func _broadleaf(leaf:Dictionary,stem:Dictionary,name:String,h:float,size:float,q:int,rng:RandomNumberGenerator,leaf_scale:float) -> void:
	for i in range(5+q*2):
		var a:=i*2.399963;var stalk:float=h*rng.randf_range(.5,1.1)
		var path:=G.curved_path(Vector3.ZERO,Vector3(cos(a)*.32,1,sin(a)*.32),stalk,Vector3(cos(a),0,sin(a))*stalk*.12,4,a)
		G.tube(stem,path,G.tapered_radii(size*.012,path.size(),.45),5,a,0)
		var direction:=Vector3(cos(a),rng.randf_range(-.05,.3),sin(a)).normalized()
		blade(leaf,path[-1],direction,stalk*.80*leaf_scale,stalk*.25*leaf_scale,stalk*.10,rng.randf_range(-.2,.2),7+q,6)

static func _shrub(leaf:Dictionary,stem:Dictionary,fruit:Dictionary,name:String,p:Dictionary,h:float,size:float,q:int,rng:RandomNumberGenerator,dna:Dictionary,leaf_scale:float) -> void:
	stem.material=G.biological_material(Color(.22,.16,.08),"bark")
	# Preserve the berry bush architecture and all attached fruit/leaf instances.
	# Far-field tessellation belongs in tiny tubes, folded blades and berries.
	var low_berry:bool=q==0 and "berry" in name
	var branches:int=clampi(int(p.get("branch_count",7)),4,[4,5,7][q])
	for i in branches:
		var a:=i*2.399963;var direction:=Vector3(cos(a)*.65,.8,sin(a)*.65).normalized();var length:float=h*rng.randf_range(.6,1)
		var path:=G.curved_path(Vector3.ZERO,direction,length,Vector3(cos(a),0,sin(a))*length*.20,4,a)
		G.tube(stem,path,G.tapered_radii(size*.02,path.size(),.10),4 if low_berry else 5,a,0)
		for j in range(1,5):
			var at:Vector3=path[j];var td:=Vector3(cos(a+j*1.8),.45,sin(a+j*1.8)).normalized()
			var twig:=PackedVector3Array([at,at+td*length*.13,at+td*length*.26])
			G.tube(stem,twig,G.tapered_radii(size*.005,3,.20),3 if low_berry else 4,0,0)
			var leaf_count:int=4+q*2
			for k in range(leaf_count):
				if rng.randf()<float(dna.get("damage",0))*.7:continue
				var t:float=float(k+1)/(leaf_count+1);var base:Vector3=at.lerp(twig[-1],t)
				var side:float=1 if k%2==0 else -1
				var ld:=td.rotated(Vector3.UP,side*.9)+Vector3.UP*.2
				blade(leaf,base,ld,size*rng.randf_range(.19,.28)*leaf_scale,size*.073*leaf_scale,size*.025,side*.2,2 if low_berry else 3+q,2)
			if "berry" in name:
				for k in 2:
					var c:Vector3=twig[-1]+Vector3(cos(k*3+a),-.012,sin(k*3+a))*size*.022
					G.radial_profile(fruit,c,[Vector2(0,-.018*size),Vector2(.018*size,-.009*size),Vector2(.02*size,.007*size),Vector2(0,.020*size)],3 if low_berry else 6,a,0)
