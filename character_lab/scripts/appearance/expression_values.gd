extends RefCounted
## One pass over actual morph targets, with name tables invalidated on mesh swap.
static func apply_mesh(node:MeshInstance3D,values:Dictionary,allowed:Array=[])->void:
 if node.mesh==null:return
 var rid=node.mesh.get_rid().get_id();var names:Array
 if node.get_meta('expression_name_mesh',-1)==rid:names=node.get_meta('expression_name_table',[])
 else:
  names=[]
  for i in node.mesh.get_blend_shape_count():names.append(str(node.mesh.get_blend_shape_name(i)))
  node.set_meta('expression_name_mesh',rid);node.set_meta('expression_name_table',names)
 for i in names.size():
  var name_:String=names[i]
  if not allowed.is_empty() and not name_ in allowed:continue
  var value=clampf(float(values.get(name_,0.)),0.,1.)
  if node.get_blend_shape_value(i)!=value:node.set_blend_shape_value(i,value)
static func apply_tree(root:Node,values:Dictionary,allowed:Array=[])->void:
 if root is MeshInstance3D:apply_mesh(root,values,allowed)
 for child in root.get_children():apply_tree(child,values,allowed)
