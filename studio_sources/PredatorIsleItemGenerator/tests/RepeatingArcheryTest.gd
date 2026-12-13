extends SceneTree
const C=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/core/ContactValidator.gd')
const S=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/RepeatingArcheryProfiles.gd')
var errors=[];var checks=0;var records=[]
func _init():call_deferred('run')
func key(v:Vector3)->String:return '%d,%d,%d'%[roundi(v.x*1000000),roundi(v.y*1000000),roundi(v.z*1000000)]
func run():
 var families=JSON.parse_string(FileAccess.get_file_as_string('res://studio_sources/PredatorIsleItemGenerator/tools/repeating_archery_profiles.json')).profile_patches
 for family in families:
  for profile in families[family]:
   var material_cases=[]
   for component in profile.components:
    if component.required or component.get('available',true):
     for mat in component.materials:material_cases.append([component.backend_material,mat])
   for variant in range(8+material_cases.size()):
    var c={'profile_id':profile.id,'parameters':{},'materials':{},'optional_components':{},'attachments':{},'seed':731+variant,'quality':.8,'condition':.92,'lod':variant%3}
    for param in profile.parameters:c.parameters[param.id]=param.default if variant>=3 or variant==0 else param.min if variant==1 else param.max
    for component in profile.components:
     c.materials[component.backend_material]=component.default_material
     if not component.required:c.optional_components[component.id]=component.get('enabled_default',false)
    if variant==3:
     c.materials['chassis' if family=='compound_crossbow' else 'body']='aluminum_alloy'
    if variant==4:
     c.materials['chassis' if family=='compound_crossbow' else 'body']='hard_polymer'
    if variant==5:c.parameters.stock_drop=0.025
    c.optional_components.lever_reload=variant!=6
    c.optional_components.crank_reload=variant==6
    if variant>=8:c.materials[material_cases[variant-8][0]]=material_cases[variant-8][1]
    for a in profile.attachments:
     if a.available:c.attachments[a.id]=true
    c.attachment_settings={'bolt_magazine':{'capacity':12 if variant==6 else 2 if variant==7 else 6}}
    var root=S.generate({'id':profile.backend_id},c)
    if root==null:errors.append([profile.id,variant,'null root']);continue
    if float(root.get_meta('static_string_cradle_clearance_m',0))<.029:errors.append([family,variant,'static exterior overlap'])
    var contacts=C.validate(root)
    if not contacts.passed:errors.append([profile.id,variant,'contact',contacts.failures])
    var tris=0
    for node in root.find_children('*','MeshInstance3D',true,false):
     var edges={};var vol=0.0;var bad=0
     for surface in node.mesh.get_surface_count():
      var a=node.mesh.surface_get_arrays(surface);var v:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var n:PackedVector3Array=a[Mesh.ARRAY_NORMAL];var ix:PackedInt32Array=a[Mesh.ARRAY_INDEX]
      for j in range(0,ix.size(),3):
       var x=v[ix[j]];var y=v[ix[j+1]];var z=v[ix[j+2]];var normal=(y-x).cross(z-x);tris+=1
       if not x.is_finite() or normal.length_squared()<1e-20 or normal.normalized().dot((n[ix[j]]+n[ix[j+1]]+n[ix[j+2]]).normalized())>=-.000001:bad+=1
       vol+=x.dot(y.cross(z))/6
       var ps=[x,y,z]
       for k in range(3):
        var ka=key(ps[k]);var kb=key(ps[(k+1)%3]);var e=ka+'|'+kb if ka<kb else kb+'|'+ka
        if not edges.has(e):edges[e]=[0,0]
        edges[e][0]+=1;edges[e][1]+=1 if ka<kb else -1
     var boundary=0
     for e in edges.values():
      if e[0]!=2 or e[1]!=0:boundary+=1
     if bad or boundary or vol>=0:errors.append([profile.id,variant,node.name,bad,boundary,vol])
     checks+=1
    if tris>65000:errors.append([profile.id,variant,'triangle budget',tris])
    records.append({'profile':profile.id,'variant':variant,'triangles':tris});root.free()
 var f=FileAccess.open('res://studio_sources/PredatorIsleItemGenerator/reports/revision/repeating_archery_test.json',FileAccess.WRITE);f.store_string(JSON.stringify({'checks':checks,'records':records,'errors':errors},'\t'));print('REPEATING_ARCHERY ',checks,' errors ',errors);quit(0 if errors.is_empty() else 1)
