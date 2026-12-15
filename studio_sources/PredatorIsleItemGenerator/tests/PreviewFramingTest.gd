extends SceneTree
const V=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/ui/ItemViewer.gd")
func _init()->void:call_deferred("run")
func run()->void:
	var failures:Array[String]=[]
	var cases:int=0
	for size:Vector3 in [Vector3(.08,2.1,.05),Vector3(2.0,.15,.2),Vector3(.12,.15,2.4),Vector3(2.0,.10,2.5),Vector3(.08,.12,.09),Vector3(1,1,1)]:
		var box:=AABB(-size*.5,size)
		for aspect:float in [.65,1.0,1.5,2.4]:
			for angles:Vector2 in [Vector2(.3,.19),Vector2(1.16,.29),Vector2(.72,.50),Vector2(0,1.54)]:
				var distance:float=V.fitted_distance(box,angles.x,angles.y,aspect,38)
				var direction:=Vector3(sin(angles.x)*cos(angles.y),sin(angles.y),cos(angles.x)*cos(angles.y))
				var right:=Vector3.UP.cross(direction).normalized();var up:=direction.cross(right).normalized()
				var tangent:float=tan(deg_to_rad(38)*.5)
				var max_extent:float=0.0
				for i in range(8):
					var offset:=box.get_endpoint(i)-box.get_center()
					var depth:float=distance-offset.dot(direction)
					if depth<=.002:failures.append("Near plane clipping "+str(size));continue
					max_extent=maxf(max_extent,maxf(absf(offset.dot(right))/(depth*tangent*aspect),absf(offset.dot(up))/(depth*tangent)))
				if max_extent>.93 or max_extent<.20:failures.append("Bad frame "+str([size,aspect,angles,max_extent]))
				cases+=1
	for profile in ["roof","ramp","stairs"]:
		var angles:=V.overview_angles(Vector3(2,1.3,2),0,"building_module",profile)
		var direction:=Vector3(sin(angles.x)*cos(angles.y),sin(angles.y),cos(angles.x)*cos(angles.y))
		for slope:float in [.2,.7,1.4]:
			if direction.dot(Vector3(0,1,-slope).normalized())<.65:failures.append("Rising deck viewed from underside: "+profile)
			cases+=1
	var rope_angles:=V.overview_angles(Vector3(.3,.09,.3),0,"rope_cordage","braided")
	if rope_angles.y<.65:failures.append("Coil overview hides its winding")
	var bow_angles:=V.overview_angles(Vector3(.20,1.0,.08),0,"compound_bow","compact")
	if absf(bow_angles.x)>.35:failures.append("Compound prop overview hides exterior silhouette")
	print("PREVIEW_FRAMING ",cases," cases; failures=",failures)
	quit(0 if failures.is_empty() else 1)
