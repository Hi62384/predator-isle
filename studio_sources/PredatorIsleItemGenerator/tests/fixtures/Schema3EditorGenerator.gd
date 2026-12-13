extends RefCounted
static func generate(cfg:Dictionary)->Dictionary:
 var available:bool=cfg.blueprint_id=="test_family" and cfg.profile_id=="default"
 # No production or illustrative geometry; this empty test node exercises UI lifecycle only.
 return {"root":Node3D.new() if available else null,"status":"ready" if available else "missing_asset","config":cfg,"stats":{"mass_kg":1.2},"triangles":0,"generation_ms":0,"validation":{"valid":true,"warnings":[],"errors":[]}}
