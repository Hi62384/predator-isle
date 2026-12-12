from pathlib import Path
import json
R=Path(__file__).resolve().parents[1];p=R/'tools/family_review_cases.json';pages=json.loads(p.read_text())
def key(x):return (x['title'],tuple(x['ids']),tuple(x['profiles']))
keys={key(x) for x in pages}
def add(x):
 if key(x) not in keys:pages.append(x);keys.add(key(x))
add(dict(title='Compound bow profiles — authored cam modules',ids=['compound_bow']*3,profiles=['compact','hunting','long']))
add(dict(title='Compound crossbow profiles — authored exterior assemblies',ids=['compound_crossbow']*3,profiles=['compact','hunting','heavy']))
add(dict(title='Archery accessories — separate compatible visual modules',ids=['compound_bow','compound_bow','traditional_crossbow','compound_crossbow'],profiles=['hunting','hunting','historical','heavy'],overrides=[{'attachments':{'bow_sight':True,'bow_stabilizer':True,'archery_quiver':True}},{'attachments':{'arrow_feed_magazine':True}},{'components':{'lever_reload':{'enabled':True,'material_id':'steel'}},'attachments':{'bolt_magazine':True}},{'components':{'crank_reload':{'enabled':True,'material_id':'steel'}},'attachments':{'bolt_magazine':True}}]))
for name in ['survival_fiber_review_cases','container_review_cases']:
 for page in json.loads((R/('tools/'+name+'.json')).read_text()):add(page)
rows=json.loads((R/'tools/shelter_transport_review_cases.json').read_text())
for family in dict.fromkeys(x['family_id'] for x in rows):
 selected=[x for x in rows if x['family_id']==family]
 for start in range(0,len(selected),4):
  chunk=selected[start:start+4];add(dict(title=family.replace('_',' ').title()+' — actual constructed profiles',ids=[family]*len(chunk),profiles=[x['profile_id'] for x in chunk],overrides=[dict(seed=x['seed'],condition=x['condition'],quality=x['quality']) for x in chunk]))
p.write_text(json.dumps(pages,indent=2)+'\n');print(len(pages),sum(len(x['ids']) for x in pages))
