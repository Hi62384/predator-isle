extends RefCounted
static func all()->Array:
 return [get_blueprint("test_family"),get_blueprint("missing_firearm")]
static func get_blueprint(id:String)->Dictionary:
 if id=="test_family":return {"id":id,"name":"Test family","category":"Fixture","method":"procedural","geometry_available":true,"registered":true,"visually_verified":false}
 if id=="missing_firearm":return {"id":id,"name":"Missing model fixture","category":"Fixture","method":"premade","geometry_available":false,"registered":true,"visually_verified":false}
 return {}
static func profiles(id:String)->Array:
 var base={"id":"default","name":"Default","available":id=="test_family","parameters":[{"id":"length","label":"Length","unit":"m","min":.1,"max":1.0,"step":.01,"default":.3}],"components":[{"id":"body","label":"Body","required":true,"enabled_default":true,"materials":["hardwood","steel"],"default_material":"hardwood"},{"id":"guard","label":"Guard","required":false,"enabled_default":false,"materials":["steel"],"default_material":"steel"}],"attachments":[{"id":"sling","label":"Sling","socket_id":"carry","available":true,"parameters":[{"id":"length","label":"Sling length","unit":"m","min":.4,"max":1.4,"default":.9,"step":.01}]},{"id":"optic","label":"Optic","socket_id":"rail","available":false,"reason":"Compatible visual asset is missing."}]}
 var missing=base.duplicate(true);missing.id="unbuilt";missing.name="Unbuilt profile";missing.available=false
 return [base,missing]
static func default_config(id:String,profile_id:String="")->Dictionary:
 return {"schema_version":3,"generator_version":"0.3.0","blueprint_id":id,"profile_id":"default" if profile_id=="" else profile_id,"seed":731,"components":{"body":{"enabled":true,"material_id":"hardwood"},"guard":{"enabled":false,"material_id":"steel"}},"parameters":{"length":.3},"attachments":{"sling":false,"optic":false},"condition":.9,"quality":.8,"lod":1,"appearance":{}}
static func retired_reason(_id:String)->String:return ""

static func profiles_for_method(id:String,method:String)->Array:
 return profiles(id) if method.is_empty() or get_blueprint(id).get("method","")==method else []
