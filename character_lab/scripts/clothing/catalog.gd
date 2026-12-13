extends RefCounted
## Stable first-cohort identities; source-derived construction diagrams, not renders.
const FABRICS=['jersey','denim','canvas','rib_knit','fleece','leather','twill','satin']
const DEFINITIONS={
 'top':[['crew_tee','Crew T-shirt','Short sleeves, crew neck and separate bound neck edge','jersey'],['tank','Tank top','Sleeveless torso with open armholes and bound neck','jersey'],['long_sleeve','Long-sleeve shirt','Wrist-length sleeves and separate cuffs','rib_knit'],['polo','Polo shirt','Short sleeves, open placket, folded collar and buttons','jersey'],['button_shirt','Button shirt','Long sleeves, full front placket, folded collar and buttons','twill'],['hoodie','Hooded sweatshirt','Long sleeves, rib cuffs, waistband, draped down hood and pocket','fleece']],
 'pants':[['trousers','Trousers','Full-length straight legs, waistband and fly','twill'],['jeans','Jeans','Full-length denim legs, waistband, fly and rear pockets','denim'],['shorts','Shorts','Above-knee open legs and waistband','canvas'],['joggers','Joggers','Tapered legs, ankle cuffs, elastic waistband and cord','fleece']],
 'shoes':[['low_sneaker','Low sneakers','Paired low uppers, shaped ankle openings, layered soles and laces','canvas'],['ankle_boot','Ankle boots','Paired tall ankle uppers, shaped collars, soles and laces','leather'],['slip_on','Slip-on shoes','Paired low open instep uppers and soles','leather']],
 'gloves':[['full_gloves','Full gloves','Paired five-finger closed shells and wrist cuffs','leather'],['fingerless','Fingerless gloves','Paired palm shells with five independently open finger ends','leather'],['long_gloves','Long gloves','Paired five-finger closed shells extending along forearms','rib_knit']]}
static func slots()->Array:return ['top','pants','shoes','gloves']
static func _float(id:String,label:String,value:float,min_:float=0.,max_:float=1.)->Dictionary:return {'id':id,'label':label,'type':'float','default':value,'min':min_,'max':max_,'step':.025}
static func styles(slot:String)->Array:
 var output=[]
 for row in DEFINITIONS.get(slot,[]):
  var properties=[{'id':'material.fabric','label':'Fabric','type':'enum','default':row[3],'options':FABRICS},{'id':'material.color','label':'Color','type':'color','default':'#738192'},_float('material.roughness','Roughness',.65,.2,1.),_float('fit.ease','Ease',.35),_float('fit.thickness','Thickness',.35)]
  if slot=='top' and row[0]!='tank':properties.append(_float('fit.sleeve_volume','Sleeve volume',.3))
  if slot=='pants':properties.append(_float('fit.leg_volume','Leg volume',.3))
  if slot=='shoes':properties.append(_float('fit.sole','Sole thickness',.35))
  if slot=='gloves':properties.append(_float('fit.cuff','Cuff volume',.25))
  output.append({'id':row[0],'label':row[1],'construction':row[2],'fabric':row[3],'uv_layout_version':1,'icon_path':'res://character_lab/assets/clothing/icons/'+slot+'_'+row[0]+'.png','properties':properties})
 return output
static func style(slot:String,id:String)->Dictionary:
 for row in styles(slot):
  if row.id==id:return row
 return {}
static func icon(slot:String,id:String):
 var path='res://character_lab/assets/clothing/icons/'+slot+'_'+id+'.png'
 return load(path) if ResourceLoader.exists(path) else null
static func fabric_icon(id:String):
 var path='res://character_lab/assets/clothing/fabrics/'+id+'_preview.png'
 return load(path) if ResourceLoader.exists(path) else null
