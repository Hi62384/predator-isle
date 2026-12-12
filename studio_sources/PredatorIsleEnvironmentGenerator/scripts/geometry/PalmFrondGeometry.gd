extends RefCounted
## Curved connected rachises with paired, narrow folded leaflets. No broad fan.
const G=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/BotanicalGeometry.gd")
static func build(wood: Dictionary, leaf: Dictionary, top: Vector3, p: Dictionary, size: float, q: int, rng: RandomNumberGenerator, dead: bool) -> Dictionary:
	var count: int=[10,16,20][q]
	var length: float=float(p.get("palm_frond_length",4.0))*size
	var width_ratio: float=float(p.get("palm_frond_width_ratio",.28))
	var pairs: int=[14,24,32][q]
	var max_length:=0.0
	for i in count:
		var angle:=float(i)*2.399963+rng.randf_range(-.10,.10)
		var radial:=Vector3(cos(angle),0,sin(angle))
		var across:=Vector3(-sin(angle),0,cos(angle))
		var l:=length*rng.randf_range(.85,1.10)
		max_length=maxf(max_length,l)
		var rise:=lerpf(.16,.95,float(i%4)/3.0)
		var points:=PackedVector3Array()
		for j in range(9):
			var t:=float(j)/8
			points.append(top+radial*l*t+Vector3.UP*l*(rise*t-.70*t*t))
		G.tube(wood,points,G.tapered_radii(l*.006,9,.07),4,0,0,false)
		if dead:continue
		for j in pairs:
			var t:=lerpf(.14,.97,float(j)/maxi(1,pairs-1))
			var segment:=mini(int(t*8),7)
			var anchor: Vector3=points[segment].lerp(points[segment+1],t*8-segment)
			var envelope:=pow(sin(t*PI),.65)
			for side in [-1,1]:
				var span:=l*width_ratio*.5*envelope*rng.randf_range(.91,1.09)
				var tip: Vector3=anchor+across*side*span+radial*span*.27-Vector3.UP*span*(.30+t*.4)
				var middle: Vector3=anchor.lerp(tip,.50)+Vector3.UP*span*.12
				var blade:=PackedVector3Array([anchor,middle,tip])
				G.ribbon(leaf,blade,PackedFloat32Array([span*.012,span*.045,.0006*size]),float(side)*.16)
	return {"fronds":count,"leaflet_pairs_per_frond":pairs,"maximum_frond_length_m":max_length,"frond_width_ratio":width_ratio,"leaflet_roots":"exact parametric rachis positions"}
