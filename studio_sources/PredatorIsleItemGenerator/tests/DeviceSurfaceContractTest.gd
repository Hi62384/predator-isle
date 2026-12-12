extends SceneTree
const R=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd')
const G=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd')
var errors=[]
func _init():call_deferred('run')
func run():
 var crystals=0;var displays=0;var lenses=0
 for family in ['powered_light','electronic_crystal_device']:
  for profile in R.profiles(family):
   var result=G.generate(R.default_config(family,profile.id))
   if result.root==null:errors.append([profile.id,'generation']);continue
   for n in result.root.find_children('*','MeshInstance3D',true,false):
    var label=str(n.get_meta('extras',{}).get('original_part_name',n.name)).to_lower()
    for surface in n.mesh.get_surface_count():
     var material=n.get_active_material(surface)
     if not material is StandardMaterial3D:continue
     if label.begins_with('crystalmodule'):
      crystals+=1
      if material.transparency==BaseMaterial3D.TRANSPARENCY_DISABLED or material.albedo_color.a>=.90 or material.emission_enabled or material.roughness>.4:errors.append([profile.id,'crystal optical surface'])
     if 'display' in label and not 'bar' in label:
      displays+=1
      if material.albedo_texture==null:errors.append([profile.id,'missing actual readout map'])
     if profile.id=='defensive' and label=='clear protective lens':
      lenses+=1
      if material.transparency==BaseMaterial3D.TRANSPARENCY_DISABLED:errors.append(['defensive','opaque protective lens'])
   result.root.free()
 if crystals<3 or displays<3 or lenses!=1:errors.append(['missing audited surfaces',crystals,displays,lenses])
 print('DEVICE_SURFACE_CONTRACT ',{'crystals':crystals,'displays':displays,'lenses':lenses,'errors':errors});quit(0 if errors.is_empty() else 1)
