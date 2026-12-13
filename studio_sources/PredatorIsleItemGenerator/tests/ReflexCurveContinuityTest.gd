extends SceneTree
const C=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ContactValidator.gd")
const S=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ArcheryFamilyProfiles.gd")
var errors=[];var checks=0;var records=[]
func _init():call_deferred("run")
func key(v:Vector3)->String:return "%d,%d,%d"%[roundi(v.x*1000000),roundi(v.y*1000000),roundi(v.z*1000000)]
func run():
 var families=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleItemGenerator/tools/archery_family_profiles.json")).families
 for family in families:
  if not family.begins_with("traditional_"):continue
  for profile in families[family]:
   if not profile.get("available",false) or profile.id!="reflex":continue
   for variant in range(9):
    var c={"profile_id":profile.id,"parameters":{},"materials":{},"optional_components":{},"attachments":{},"seed":731+variant,"quality":.8,"condition":.92,"lod":int(variant/3)}
    for param in profile.parameters:c.parameters[param.id]=param.min if variant%3==1 else param.max if variant%3==2 else param.default
    for component in profile.components:
     c.materials[component.backend_material]=component.default_material
     if not component.required:c.optional_components[component.id]=component.enabled_default if variant==0 else true
    c.materials.body=["flexible_wood","bamboo","fiberglass_composite"][int(variant/3)]
    if c.optional_components.has("lever_reload"):
     c.optional_components.lever_reload=variant==1
     c.optional_components.crank_reload=variant==2
    var root=S.generate({"id":profile.backend_id},c);var tris=0
    if root==null:errors.append([profile.id,variant,"missing root"]);continue
    for component_id in ["lever_reload","crank_reload"]:
     if c.optional_components.get(component_id,false):
      var component=root.get_node_or_null("LeverReloadComponent" if component_id=="lever_reload" else "CrankReloadComponent")
      if component==null:errors.append([profile.id,variant,"missing selected component",component_id])
      elif component.get_node_or_null("ExteriorAnimation")==null:errors.append([profile.id,variant,"missing component animation",component_id])
    var rng=RandomNumberGenerator.new();rng.seed=int(c.seed)+7331
    var brace=float(c.parameters.curvature)*rng.randf_range(.92,1.08);var recur=float(c.parameters.recurve);var gp=float(c.parameters.grip_position);var h=float(c.parameters.length)
    var epsilon=.00001;var slope=(S.reflex_centerline(epsilon,brace,recur)-S.reflex_centerline(0,brace,recur))/(epsilon*h*.5)
    if absf(slope)>.001:errors.append([variant,"nonzero center derivative",slope])
    for k in range(101):
     if S.reflex_centerline(float(k)/100,brace,recur)<-.000001:errors.append([variant,"centerline crossed straight string",k])
    var stave=root.get_node("BowStaveBody") as MeshInstance3D;var arrays=stave.mesh.surface_get_arrays(0);var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var bands={}
    for v in vertices:
     var ykey=roundi(v.y*1000000)
     if not bands.has(ykey):bands[ykey]=[v.x,v.x,v.y]
     bands[ykey][0]=minf(bands[ykey][0],v.x);bands[ykey][1]=maxf(bands[ykey][1],v.x)
    for values in bands.values():
     var t=float(values[2])/h;var distance=absf((t-gp)/(1-gp if t>=gp else gp));var expected=S.reflex_centerline(distance,brace,recur)
     if absf((values[0]+values[1])*.5-expected)>.00001:errors.append([variant,"mesh differs from continuous centerline",values[2]])
    var contacts=C.validate(root)
    if not contacts.passed:errors.append([profile.id,variant,"contacts",contacts.failures])
    for node in root.find_children("*","MeshInstance3D",true,false):
     var edges={};var vol=0.0;var bad=0
     for surface in node.mesh.get_surface_count():
      var a=node.mesh.surface_get_arrays(surface);var v:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var n:PackedVector3Array=a[Mesh.ARRAY_NORMAL];var ix:PackedInt32Array=a[Mesh.ARRAY_INDEX]
      for j in range(0,ix.size(),3):
       var x=v[ix[j]];var y=v[ix[j+1]];var z=v[ix[j+2]];var normal=(y-x).cross(z-x);tris+=1
       if not x.is_finite() or normal.length_squared()<1e-20 or normal.normalized().dot((n[ix[j]]+n[ix[j+1]]+n[ix[j+2]]).normalized())>=-.000001:bad+=1
       vol+=x.dot(y.cross(z))/6
       var ps=[x,y,z]
       for k in range(3):
        var ka=key(ps[k]);var kb=key(ps[(k+1)%3]);var e=ka+"|"+kb if ka<kb else kb+"|"+ka
        if not edges.has(e):edges[e]=[0,0]
        edges[e][0]+=1;edges[e][1]+=1 if ka<kb else -1
     var boundary=0
     for e in edges.values():
      if e[0]!=2 or e[1]!=0:boundary+=1
     if bad or boundary or vol>=0:errors.append([profile.id,variant,node.name,bad,boundary,vol])
     checks+=1
    records.append({"profile":profile.id,"variant":variant,"triangles":tris});root.free()
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/reflex_curve_test.json",FileAccess.WRITE);f.store_string(JSON.stringify({"checks":checks,"records":records,"errors":errors},"\t"));print("REFLEX_CURVE ",checks," errors ",errors);quit(0 if errors.is_empty() else 1)
