extends RefCounted
const Catalog=preload('res://character_lab/scripts/clothing/catalog.gd')
const Paint=preload('res://character_lab/scripts/markings/paint_surface_context.gd')
static func paint_defaults()->Dictionary:return Paint.defaults()
static func defaults()->Dictionary:
 var out={'version':1,'slots':{}}
 for slot in Catalog.slots():out.slots[slot]={'active_style':'none','items':{}}
 return out
static func ensure_item(state:Dictionary,slot:String,style_id:String,item_uuid:String='')->Dictionary:
 if not slot in Catalog.slots() or Catalog.style(slot,style_id).is_empty():return {}
 if not state.has('slots'):state.slots=defaults().slots
 if not state.slots.has(slot):state.slots[slot]={'active_style':'none','items':{}}
 var group:Dictionary=state.slots[slot]
 if group.items.has(style_id):return group.items[style_id]
 var item={'item_uuid':item_uuid if not item_uuid.is_empty() else slot+':'+style_id,'style_id':style_id,'uv_layout_version':1,'material':{},'fit':{},'paint_layers':paint_defaults()}
 var definition=Catalog.style(slot,style_id)
 for property in definition.properties:
  var parts:String=property.id;var group_key=parts.get_slice('.',0);var key=parts.get_slice('.',1);item[group_key][key]=property.default
 item.material.fabric=definition.fabric
 group.items[style_id]=item
 return item
static func validate(raw)->Dictionary:
 if not raw is Dictionary or raw.get('version',1)!=1 or not raw.get('slots',{}) is Dictionary:return {'ok':false,'error':'Invalid clothing state.'}
 var out=defaults();var seen={}
 for slot in Catalog.slots():
  var source=raw.get('slots',{}).get(slot,{})
  if not source is Dictionary or not source.get('items',{}) is Dictionary:return {'ok':false,'error':'Invalid clothing slot.'}
  var active=str(source.get('active_style','none'))
  if active!='none' and Catalog.style(slot,active).is_empty():return {'ok':false,'error':'Unknown clothing style: '+active}
  out.slots[slot].active_style=active
  for style_id in source.get('items',{}):
   var definition=Catalog.style(slot,str(style_id));var item=source.items[style_id]
   if definition.is_empty() or not item is Dictionary:return {'ok':false,'error':'Unknown or invalid retained clothing item.'}
   var uuid=item.get('item_uuid',slot+':'+str(style_id))
   if not uuid is String or uuid.is_empty() or uuid.length()>96 or seen.has(uuid):return {'ok':false,'error':'Invalid or duplicate clothing identity.'}
   seen[uuid]=true
   if item.get('style_id',style_id)!=style_id or item.get('uv_layout_version',1)!=1:return {'ok':false,'error':'Unsupported clothing UV layout.'}
   var clean=ensure_item(out,slot,str(style_id),uuid)
   for group in ['material','fit']:
    if not item.get(group,{}) is Dictionary:return {'ok':false,'error':'Invalid clothing property group.'}
   for property in definition.properties:
    var group=str(property.id).get_slice('.',0);var key=str(property.id).get_slice('.',1);var value=item.get(group,{}).get(key,clean[group][key])
    match property.type:
     'float':
      if not (value is float or value is int) or not is_finite(float(value)):return {'ok':false,'error':'Invalid clothing numeric property.'}
      value=clampf(float(value),property.min,property.max)
     'enum':
      if not value in property.options:return {'ok':false,'error':'Unknown clothing material.'}
     'color':
      if not value is String or not Color.html_is_valid(value):return {'ok':false,'error':'Invalid clothing color.'}
    clean[group][key]=value
   var paint=item.get('paint_layers',paint_defaults())
   if not paint is Dictionary:return {'ok':false,'error':'Invalid garment paint layers.'}
   var checked=Paint.validate(paint,1)
   if not checked.ok:return checked
   clean.paint_layers=checked.data
  if active!='none' and not out.slots[slot].items.has(active):
   var identity=slot+':'+active
   if seen.has(identity):return {'ok':false,'error':'Implicit active garment identity conflicts with another retained item.'}
   seen[identity]=true;ensure_item(out,slot,active)
 return {'ok':true,'data':out}
