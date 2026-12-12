extends RefCounted
## Owns an off-tree character exclusively on its worker. Never touches live nodes.
var api
var character:Node3D
var cancellation_mutex=Mutex.new()
var cancellation_generation:int=0
func cancel()->void:
 cancellation_mutex.lock();cancellation_generation+=1;cancellation_mutex.unlock()
func ticket()->int:
 cancellation_mutex.lock();var value=cancellation_generation;cancellation_mutex.unlock();return value
func is_cancelled(expected:int)->bool:
 return ticket()!=expected
func prepare(job:Dictionary)->Dictionary:
 var aborted={"revision":job.revision,"epoch":job.epoch,"cancelled":true}
 var cancelled=is_cancelled.bind(int(job.get("cancel_ticket",-1)))
 if cancelled.call():return aborted
 if api==null:
  api=load('res://character_lab/scripts/anatomy/character_anatomy.gd').new()
  character=api.load_character()
 character.get_meta("anatomy_mesh_map").Body.set_meta("underwear_visible_indices",job.visible)
 var completed:Dictionary=load('res://character_lab/scripts/anatomy/preview_evaluation.gd').complete_authoring(api,job.values,job.prepared)
 if cancelled.call():return aborted
 var info:Dictionary=api.apply_morphs(character,job.values,completed,cancelled)
 if info.get("cancelled",false) or cancelled.call():return aborted
 var meshes={}
 for key in info.meshes:
  var node:MeshInstance3D=info.meshes[key]
  meshes[key]=node.mesh
 var body:MeshInstance3D=info.body
 var result={'completed_preview':completed,'revision':job.revision,'epoch':job.epoch,'meshes':meshes,'shapes':body.get_meta('expression_arrays'),'reference_vertices':body.get_meta('expression_reference_vertices'),'reference_normals':body.get_meta('expression_reference_normals')}
 if job.dense:
  var names=[]
  for i in body.mesh.get_blend_shape_count():names.append(body.mesh.get_blend_shape_name(i))
  result.dense=load('res://character_lab/scripts/sculpt/dense_refiner.gd').build({'cancelled':cancelled,'previous':job.get('dense_preview',{}),'arrays':info.arrays,'shapes':result.shapes,'normal_map':api.metadata.meshes.Body.normal_vertex_map,'visible_indices':job.visible,'strict_visibility':job.get('strict_visibility',false),'names':names,'material':body.mesh.surface_get_material(0),'detail':job.detail,'quality':job.get('quality',4),'preview_indices':job.get('preview_indices',PackedInt32Array())})
 if cancelled.call() or result.get('dense',{}).get('cancelled',false):return aborted
 result.attachments=load('res://character_lab/scripts/grooming/live_attachments.gd').finalize(job.get('attachments',{}),body.mesh)
 if cancelled.call():return aborted
 return result
func close()->void:
 if is_instance_valid(character):character.free();character=null
