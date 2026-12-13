extends SceneTree
## Actual Godot raster evidence. Execute graphically under the shared render guard.
const Insect = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/InsectNestGenerator.gd")
const Alien = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/AlienGrowthGenerator.gd")
const Materials = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/materials/MaterialLibrary.gd")
var materials: RefCounted

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	root.size = Vector2i(1440,1000)
	materials = Materials.new()
	var groups: Array = [
		["Giant termite mounds","Cocoon clusters","Web tunnels","Brain-like neural masses","Sponge-like organic tissue","Large pulsating sacs"],
		["Mud-and-resin walls","Egg casings","Giant spider-web structures","Biological archways","Membrane walls","Organic growth columns"]
	]
	for page in range(groups.size()):
		var control: Control = Control.new()
		control.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
		root.add_child(control)
		var background: ColorRect = ColorRect.new()
		background.color = Color("#10191f")
		background.size = Vector2(1440,1000)
		control.add_child(background)
		var title: Label = Label.new()
		title.position = Vector2(28,14)
		title.text = "PREDATOR ISLE / ORGANIC ENVIRONMENT — ACTUAL GODOT RENDER"
		title.add_theme_font_size_override("font_size",22)
		control.add_child(title)
		for i in range(6):
			var name: String = groups[page][i]
			var dna: Dictionary = {"seed":785122+page*17+i*23,"quality":1,"detail":0.7,"weathering":0.14}
			var data: Dictionary = Insect.generate({"display_name":name},dna) if i<3 else Alien.generate({"display_name":name},dna)
			var x: float = 18.0+float(i%3)*474.0
			var y: float = 58.0+float(i/3)*466.0
			var container: SubViewportContainer = SubViewportContainer.new()
			container.position = Vector2(x,y)
			container.size = Vector2(456,410)
			control.add_child(container)
			var viewport: SubViewport = SubViewport.new()
			viewport.size = Vector2i(456,410)
			viewport.own_world_3d = true
			viewport.render_target_update_mode = SubViewport.UPDATE_ALWAYS
			viewport.msaa_3d = Viewport.MSAA_2X
			container.add_child(viewport)
			var world: Node3D = Node3D.new()
			viewport.add_child(world)
			var bounds: AABB = AABB()
			var first: bool = true
			var triangles: int = 0
			for p: Dictionary in data.parts:
				var mesh: ArrayMesh = ArrayMesh.new()
				var arrays: Array = []
				arrays.resize(Mesh.ARRAY_MAX)
				arrays[Mesh.ARRAY_VERTEX] = p.vertices
				arrays[Mesh.ARRAY_NORMAL] = p.normals
				arrays[Mesh.ARRAY_TEX_UV] = p.uvs
				arrays[Mesh.ARRAY_INDEX] = p.indices
				if p.has("colors") and p.colors.size()==p.vertices.size(): arrays[Mesh.ARRAY_COLOR] = p.colors
				mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays)
				mesh.surface_set_material(0,materials.get_material(p.material,dna))
				var instance: MeshInstance3D = MeshInstance3D.new()
				instance.mesh = mesh
				world.add_child(instance)
				for v: Vector3 in p.vertices:
					if first:
						bounds = AABB(v,Vector3.ZERO)
						first = false
					else: bounds = bounds.expand(v)
				triangles += p.indices.size()/3
			var environment: WorldEnvironment = WorldEnvironment.new()
			environment.environment = Environment.new()
			environment.environment.background_mode = Environment.BG_COLOR
			environment.environment.background_color = Color("#25343d")
			environment.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
			environment.environment.ambient_light_color = Color(0.73,0.81,0.9)
			environment.environment.ambient_light_energy = 0.64
			world.add_child(environment)
			var key: DirectionalLight3D = DirectionalLight3D.new()
			key.rotation_degrees = Vector3(-40,-35,0)
			key.light_color = Color(1.0,0.90,0.78)
			key.light_energy = 1.45
			key.shadow_enabled = true
			world.add_child(key)
			var fill: DirectionalLight3D = DirectionalLight3D.new()
			fill.rotation_degrees = Vector3(-22,145,0)
			fill.light_color = Color(0.69,0.80,1.0)
			fill.light_energy = 0.45
			world.add_child(fill)
			var floor_mesh: PlaneMesh = PlaneMesh.new()
			floor_mesh.size = Vector2(200,200)
			var floor_instance: MeshInstance3D = MeshInstance3D.new()
			floor_instance.mesh = floor_mesh
			floor_instance.position.y = bounds.position.y-0.025
			var floor_material: StandardMaterial3D = StandardMaterial3D.new()
			floor_material.albedo_color = Color("#34454e")
			floor_material.roughness = 0.93
			floor_instance.material_override = floor_material
			world.add_child(floor_instance)
			var camera: Camera3D = Camera3D.new()
			camera.projection = Camera3D.PROJECTION_ORTHOGONAL
			var longest: float = maxf(bounds.size.x,maxf(bounds.size.y,bounds.size.z))
			camera.size = longest*1.52
			camera.far = 100.0
			camera.position = bounds.get_center()+Vector3(2.6,1.65,3.7).normalized()*longest*2.5
			world.add_child(camera)
			camera.look_at(bounds.get_center(),Vector3.UP)
			camera.current = true
			var label: Label = Label.new()
			label.position = Vector2(x+4,y+416)
			label.text = name+"\n"+str(triangles)+" triangles · seed "+str(dna.seed)+" · medium LOD"
			label.add_theme_font_size_override("font_size",17)
			control.add_child(label)
		for frame in range(8): await process_frame
		await RenderingServer.frame_post_draw
		var path: String = "res://studio_sources/PredatorIsleEnvironmentGenerator/reports/organic_gallery_"+str(page+1)+".png"
		var error: Error = root.get_texture().get_image().save_png(path)
		print("ORGANIC_VISUAL "+path+" "+str(error))
		control.queue_free()
		for frame in range(3): await process_frame
	quit()
