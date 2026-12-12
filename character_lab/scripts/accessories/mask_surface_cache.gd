extends RefCounted
## Worker-local, bounded immutable support rows for the current fitting snapshot.
## Meshes, materials, skin weights and mutable strap support contexts stay uncached.
const LIMIT=12
static func request(fit:Dictionary,kind:String,item:Dictionary,controls:Array)->Dictionary:
 if fit.get('bypass_mask_surface_cache',false):return {'bypass':true,'value':{}}
 if not fit.has('mask_surface_cache'):fit.mask_surface_cache={'entries':{},'hits':0,'builds':0}
 var state:Dictionary=fit.mask_surface_cache;var query=fit.get('visible_query',fit.query);var parameters=[]
 for id in controls:parameters.append(item.parameters.get(id))
 var signature=[kind,int(item.detail),int(fit.get('key',0)),query.get_instance_id() if query!=null else 0,fit.center,fit.front,fit.eye_y,fit.get('eyes',[]),fit.get('eye_bounds',[]),parameters]
 var key=hash(signature);var found:Dictionary=state.entries.get(key,{})
 # Keep exact signatures alongside hash lookup: collisions cannot return an
 # unrelated support surface. All entries die with the body/quality fit snapshot.
 if not found.is_empty() and found.signature==signature:
  state.hits+=1
  return {'key':key,'signature':signature,'value':found.value.duplicate(true)}
 return {'key':key,'signature':signature,'value':{}}
static func store_surface(fit:Dictionary,ticket:Dictionary,value:Dictionary)->void:
 if ticket.get('bypass',false):return
 var state:Dictionary=fit.mask_surface_cache
 if state.entries.size()>=LIMIT and not state.entries.has(ticket.key):state.entries.erase(state.entries.keys()[0])
 state.entries[ticket.key]={'signature':ticket.signature.duplicate(true),'value':value.duplicate(true)};state.builds+=1
