extends SceneTree
const A=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ArmorSetGenerator.gd")
var failures:Array=[]
func _initialize():
 var checked:=0
 for profile in ["bone","insect_shell","alien_shell","mixed_scavenger","reinforced","heavy_segmented"]:
  var backend:String="armor_bone_chitin" if profile in ["bone","insect_shell","alien_shell","mixed_scavenger"] else ("armor_leather" if profile=="reinforced" else "armor_metal_plated")
  for size in [.85,1.0,1.2]:
   var cfg={"profile_id":profile,"seed":731,"lod":1,"_diagnostic_unbatched":true,"parameters":{"body_width":size,"thickness":.014,"plate_count":6 if profile=="heavy_segmented" else 4},"materials":{"shell":"bone" if profile=="bone" else ("chitin" if backend=="armor_bone_chitin" else ("leather" if backend=="armor_leather" else "steel"))}}
   var model=A.generate({"id":backend},cfg)
   for mesh:MeshInstance3D in model.find_children("*","MeshInstance3D",true,false):
    var label=str(mesh.name)
    if not ("CarvedBonePanel" in label or "ChitinLamella" in label or "BiologicalCrownPlate" in label or "BiologicalTempleGuard" in label or "FittedLeatherChestPanel" in label or "ProtectiveSegment" in label):continue
    checked+=1
    var arr=mesh.mesh.surface_get_arrays(0);var v=arr[Mesh.ARRAY_VERTEX];var indices=arr[Mesh.ARRAY_INDEX];var edges={}
    for i in range(0,indices.size(),3):
     for e in 3:
      var va:Vector3=v[indices[i+e]];var vb:Vector3=v[indices[i+(e+1)%3]]
      var a="%.6f,%.6f,%.6f"%[va.x,va.y,va.z];var b="%.6f,%.6f,%.6f"%[vb.x,vb.y,vb.z]
      var key=(a+"|"+b) if a<b else (b+"|"+a)
      if not edges.has(key):edges[key]=[0,0]
      edges[key][0]+=1;edges[key][1]+=1 if a<b else -1
    for key in edges:
     if edges[key]!=[2,0]:failures.append(profile+" / "+label+" unpaired directed edge "+str(edges[key]));break
   model.free()
 var report={"checked_closed_shaped_panels":checked,"failures":failures,"native_art_review":"pending"}
 FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/armor_tailoring_topology.json",FileAccess.WRITE).store_string(JSON.stringify(report,"  "))
 print("ARMOR TAILORING TOPOLOGY ",checked," panels failures=",failures);quit(0 if failures.is_empty() and checked>100 else 1)
