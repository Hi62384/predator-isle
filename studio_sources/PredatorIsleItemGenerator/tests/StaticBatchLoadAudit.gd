extends SceneTree
var failures: Array[String] = []
var loaded := 0
var surfaces := 0
var crystal_meshes := 0
func _initialize() -> void:
 call_deferred('_run')
func _run() -> void:
 var report = JSON.parse_string(FileAccess.get_file_as_string('res://studio_sources/PredatorIsleItemGenerator/reports/static_batch_optimization.json'))
 for record in report.assets:
  if FileAccess.get_sha256('res://studio_sources/PredatorIsleItemGenerator/' + str(record.path)) != str(record.optimized_sha256):
   failures.append(str(record.path) + ': current asset hash differs from parity receipt')
  var document := GLTFDocument.new()
  var state := GLTFState.new()
  var err := document.append_from_file('res://studio_sources/PredatorIsleItemGenerator/' + str(record.path), state)
  if err != OK:
   failures.append(str(record.path) + ': append failed ' + str(err))
   continue
  var root = document.generate_scene(state)
  if root == null:
   failures.append(str(record.path) + ': null scene')
   continue
  var result := _walk(root)
  surfaces += result
  if result != int(record.after_surfaces):
   failures.append(str(record.path) + ': surface count mismatch ' + str(result))
  loaded += 1
  root.free()
 var out := {'loaded':loaded,'surfaces':surfaces,'crystal_meshes':crystal_meshes,'failures':failures}
 var f := FileAccess.open('res://studio_sources/PredatorIsleItemGenerator/reports/static_batch_godot_load.json',FileAccess.WRITE)
 f.store_string(JSON.stringify(out,'  '));f.close()
 print(JSON.stringify(out))
 quit(0 if failures.is_empty() else 1)
func _walk(node: Node) -> int:
 var count := 0
 if node is MeshInstance3D:
  count += node.mesh.get_surface_count()
  if 'CrystalModule' in node.name:
   crystal_meshes += 1
 for child in node.get_children():count += _walk(child)
 return count
