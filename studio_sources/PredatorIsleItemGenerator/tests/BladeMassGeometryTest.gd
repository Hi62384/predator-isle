extends SceneTree
const B=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/BladeWeaponProfiles.gd")
const S=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemStatCalculator.gd")
func _init():call_deferred("run")
func mass(taper:float,thickness:float,material:String)->float:
 var cfg={"seed":731,"quality":.8,"condition":.92,"lod":1,"parameters":{"taper":taper,"edge_count":1,"point_shape":"drop","cross_section":"single_bevel"},"materials":{"head":material}}
 var root=Node3D.new();var n=MeshInstance3D.new();n.mesh=B.blade_mesh(cfg,"knife",.115,.029,thickness,.12);n.set_meta("material_id",material);root.add_child(n)
 var result=float(S._component_volumes(root,7800).mass);root.free();return result
func run():
 var errors=[];var thin=mass(.1,.003,"steel");var thick=mass(.1,.006,"steel");var tapered=mass(.9,.006,"steel");var stone=mass(.1,.003,"flint")
 if thick<thin*1.8:errors.append("Thickness did not change actual mass")
 if tapered>=thick*.95:errors.append("Taper did not change actual mass")
 if stone<=0:errors.append("Stone actual volume missing")
 print("BLADE_MASS ",{"thin":thin,"thick":thick,"tapered":tapered,"stone":stone,"errors":errors});quit(0 if errors.is_empty() else 1)
