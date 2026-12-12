extends RefCounted
## Distinct cut boundaries, rooted clump constructions and editable recipes.
const RECIPES={
 'Fantasy braid':{'asset':'design_fantasy_braid','length':.35,'reference_length':.35,'type':'mixed'},
 'Bald':{'asset':'crop','length':.02,'thinning':1.},
 'Buzz cut':{'asset':'crop','length':.02,'cut':'buzz'},
 'Crew cut':{'asset':'crop','length':.04,'cut':'crew','side_crop':.55},
 'Caesar cut':{'asset':'crop','length':.04,'cut':'caesar','fringe':.6,'side_crop':.35},
 'Side part':{'asset':'crop','length':.075,'cut':'side','part':.42,'sweep':.5},
 'Slicked back':{'asset':'crop','length':.075,'cut':'slick','side_crop':.35},
 'Undercut':{'asset':'crop','length':.11,'cut':'undercut','side_crop':.9},
 'Pompadour':{'asset':'crop','length':.13,'cut':'pomp','side_crop':.6},
 'Quiff':{'asset':'crop','length':.10,'cut':'quiff','sweep':.25,'side_crop':.4},
 'Flat top':{'asset':'crop','length':.08,'cut':'flat','side_crop':.7},
 'Faux hawk':{'asset':'crop','length':.12,'cut':'faux','side_crop':.6},
 'Mohawk':{'asset':'crop','length':.15,'cut':'mohawk','side_crop':1.},
 'Bowl cut':{'asset':'design_bowl','length':.12,'reference_length':.12,'type':'cut'},
 'Curtains':{'asset':'long','length':.065,'part':0.,'layering':.25},
 'Short bob':{'asset':'design_bob_short','length':.17,'reference_length':.17,'type':'cut'},
 'Blunt bob':{'asset':'design_bob_blunt','length':.23,'reference_length':.23,'type':'cut'},
 'Layered bob':{'asset':'design_bob_layered','length':.21,'reference_length':.21,'type':'cut','layering':.25},
 'Asymmetric cut':{'asset':'design_asymmetric','length':.21,'reference_length':.21,'type':'cut'},
 'Layered medium':{'asset':'long','length':.15,'layering':.6},
 'Wavy medium':{'asset':'long','length':.16,'curl':.65,'layering':.35},
 'Long layered':{'asset':'long','length':.32,'layering':.65},
 'Long side part':{'asset':'long','length':.32,'part':.65,'sweep':.2},
 'Long wavy':{'asset':'long','length':.32,'curl':.65,'layering':.3},
 'Long curly':{'asset':'design_curly_locks','length':.30,'reference_length':.30,'type':'free'},
 'Pixie cut':{'asset':'crop','length':.035,'cut':'pixie','side_crop':.7,'fringe':.4,'sweep':.4},
 'Mullet':{'asset':'design_mullet','length':.28,'reference_length':.28,'type':'cut'},
 'Wolf cut':{'asset':'design_wolf','length':.25,'reference_length':.25,'type':'cut','curl':.2},
 'Shag':{'asset':'design_shag','length':.21,'reference_length':.21,'type':'cut','curl':.25},
 'Afro':{'asset':'coily','length':.15,'volume':.55},
 'Short coils':{'asset':'coily','length':.055},
 'Locs':{'asset':'design_locs','length':.30,'reference_length':.30,'type':'free'},
 'Braided locks':{'asset':'design_braided_locks','length':.30,'reference_length':.30,'type':'free'},
 'Cornrows':{'asset':'design_cornrows','length':.08,'reference_length':.08,'type':'rows'},
 'Boxer braids':{'asset':'design_boxer_braids','length':.30,'reference_length':.30,'type':'free'},
 'High ponytail':{'asset':'design_pony_high','length':.28,'reference_length':.28,'type':'free'},
 'Low ponytail':{'asset':'design_pony_low','length':.28,'reference_length':.28,'type':'free'},
 'Pigtails':{'asset':'design_pigtails','length':.28,'reference_length':.28,'type':'free'},
 'Coiled bun':{'asset':'design_bun','length':.065,'reference_length':.065,'type':'knot'},
 'High bun':{'asset':'design_high_bun','length':.065,'reference_length':.065,'type':'knot'},
 'Top knot':{'asset':'design_high_bun','length':.047,'reference_length':.065,'type':'knot'},
 'Messy bun':{'asset':'design_bun','length':.075,'reference_length':.065,'type':'knot','curl':.55,'volume':.2},
 'Space buns':{'asset':'design_space_buns','length':.055,'reference_length':.055,'type':'knot'},
 'Half-up half-down':{'asset':'design_half_up','length':.30,'reference_length':.30,'type':'mixed'}
}
static func names()->Array:return RECIPES.keys()
static func recipe(name_:String)->Dictionary:return RECIPES.get(name_,{})
static func fields()->Array:return ['side_crop','back_crop','fringe','layering','asymmetry','tail_spread']
static func position(p:Vector3,root:Vector3,freedom:float,row:Dictionary,top:float,back:float,tag:int=0)->Vector3:
 var spec=recipe(str(row.preset));var asset=str(spec.get('asset',''));var cut=str(spec.get('cut',''))
 if asset.begins_with('design_'):
  var ratio=float(row.length)/float(spec.get('reference_length',row.length));var kind=str(spec.get('type','free'))
  if kind=='knot':p=root+(p-root)*lerpf(1.,clampf(ratio,.4,2.2),freedom)
  elif kind=='cut':
   var anchor=top-.13;p.y=lerpf(p.y,anchor+(p.y-anchor)*ratio,freedom)
  elif kind in ['free','mixed']:
   # Keep crown/row segments rooted; alter free hanging lengths, not scalp size.
   var hanging=smoothstep(top-.10,top-.22,p.y)*freedom;p.y=root.y+(p.y-root.y)*lerpf(1.,ratio,hanging)
 if tag>0 and str(spec.get('type','')) in ['free','mixed']:
  p.x+=float(row.get('tail_spread',0.))*(p.x-root.x)*.8*freedom
 if tag==2 and str(spec.get('type',''))=='cut':p.y-=float(row.get('fringe',0.))*.045*freedom
 var side=smoothstep(.032,.068,absf(root.x))
 var front=smoothstep(back+.09,back+.17,root.z)
 if cut=='buzz':p=root+(p-root)*.18
 if not cut.is_empty():
  p=root+(p-root)*lerpf(1.,.15,clampf(side*float(row.get('side_crop',0.))+(1.-smoothstep(back+.035,back+.095,root.z))*float(row.get('back_crop',0.)),0.,1.))
  if cut=='slick':p.z-=.035*front*freedom
  elif cut in ['pomp','quiff']:p.y+=(.026 if cut=='pomp' else .018)*front*freedom;p.z-=.018*front*freedom
  elif cut=='flat':p.y=lerpf(p.y,top+.025,freedom*(1.-side*.4))
  elif cut in ['faux','mohawk']:
   var crest=1.-smoothstep(.008,.045,absf(p.x));p.y+=.035*crest*freedom;p.x*=1.-.25*freedom*crest
  var fringe=float(row.get('fringe',0.))*front*freedom;p.y-=.035*fringe;p.z+=.015*fringe
 var free=smoothstep(.025,.10,p.distance_to(root))*freedom
 var layers=float(row.get('layering',0.));p.y+=layers*.04*(.5+.5*sin(root.x*57.+root.z*37.))*free
 p.y+=float(row.get('asymmetry',0.))*.075*clampf(root.x/.06,-1.,1.)*free
 return p
static func coverage(root:Vector3,row:Dictionary)->float:
 if row.preset=='Bald':return 0.
 var cut=str(recipe(str(row.preset)).get('cut',''))
 if cut=='mohawk':return 1.-smoothstep(.018,.034,absf(root.x))
 return 1.
