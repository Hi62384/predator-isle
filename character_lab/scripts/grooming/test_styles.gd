extends SceneTree
func _initialize():call_deferred("run")
func fingerprint(n:Node)->String:
 var result=""
 if n is MeshInstance3D:
  for s in n.mesh.get_surface_count():
   var a=n.mesh.surface_get_arrays(s)
   result+=str(hash(a[Mesh.ARRAY_VERTEX]))+":"+str(hash(a[Mesh.ARRAY_INDEX]))+";"
 for c in n.get_children():result+=fingerprint(c)
 return result.sha256_text()
func run():
 var anatomy=load("res://character_lab/scripts/anatomy/character_anatomy.gd").new()
 var human=anatomy.load_character();root.add_child(human)
 var info=anatomy.apply_morphs(human,{})
 var api=load("res://character_lab/scripts/grooming/groom_builder.gd")
 var results=[];var fingerprints={};var valid=true
 for style in api.STYLES:
  for quality in ["Gameplay","Balanced","Creator"]:
   var cfg={"hair":{"style":style,"quality":quality},"_anatomy":info}
   var g=api.build(info.body,cfg);human.add_child(g);api.bind_to_skeleton(g,info.body,info.skeleton)
   var f=fingerprint(g);var r=api.geometry_metrics(g);r.style=style;r.quality=quality;r.fingerprint=f
   if quality=="Balanced":
    if fingerprints.has(f):valid=false
    fingerprints[f]=style
   results.append(r);g.free()
 for style in ["Braids","Ponytail","Locs","Bun","Topknot","Twin pigtails","Blunt bob + fringe","Flat-top"]:
  var hashes=[]
  for value in [0.02,0.10,0.30]:
   var hair={"style":style,"quality":"Balanced","length":value}
   if style in ["Bun","Topknot"]:hair.volume=value*3
   var g=api.build(info.body,{"hair":hair,"_anatomy":info});hashes.append(fingerprint(g));g.free()
  var changed=hashes[0]!=hashes[1] and hashes[1]!=hashes[2];valid=valid and changed
  results.append({"style":style,"shape_control_changes_geometry":changed,"fingerprints":hashes})
 var f=FileAccess.open("res://character_lab/docs/GROOMING_STYLE_VALIDATION.json",FileAccess.WRITE);f.store_string(JSON.stringify({"valid":valid,"results":results},"  "));f.close()
 print("GROOM_STYLE_VALID ",valid);human.free();quit(0 if valid else 1)
