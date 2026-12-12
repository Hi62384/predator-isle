class_name PredatorLabAnatomicalRegionFields
extends RefCounted
## Compact-support tissue fields. No global scale and no mesh primitives.
const ROOT := "res://character_lab/assets/anatomy/regions/"
var controls: Array
var rows: Dictionary = {}
var payload: PackedByteArray
var record_cache:Dictionary={}
var proportion_masks: Dictionary
func _init() -> void:
 controls = JSON.parse_string(FileAccess.get_file_as_string(ROOT + "region_controls.json"))
 payload = FileAccess.get_file_as_bytes(ROOT + "region_fields.bin")
 proportion_masks = JSON.parse_string(FileAccess.get_file_as_string(ROOT + "proportion_masks.json"))
 for row in controls:
  rows[row.target_id] = row
func get_controls() -> Array:
 return controls.duplicate(true)
func apply(source: PackedVector3Array, values: Dictionary, muscle_inheritance:PackedFloat32Array=PackedFloat32Array()) -> PackedVector3Array:
 for key in values:
  if not rows.has(key):
   continue
  var row: Dictionary = rows[key]
  var amount := clampf(float(values[key]),float(row.min),float(row.max))
  if not is_finite(amount) or is_zero_approx(amount):
   continue
  # Muscle is cross-sectional mass, not a linear radius multiplier. This
  # preserves tapered bellies at exaggerated settings instead of shoulder fins.
  if row.field_kind == "muscle":
   amount = sqrt(1.0+2.0*amount)-1.0
  if not record_cache.has(key):
   var indices=PackedInt32Array();var deltas=PackedVector3Array();indices.resize(int(row.count));deltas.resize(int(row.count))
   for k in int(row.count):
    var p=int(row.offset)+k*16;indices[k]=payload.decode_u32(p);deltas[k]=Vector3(payload.decode_float(p+4),payload.decode_float(p+8),payload.decode_float(p+12))
   record_cache[key]={'indices':indices,'deltas':deltas}
  var records:Dictionary=record_cache[key];var indices:PackedInt32Array=records.indices;var deltas:PackedVector3Array=records.deltas
  var muscle=row.field_kind=="muscle" and muscle_inheritance.size()==source.size()
  for k in indices.size():
   var vi:int=indices[k];source[vi]+=deltas[k]*amount*(muscle_inheritance[vi] if muscle else 1.)
 return source


func apply_proportions(source: PackedVector3Array, rest: PackedVector3Array, values: Dictionary) -> PackedVector3Array:
 var height_ratio := clampf(float(values.get("height_scale",1.0)),0.55,1.6)
 var arm_ratio := clampf(float(values.get('arm_length',1.0)),.55,1.8)*height_ratio
 var neck_ratio := clampf(float(values.get('neck_length',1.0)),.85,1.2)
 var breadth := clampf(float(values.get("frame_breadth",0.0)),-0.6,1.5)
 if is_equal_approx(height_ratio,1.) and is_equal_approx(arm_ratio,1.) and is_equal_approx(neck_ratio,1.) and is_zero_approx(breadth):return source
 var dh := (height_ratio-1.0)*1.67601
 for i in source.size():
  var p := rest[i]
  var arm: float = proportion_masks.arm[i]
  var foot: float = proportion_masks.foot[i]
  var leg: float = proportion_masks.leg[i]
  # Seventy percent of stature change comes from leg length, thirty from torso.
  # Above shoulders the head translates rigidly. Feet retain their original arch.
  var longitudinal := .7*clampf((p.y-.09)/.79,0.0,1.0)+.3*clampf((p.y-.88)/.52,0.0,1.0)
  longitudinal = lerpf(longitudinal,1.0,arm)
  longitudinal *= 1.0-foot
  source[i].y += dh*longitudinal
  var al:Array = proportion_masks.arm_length_vectors[i]
  source[i] += Vector3(al[0],al[1],al[2])*(arm_ratio-1.0)
  source[i].y += .17*(neck_ratio-1.0)*smoothstep(1.36,1.44,p.y)
  if not is_zero_approx(breadth):
   # Local skeleton frame widths, not a global X-scale. Hands and feet translate.
   var trunk_factor := .38 + .25*exp(-pow((p.y-1.25)/.16,2.0)) + .12*exp(-pow((p.y-.89)/.13,2.0))
   var neck_fade := 1.0-smoothstep(1.36,1.46,p.y)
   var torso_dx := p.x*trunk_factor*neck_fade
   var dx := lerpf(torso_dx,signf(p.x)*.075,leg)
   dx = lerpf(dx,signf(p.x)*.12,arm)
   source[i].x += breadth*dx
 return source

func apply_spacing(source:PackedVector3Array,rest:PackedVector3Array,values:Dictionary)->PackedVector3Array:
 var core:Dictionary=values.get('_curves',{}).get('torso',{}).get('core',{})
 var shoulder_spacing=float(core.get('shoulder_separation',0.));var leg_spacing=float(core.get('leg_separation',0.))
 if not is_zero_approx(shoulder_spacing) or not is_zero_approx(leg_spacing):
  # Includes joint helper vertices: rest bones and their attached meshes inherit spacing.
  for i in source.size():
   var p=rest[i];var side=signf(p.x)
   var arm_weight=float(proportion_masks.arm[i])
   var trunk=smoothstep(.88,1.32,p.y)*(1.-smoothstep(1.36,1.44,p.y))*smoothstep(0.,.17,absf(p.x))
   source[i].x+=side*shoulder_spacing*.075*lerpf(trunk,1.,arm_weight)
   # Separation now widens the pelvic attachments instead of bending a thigh
   # between an unmoved hip and translated knee. Each leg chain translates as
   # a unit; the pelvic shell blends this span into the waist and center seam.
   var pelvis_span=(1.-smoothstep(.94,1.15,p.y))*smoothstep(0.,.065,absf(p.x))
   var chain=1.-smoothstep(.80,.91,p.y)
   var spacing_support=lerpf(pelvis_span,1.,chain)
   spacing_support*=1.-smoothstep(.005,.18,arm_weight)
   # Centerline crotch vertices stay welded while their lateral neighbors blend.
   spacing_support*=smoothstep(0.,.018,absf(p.x))
   if leg_spacing<0.:
    # A smooth contraction cannot reverse the midline ordering, unlike a
    # fixed inward translation behind an 18 mm seam mask. Far from the
    # seam this approaches a uniform leg-chain translation.
    var travel=-leg_spacing*.065
    var vertical=1.-smoothstep(.94,1.15,p.y)
    var attachment=1.-smoothstep(.005,.18,arm_weight)
    source[i].x-=travel*tanh(source[i].x/(travel+.025))*vertical*attachment
   else:source[i].x+=side*leg_spacing*.065*spacing_support
 return source
