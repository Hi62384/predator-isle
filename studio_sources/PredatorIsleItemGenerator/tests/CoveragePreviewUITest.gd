extends SceneTree
const Viewer=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/ui/ItemViewer.gd")
var failures=[]
var checks=0
func _init():call_deferred("run")
func check(ok:bool,message:String):
 checks+=1
 if not ok:failures.append(message)
func mesh(parent:Node,name_value:String,piece:String)->MeshInstance3D:
 var node=MeshInstance3D.new();node.name=name_value;node.mesh=BoxMesh.new();node.set_meta("component_id",piece);parent.add_child(node);return node
func run():
 var viewer=Viewer.new();root.add_child(viewer);await process_frame
 var item=Node3D.new();var torso=mesh(item,"Torso","torso")
 var mannequin=Node3D.new();mannequin.name="PreviewMannequin";mannequin.set_meta("preview_only",true);item.add_child(mannequin);var skin=mesh(mannequin,"Skin","torso")
 var overlay=Node3D.new();overlay.name="CoveragePreview";overlay.set_meta("preview_only",true);overlay.set_meta("coverage_preview",true);overlay.visible=false;item.add_child(overlay)
 var covered=mesh(overlay,"ProtectedTorso","torso");var material=StandardMaterial3D.new();material.albedo_color=Color.GREEN;covered.material_override=material
 viewer.display(item)
 check(not overlay.visible,"Coverage starts hidden")
 viewer.set_coverage_visible(true);check(covered.is_visible_in_tree(),"Coverage toggle exposes actual mesh")
 viewer.set_mannequin_visible(false);check(not skin.visible and covered.is_visible_in_tree(),"Coverage independent from mannequin")
 viewer.set_mode("clay");check(covered.material_override==material and torso.material_override==viewer.clay,"Clay preserves meaningful coverage color")
 viewer.set_isolated_piece("torso");check(covered.is_visible_in_tree(),"Coverage respects selected component")
 viewer.set_isolated_piece("hands");check(not covered.visible,"Unselected coverage hidden")
 viewer.set_isolated_piece("");viewer.set_mode("wireframe");check(not covered.visible,"Wireframe avoids doubled overlay geometry")
 viewer.set_mode("textured");check(covered.is_visible_in_tree(),"Textured restores active overlay")
 var clone=item.duplicate();load("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemIO.gd")._strip_preview(clone)
 check(clone.get_node_or_null("CoveragePreview")==null and clone.get_node_or_null("PreviewMannequin")==null,"Export strips both preview-only nodes")
 clone.free()
 viewer.display(Node3D.new());check(not viewer.coverage_visible,"New item resets stale coverage state")
 viewer.queue_free();await process_frame
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/coverage_preview_ui_test.json",FileAccess.WRITE);f.store_string(JSON.stringify({"checks":checks,"failures":failures},"\t"))
 print("COVERAGE_PREVIEW_UI ",checks," failures=",failures);quit(0 if failures.is_empty() else 1)
