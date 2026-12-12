extends RefCounted
static var records:Dictionary={}
static var count:int=0
static func replacement(action:String,vertex_count:int)->Dictionary:
 if records.is_empty():
  var data=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/mouth_action_fields.json'))
  count=int(data.vertex_count)
  for name in data.actions:
   var row=data.actions[name];var deltas=PackedVector3Array()
   for d in row.deltas:deltas.append(Vector3(d[0],d[1],d[2]))
   records[name]={'indices':PackedInt32Array(row.indices),'deltas':deltas,'coherent_oral':true}
 if vertex_count!=count:return {}
 return records.get(action,{})
