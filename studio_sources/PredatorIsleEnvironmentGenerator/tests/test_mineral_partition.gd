extends SceneTree
const G = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/GeometryBuilder.gd")
const Surface = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/MineralSurface.gd")
var errors: Array[String] = []
func _initialize() -> void:
	call_deferred("run")
func square() -> Dictionary:
	var p := G.make_part("Test stone",G.material(Color.GRAY))
	G.projected_quad(p,Vector3(-1,0,-1),Vector3(1,0,-1),Vector3(1,0,1),Vector3(-1,0,1),Vector3.UP)
	return p
func area(p: Dictionary) -> float:
	var result := 0.0
	for i in range(0,p.indices.size(),3):
		var a: Vector3=p.vertices[p.indices[i]]
		var b: Vector3=p.vertices[p.indices[i+1]]
		var c: Vector3=p.vertices[p.indices[i+2]]
		result+=absf((c-a).cross(b-a).y)*0.5
	return result
func require(condition: bool,label: String) -> void:
	if not condition:
		errors.append(label)
func run() -> void:
	for quality in range(3):
		var host:=square()
		var seam:=G.make_part("Test seam",G.material(Color.WHITE))
		var field:=G.noise(17,0.0)
		Surface.seam([host],seam,Vector3.RIGHT,0,0.1,field,0,quality)
		require(not seam.vertices.is_empty(),"seam exists LOD"+str(quality))
		require(area(host)<4.0,"host actually removed, not decal LOD"+str(quality))
		require(absf(area(host)+area(seam)-4.0)<0.00001,"partition area conserved LOD"+str(quality))
		for vertex in seam.vertices:
			if absf(absf(vertex.x)-0.042)<0.00001:
				require(absf(vertex.y)<0.00001,"boundary flush, no floating shell")
		var coated:=square()
		var mineral:=G.make_part("Test crust",G.material(Color.BROWN))
		Surface.coat([coated],mineral,field,-0.05,0.005,quality,"iron")
		require(coated.vertices.is_empty(),"mineral replaces stone region LOD"+str(quality))
		require(absf(area(mineral)-4.0)<0.00001,"coating projection conserved LOD"+str(quality))
	var anchor:=Surface.closest_on_triangle(Vector3(2,1,0),[Vector3.ZERO,Vector3.RIGHT,Vector3.FORWARD])
	require(anchor.is_equal_approx(Vector3.RIGHT),"growth anchor clamps to edge instead of floating")
	anchor=Surface.closest_on_triangle(Vector3(0.2,2,-0.2),[Vector3.ZERO,Vector3.RIGHT,Vector3.FORWARD])
	require(anchor.is_equal_approx(Vector3(0.2,0,-0.2)),"growth anchor projects to host plane")
	print("MINERAL PARTITION: 3 LODs; ",errors.size()," failures")
	for error in errors:
		push_error(error)
	quit(0 if errors.is_empty() else 1)
