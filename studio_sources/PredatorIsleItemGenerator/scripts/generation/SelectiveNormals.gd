extends RefCounted
## Opt-in smoothing for continuous curved extrusions.
static var implementation = preload("res://scripts/csharp/items/ItemSelectiveNormals.cs").new()

static func smooth_curves(mesh:Mesh,max_angle_degrees:float=30.0)->ArrayMesh:
 return implementation.SmoothCurves(mesh,max_angle_degrees)
