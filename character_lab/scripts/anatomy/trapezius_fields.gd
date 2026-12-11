extends RefCounted
## Authored local shoulder/trapezoid target transfer, with a smoother adipose
## counterpart. Segment length is applied afterward by the anatomical cage.
static var shapes:Dictionary={}
static func apply(source:PackedVector3Array,_rest:PackedVector3Array,core:Dictionary)->void:
 var size=float(core.get('traps_size',0.));var definition=clampf(float(core.get('traps_definition',0.)),0.,1.)
 if is_zero_approx(size) and definition<.00001:return
 if shapes.is_empty():shapes=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/trapezius_shapes.json'))
 # Keep the accepted size-only shoulder slope exactly. Definition is a small
 # contour residual, not another mass control and never a multiplier on bulk.
 var volume=maxf(size,0.)*4.0
 var relief=definition*sqrt(1.+maxf(size,0.)*2.)
 for row in shapes.records:
  var soft=Vector3(row[1],row[2],row[3]);var detailed=Vector3(row[4],row[5],row[6])
  source[int(row[0])]+=soft*volume+(detailed-soft)*relief
  if size<0.:source[int(row[0])]+=soft*size*2.
