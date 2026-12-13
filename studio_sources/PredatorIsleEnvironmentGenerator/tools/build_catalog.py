#!/usr/bin/env python3
"""Build deterministic catalog data. Lists transcribed from the supplied full brief.
No mesh/model presence is inferred from a definition.
"""
import json, re, math
from pathlib import Path

GROUPS = {'trees_temperate': ['Oak', 'Maple', 'Birch', 'Beech', 'Generic deciduous hardwood', 'Willow', 'Dead deciduous tree', 'Young deciduous sapling', 'Hollow tree', 'Forked tree', 'Twisted tree', 'Partially broken tree', 'Uprooted tree'], 'trees_conifer': ['Pine', 'Spruce', 'Fir', 'Dwarf conifer', 'Snow-covered conifer', 'Dead conifer', 'Wind-damaged conifer', 'Young conifer sapling', 'Ancient mountain pine', 'Twisted cliffside pine'], 'trees_tropical': ['Tropical hardwood', 'Giant rainforest tree', 'Buttress-root tree', 'Strangler fig', 'Multi-trunk rainforest tree', 'Coconut palm', 'Fan palm', 'Other tropical palm', 'Banana plant', 'Breadfruit tree', 'Papaya tree', 'Tropical fig', 'Frangipani tree', 'Mangrove'], 'trees_arid': ['Acacia', 'Baobab', 'Thorn tree', 'Desert-adapted tree', 'Dead savanna tree'], 'trees_wetland': ['Cypress', 'Swamp hardwood', 'Waterlogged tree', 'Leaning swamp tree', 'Tree with exposed wetland roots', 'Cypress knee clusters'], 'trees_variants': ['Burned tree', 'Charred tree', 'Frost-covered tree', 'Moss-covered tree', 'Vine-covered tree', 'Fungal-infested tree', 'Crystal-encrusted tree', 'Alien-infected tree', 'Petrified tree', 'Leafless wasteland tree', 'Abnormally swollen fictional tree'], 'grass': ['Short grass', 'Medium grass', 'Tall grass', 'Meadow grass', 'Bunchgrass', 'Dry grass', 'Yellow savanna grass', 'Tropical grass', 'Alpine grass', 'Marsh grass', 'Beach grass', 'Marram grass', 'Sea oats', 'Elephant grass', 'Wild wheat-like grass', 'Seed-bearing grass', 'Frost-covered grass', 'Dead grass', 'Sparse desert grass', 'Sedges', 'Cattails', 'Reeds'], 'shrubs': ['Small generic bush', 'Medium bush', 'Large dense bush', 'Berry bush', 'Flowering bush', 'Thorn bush', 'Bramble', 'Sagebrush', 'Rabbitbrush', 'Creosote-like desert shrub', 'Alpine shrub', 'Dwarf willow', 'Dwarf birch', 'Swamp shrub', 'Coastal shrub', 'Tropical shrub', 'Hibiscus shrub', 'Rhododendron', 'Azalea', 'Dead bush', 'Burned bush', 'Snow-covered bush', 'Alien-infested bush', 'Radiation-altered shrub'], 'flowers': ['Dandelion', 'Daisy', 'Buttercup', 'Poppy', 'Clover', 'Thistle', 'Wildflower clusters', 'Nettles', 'Plantain', 'Generic medicinal herbs', 'Mountain herbs', 'Tropical medicinal herbs', 'Coastal flowers', 'Sea thrift-like flowers', 'Alpine wildflowers', 'Desert wildflowers', 'Heliconia', 'Bird-of-paradise', 'Orchid', 'Flowering plum branches', 'Other small flowering plants'], 'special_plants': ['Ferns', 'Bracken', 'Tree ferns', 'Giant ferns', 'Broadleaf tropical plants', 'Monstera-like plants', 'Philodendron-like plants', 'Bromeliads', 'Air plants', 'Rattan', 'Agave', 'Yucca', 'Aloe-like succulents', 'Prickly pear cactus', 'Barrel cactus', 'Columnar cactus', 'Small desert succulents', 'Cushion plants', 'Liverworts', 'Creeping ground-cover plants', 'Hardy seedlings', 'Cotton-like fiber plants', 'Seed-bearing harvestable plants', 'Rubber/latex-producing plants'], 'aquatic': ['Water lilies', 'Duckweed clusters', 'Floating aquatic plant mats', 'Water hyacinth-like plants', 'Freshwater aquatic moss', 'Marine algae clusters', 'Seaweed', 'Kelp', 'Encrusting algae', 'Shallow-water aquatic vegetation'], 'wood': ['Fallen logs', 'Rotten logs', 'Hollow logs', 'Split logs', 'Deadwood', 'Driftwood', 'Broken branches', 'Twigs', 'Large sticks', 'Small sticks', 'Tree stumps', 'Broken stumps', 'Uprooted root balls', 'Exposed root networks', 'Giant tree roots', 'Hanging roots', 'Root curtains', 'Root pillars', 'Root bridges', 'Root tangles', 'Small creeping roots', 'Fine root hairs', 'Vine clusters', 'Climbing vines', 'Hanging vines', 'Lianas', 'Thick jungle vines', 'Thorny vines', 'Ivy growth', 'Root mats', 'Bark fragments', 'Wood chips', 'Rotten wood fragments', 'Fallen palm fronds'], 'rock_shapes': ['Tiny pebbles', 'Small stones', 'Rounded stones', 'Angular stones', 'Gravel clusters', 'Small boulders', 'Medium boulders', 'Giant boulders', 'Flat stone slabs', 'Broken stone slabs', 'Fractured stone blocks', 'Rock rubble', 'Rock piles', 'Standalone rock outcrops', 'Weathered rock columns', 'Standalone stone pillars', 'Fallen rock fragments', 'Talus rock clusters', 'Glacially worn boulders', 'Water-rounded rocks', 'Wave-worn shoreline rocks', 'Cliff-fall debris boulders'], 'rock_materials': ['Granite', 'Basalt', 'Limestone', 'Sandstone', 'Slate', 'Shale', 'Marble', 'Claystone', 'Mudstone', 'Quartz-rich rock', 'Obsidian', 'Pumice', 'Scoria', 'Fossil-bearing sedimentary rock', 'Petrified wood', 'Mineral-encrusted stone', 'Volcanic glass', 'Salt-encrusted stone', 'Sulfur-encrusted stone'], 'metal_ores': ['Iron', 'Copper', 'Titanium', 'Gold', 'Silver', 'Tin', 'Aluminum/bauxite', 'Lead', 'Zinc', 'Nickel', 'Tungsten', 'Uranium'], 'fuel_ores': ['Coal', 'Graphite', 'Natural bitumen', 'Oil-bearing rock'], 'industrial_ores': ['Sulfur', 'Quartz', 'Flint/chert', 'Limestone', 'Gypsum', 'Salt/halite', 'Clay-bearing rock', 'Obsidian', 'Pumice', 'Basalt', 'Granite', 'Marble'], 'ore_shapes': ['Loose collectible fragments', 'Small ore-bearing rocks', 'Medium ore boulders', 'Large ore boulders', 'Ore clusters', 'Exposed mineral veins', 'Embedded mineral nodules', 'Mineral crusts', 'Rich ore outcrops', 'Placer mineral collections', 'Mineral-bearing gravel collections', 'Crystal-bearing rock', 'Geode-like deposits'], 'crystals': ['Small crystal fragments', 'Individual crystal shards', 'Crystal clusters', 'Large crystal clusters', 'Giant crystal spires', 'Standalone crystal pillars', 'Crystal plates', 'Crystal blades', 'Crystal needles', 'Branching crystals', 'Crystal flowers', 'Crystal crusts', 'Crystal-covered rocks', 'Embedded crystal deposits', 'Geodes', 'Broken geodes', 'Crystal-lined cavity inserts', 'Crystal rubble', 'Crystalline gravel', 'Crystal growth attached to vegetation', 'Crystal-infused alien matter'], 'cave': ['Stalactites', 'Stalagmites', 'Cave columns', 'Flowstone', 'Cave curtains', 'Soda straws', 'Helictites', 'Cave popcorn deposits', 'Mineral nodules', 'Calcite clusters', 'Gypsum formations', 'Salt stalactites', 'Salt stalagmites', 'Salt columns', 'Halite clusters', 'Sulfur mineral clusters', 'Lava stalactites', 'Lava stalagmites', 'Volcanic drip formations', 'Ice stalactites', 'Icicles', 'Frozen hanging formations', 'Mineral crust patches', 'Mineral-coated rock pillars', 'Water-eroded standalone cave stones', 'Small rock overhang decorations'], 'fungus': ['Small mushrooms', 'Medium mushrooms', 'Large mushrooms', 'Giant mushrooms', 'Giant mushroom trees', 'Wide-capped mushrooms', 'Tall stalk mushrooms', 'Hollow mushroom stalks', 'Mushroom clusters', 'Mushroom carpets', 'Shelf fungi', 'Bracket fungi', 'Puffballs', 'Giant puffballs', 'Club fungi', 'Coral-like fungi', 'Branching fungi', 'Fungal pillars', 'Fungal towers', 'Fungal mats', 'Mycelium patches', 'Mycelium threads', 'Fungal root-like networks', 'Hanging fungal strands', 'Mold patches', 'Spore sacs', 'Fungal fruiting bodies', 'Mushroom gill structures', 'Fungal growth covering wood', 'Fungal growth covering rock', 'Bioluminescent fungal variants', 'Fungal colonies integrated with insect nests'], 'insect': ['Giant termite mounds', 'Anthills', 'Colony entrance mounds', 'Mud towers', 'Mud chimneys', 'Ventilation chimneys', 'Hardened mud structures', 'Mud-and-resin walls', 'Resin walls', 'Colony support pillars', 'Large nest chambers as attachable interior lining modules', 'Tunnel entrance rims', 'Organic nest barriers', 'Fungal gardens', 'Silk-lined structures', 'Resin deposits', 'Resin drips', 'Egg clusters', 'Individual eggs', 'Egg casings', 'Giant egg sacs', 'Cocoon clusters', 'Web sheets', 'Web tunnels', 'Web curtains', 'Hanging silk strands', 'Silk bridges', 'Giant spider-web structures'], 'insect_remains': ['Molted exoskeletons', 'Insect shell fragments', 'Chitin plates', 'Giant mandible fragments', 'Wing fragments', 'Shed skins', 'Giant insect body-shell remains', 'Broken cocoon shells', 'Eggshell fragments'], 'insect_debris': ['Insect frass pellets', 'Nest debris', 'Resin droplets', 'Silk fragments', 'Excavated root fragments', 'Chitin fragments', 'Pheromone-marked surface patches'], 'alien_large': ['Organic growth columns', 'Alien biomass masses', 'Thick neural conduits', 'Brain-like neural masses', 'Organic towers', 'Giant vine bundles', 'Large root-like nerve networks', 'Membrane walls', 'Biological archways', 'Organic tissue bridges', 'Living tunnel lining modules', 'Large pulsating sacs', 'Hive communication organs', 'Organic support structures', "Biological chambers' surface modules", 'Large growth pods', 'Incubation structures', 'Neural junction masses', 'Large hollow organic structures'], 'alien_small': ['Tendrils', 'Small alien vines', 'Organic root bundles', 'Thin neural veins', 'Fleshy ridges', 'Inflated sacs', 'Bulbous growths', 'Sponge-like organic tissue', 'Holey organic overgrowth', 'Biological pores', 'Cavities', 'Organic nodules', 'Sensory nodes', 'Membrane flaps', 'Hanging organic strands', 'Root curtains', 'Slime masses', 'Slime-coated growths', 'Organic surface plates', 'Resin-like secretions', 'Egg-like pods', 'Face-like sensory structures', 'Retracted light-sensitive growths'], 'infected': ['Trees', 'Bushes', 'Rocks', 'Boulders', 'Fallen logs', 'Cave formations', 'Crystals', 'Ruins', 'Military machinery', 'Research equipment', 'Abandoned containers'], 'remains': ['Small bones', 'Large bones', 'Skulls', 'Jawbones', 'Vertebrae', 'Rib sections', 'Horns', 'Antlers', 'Teeth', 'Claws', 'Feathers', 'Shed scales', 'Shed skins', 'Eggs', 'Broken eggshells', 'Animal skeleton arrangements', 'Giant animal skeletons', 'Fossil skeletons', 'Fossil skulls', 'Fossil vertebrae', 'Fossil ribcages', 'Fossil teeth', 'Fossil claws', 'Fossil shells', 'Ammonites', 'Trilobites', 'Fossilized fish', 'Fossil eggs', 'Fossil nests', 'Plant fossils', 'Leaf fossils', 'Petrified wood', 'Embedded fossil fragments', 'Bone beds', 'Burrow entrance decorations', 'Animal dens', 'Ground nests', 'Tree nests', 'Bird nests', 'Bee nests', 'Wasp nests'], 'debris': ['Fallen leaves', 'Leaf piles as discrete scatter clusters', 'Pine needles', 'Pinecones', 'Acorns', 'Seeds', 'Seed pods', 'Fallen fruit', 'Coconut husks', 'Fallen petals', 'Dead flowers', 'Bark chips', 'Small twigs', 'Broken sticks', 'Plant fragments', 'Grass clippings', 'Dead reeds', 'Shells', 'Broken shells', 'Snail shells', 'Crab shells', 'Coral fragments', 'Empty sea urchin tests', 'Pebble clusters', 'Loose crystals', 'Mineral fragments', 'Volcanic fragments', 'Obsidian shards', 'Pumice pieces', 'Salt crystals', 'Sulfur fragments', 'Charcoal fragments', 'Broken fungal caps', 'Broken mushroom stems', 'Rotten wood chunks', 'Insect exoskeleton fragments', 'Small bone fragments', 'Driftwood fragments', 'Loose moss clumps', 'Floating vegetation debris as mesh objects'], 'harvest_plants': ['Trees', 'Bamboo', 'Bushes', 'Berry bushes', 'Fruit trees', 'Coconuts', 'Banana plants', 'Cacti', 'Grasses', 'Reeds', 'Cattails', 'Vines', 'Roots', 'Medicinal plants', 'Cotton-like plants', 'Seed-bearing plants', 'Rubber/latex plants', 'Resin-producing trees', 'Mushrooms', 'Giant mushrooms', 'Moss', 'Seaweed', 'Kelp'], 'harvest_ores': ['Common stone', 'All metallic ores', 'Coal', 'Sulfur', 'Salt', 'Quartz', 'Flint', 'Clay', 'Limestone', 'Obsidian', 'Crystal deposits', 'Specialized Erythra crystal deposits'], 'harvest_bio': ['Bones', 'Horns', 'Antlers', 'Feathers', 'Eggs', 'Shells', 'Chitin', 'Silk', 'Resin', 'Fungal tissue', 'Spores', 'Alien biomass', 'Alien resin', 'Alien neural tissue', 'Organic sacs', 'Specialized hive tissue'], 'salvage': ['Scrap metal', 'Broken machine parts', 'Damaged electronics', 'Abandoned tools', 'Supply containers', 'Crates', 'Vehicle wreck fragments', 'Mining equipment', 'Broken robots', 'Laboratory equipment'], 'containers': ['Wooden crates', 'Military supply crates', 'Supply boxes', 'Ammunition boxes', 'Metal storage containers', 'Barrels', 'Wooden chests', 'Lockers', 'Toolboxes', 'Supply lockers', 'Storage cabinets', 'Specimen containers', 'Damaged containers'], 'research': ['Research terminals', 'Computers', 'Monitors', 'Scientific instruments', 'Laboratory furniture', 'Laboratory tables', 'Specimen tanks', 'Generators', 'Teleportation equipment', 'Crystal extraction equipment', 'Security cameras', 'Spotlights', 'Floodlights', 'Antennas', 'Communication towers', 'Power equipment', 'Autonomous security robots', 'Drones', 'Broken robots', 'Industrial consoles'], 'mining': ['Mine carts', 'Rail modules', 'Mining drills', 'Mining supports', 'Ore containers', 'Conveyors', 'Rock crushers', 'Mining lamps', 'Industrial cables', 'Pipes', 'Pumps', 'Mining machines', 'Cranes'], 'settlement': ['Straw huts', 'Stick shelters', 'Tents', 'Tarps', 'Sleeping bags', 'Beds', 'Storage baskets', 'Campfire structures', 'Cooking equipment', 'Lanterns', 'Wooden fences', 'Primitive storage containers', 'Wooden doors', 'Windows', 'Wooden walls', 'Stone walls', 'Roof modules', 'Workbenches', 'Furnaces', 'Chairs', 'Tables', 'Barrels', 'Carts', 'Wells', 'Abandoned garden objects'], 'ruins': ['Modular bunker components', 'Concrete barriers', 'Watchtowers', 'Guard posts', 'Gates', 'Fencing', 'Utility poles', 'Roadside objects', 'Bridge components', 'Pipes', 'Cable connectors', 'Drainage structures', 'Broken signs', 'Warning signs', 'Broken wooden platforms', 'Rusted industrial supports', 'Vehicle wrecks', 'Damaged machinery', 'Broken industrial equipment', 'Scrapped metal objects'], 'cultural': ['Pagodas', 'Temple modules', 'Wooden bridges', 'Stone lanterns', 'Ancient stair modules', 'Ornamental gateways', 'Small shrines', 'Cliffside architectural modules', 'Hermit huts']}

ROOT = Path(__file__).resolve().parents[1]
def slug(s):
    return re.sub(r'[^a-z0-9]+', '_', s.lower()).strip('_')
SURFACE = ['Grass','Desert','Snow','Forest','Jungle','Savanna','Mountain range','Swamp','Rocky coast','Coastal dunes / beaches','Tropics','Badlands','Quarry','Wise Chinese Mountains','Volcanic','Spore forest','Radiation wasteland','Crystal wastes','Insect colony land','Alien infected biome']
CAVES = ['Crystal','Magma','Sunken','Sulfur','Salt','Abyssal rift','Fungal','Rootbound','Lush','Giant insect','Fossil','Tar','Alien hive','Sand','Underwater','Bioluminescent']
S = {slug(n): 'surface_'+slug(n) for n in SURFACE}
C = {slug(n): 'cave_'+slug(n) for n in CAVES}
def tags(*names):
    return [S.get(n,C.get(n,n)) for n in names]
ALL_S=list(S.values()); ALL_C=list(C.values()); ALL_B=ALL_S+ALL_C
TEMPERATE=tags('grass','forest','wise_chinese_mountains')
TROPICAL=tags('jungle','tropics'); ARID=tags('desert','badlands','savanna')
COLD=tags('snow','mountain_range','wise_chinese_mountains')
WET=tags('swamp'); COAST=tags('rocky_coast','coastal_dunes_beaches')
FUNGI=tags('forest','swamp','spore_forest','fungal','rootbound','lush','bioluminescent')
ROOTS=tags('forest','jungle','swamp','wise_chinese_mountains','rootbound','lush')
ALIEN=tags('alien_infected_biome','alien_hive')
INSECT=tags('insect_colony_land','giant_insect')
VOLCANIC=tags('volcanic','magma','sulfur')
CRYSTAL=tags('crystal_wastes','crystal','abyssal_rift')
GEOLOGICAL=ALL_B.copy()
PROPS=[]; BY_ID={}; RESOURCES={}; ASSETS={}; SOURCE_COVERAGE={}

RESOURCE_DATA={
 'iron':('basalt',['hematite','magnetite'],5.5,'#5a4140',['igneous','sedimentary','metamorphic'],['vein','ore_cluster','nodule','ore_boulder']),
 'copper':('granite',['malachite','azurite','chalcopyrite'],3.5,'#378a70',['hydrothermal','igneous'],['vein','ore_cluster','crust','ore_boulder']),
 'titanium':('basalt',['ilmenite','rutile'],6,'#585764',['igneous','placer'],['ore_boulder','ore_cluster','placer','gravel']),
 'gold':('granite',['quartz','native_gold','pyrite'],2.5,'#d4ab46',['hydrothermal','placer'],['vein','placer','gravel','ore_boulder']),
 'silver':('granite',['quartz','argentite','native_silver'],2.7,'#b6bac3',['hydrothermal'],['vein','ore_boulder','ore_cluster']),
 'tin':('granite',['cassiterite'],6.5,'#7e6963',['hydrothermal','placer'],['vein','placer','ore_boulder']),
 'aluminum_bauxite':('claystone',['gibbsite','boehmite'],2.5,'#b45d3e',['lateritic'],['nodule','crust','outcrop','ore_boulder']),
 'lead':('limestone',['galena'],2.5,'#717984',['hydrothermal','sedimentary'],['vein','ore_cluster','ore_boulder']),
 'zinc':('limestone',['sphalerite'],3.5,'#968250',['hydrothermal','sedimentary'],['vein','ore_cluster','ore_boulder']),
 'nickel':('basalt',['pentlandite','garnierite'],4,'#819372',['igneous','lateritic'],['vein','nodule','ore_boulder']),
 'tungsten':('granite',['wolframite','scheelite'],5,'#554a4b',['hydrothermal'],['vein','ore_cluster','ore_boulder']),
 'uranium':('granite',['uraninite','autunite'],5.5,'#7d8751',['igneous','sedimentary','hydrothermal'],['vein','crust','ore_boulder']),
 'coal':('shale',['carbonaceous_matter'],2.5,'#242324',['coal_bearing','sedimentary'],['vein','outcrop','ore_boulder']),
 'graphite':('slate',['graphite'],1.5,'#44484c',['metamorphic'],['vein','ore_boulder','crust']),
 'natural_bitumen':('sandstone',['bitumen'],1,'#211c19',['petroleum_bearing','sedimentary'],['nodule','crust','outcrop']),
 'oil_bearing_rock':('shale',['organic_carbon'],2.5,'#473c2e',['petroleum_bearing','sedimentary'],['vein','outcrop','ore_boulder']),
 'sulfur':('basalt',['native_sulfur','gypsum'],2,'#d8bd3b',['hydrothermal','volcanic'],['crust','ore_cluster','crystal_bearing']),
 'quartz':('granite',['quartz'],7,'#d5d9df',['hydrothermal','igneous','metamorphic'],['vein','crystal_bearing','geode','ore_cluster']),
 'flint_chert':('limestone',['chalcedony'],7,'#625e58',['sedimentary'],['nodule','gravel','ore_boulder']),
 'limestone':('limestone',['calcite'],3,'#b8af96',['sedimentary','carbonate'],['outcrop','ore_boulder','ore_rock']),
 'gypsum':('limestone',['gypsum'],2,'#ddd2c5',['evaporite','sedimentary'],['crust','crystal_bearing','ore_cluster']),
 'salt_halite':('salt',['halite'],2.5,'#d7ccc3',['evaporite'],['crust','crystal_bearing','ore_cluster']),
 'clay_bearing_rock':('claystone',['kaolinite','illite'],1.5,'#a7805e',['sedimentary','lateritic'],['crust','nodule','outcrop']),
 'obsidian':('obsidian',['volcanic_glass'],5.5,'#252631',['volcanic'],['ore_boulder','loose_fragment','outcrop']),
 'pumice':('pumice',['volcanic_glass'],6,'#9e9b8c',['volcanic'],['ore_boulder','gravel','loose_fragment']),
 'basalt':('basalt',['plagioclase','pyroxene'],6,'#414345',['volcanic','igneous'],['ore_boulder','outcrop','ore_cluster']),
 'granite':('granite',['feldspar','quartz','mica'],6.5,'#9a8c84',['igneous'],['ore_boulder','outcrop','ore_cluster']),
 'marble':('marble',['calcite','dolomite'],3,'#d3c8bc',['metamorphic'],['ore_boulder','outcrop','ore_rock']),
 'erythra_crystal':('quartz',['erythra_crystal'],7.5,'#c33b54',['erythra_deposit'],['crystal_bearing','geode','vein']),
 'prismatic_crystal':('quartz',['prismatic_crystal'],8,'#aaa6ed',['prismatic_deposit'],['crystal_bearing','geode','ore_cluster']),
 'peat':('mudstone',['organic_matter'],0.6,'#49382c',['peat_bearing'],['outcrop','crust']),
 'silt':('mudstone',['fine_silicates'],0.7,'#83715b',['sedimentary'],['crust','nodule']),
}
SHAPES=['loose_fragment','ore_rock','ore_boulder','ore_boulder','ore_cluster','vein','nodule','crust','outcrop','placer','gravel','crystal_bearing','geode']
for key,(host,secondary,hardness,color,geology,forms) in RESOURCE_DATA.items():
    RESOURCES[key]={'resource_id':key,'display_name':key.replace('_',' ').title(),'host_rock':host,'secondary_minerals':secondary,'hardness':hardness,'color':color,'geology_tags':geology,'applicable_node_shapes':list(dict.fromkeys(['loose_fragment','ore_rock']+forms)),'hazards':['radioactive'] if key=='uranium' else [],'harvesting_requirements':{'method':'mining','tool_tag':'pickaxe','minimum_power':round(hardness*.2,2)},'regeneration_rules':{'enabled':False}}

COLORS={'tree':'#776046','plant':'#65834a','root_vine':'#75604b','rock':'#8c8980','ore':'#8b7970','crystal':'#b4d5de','cave':'#bba989','fungus':'#b99880','insect':'#967045','alien':'#96826b','debris':'#887651','premade':'#8b8d88'}
DAMAGE={'tree':['undamaged','partially_chopped','heavily_chopped','fallen'],'ore':['undamaged','partially_fractured','heavily_fractured','depleted'],'crystal':['intact','chipped','partially_broken','destroyed']}

def resource(resource_type,method='gathering',amount=12,hardness=1,richness=0.5):
    r={'resource_type':resource_type,'resource_types':[resource_type],'size':1.0,'maximum_resources':amount,'remaining_resources':amount,'maximum_resource_amount':amount,'current_resource_amount':amount,'richness':richness,'hardness':hardness,'harvesting_requirements':{'method':method,'minimum_power':round(hardness*.2,2),'tool_tag':{'mining':'pickaxe','chopping':'axe','cutting':'blade','dismantling':'toolkit'}.get(method,'hands')},'current_condition':1.0,'depletion_state':'available','damage_state':'undamaged','world_persistence_id':'','regeneration_rules':{'enabled':method in ['picking','gathering'],'delay_seconds':86400.0 if method in ['picking','gathering'] else 0.0,'rate_per_second':0.001}}
    if resource_type in RESOURCES:
        r.update({k:RESOURCES[resource_type][k] for k in ['host_rock','secondary_minerals','hardness','harvesting_requirements']})
    return r

def add(name,family,category,biomes,method='procedural',params=None,mat=None,res=None,group='',ident=None,components=None,placement=None):
    pid=ident or family+'_'+slug(name)
    if pid in BY_ID:
        d=BY_ID[pid]; d['biome_tags']=sorted(set(d['biome_tags']+biomes)); d['source_groups']=sorted(set(d['source_groups']+[group])); SOURCE_COVERAGE.setdefault(group,[]).append(pid); return d
    params=dict(params or {}); biomes=list(dict.fromkeys(biomes))
    rules={'attachments':['floor'],'slope_degrees':[0,48],'elevation':[-12000,12000],'temperature':[-80,80],'humidity':[0,1],'water_proximity':[0,1000000],'water_depth':[-10000,0.15],'density_weight':1.0,'minimum_spacing':0.35,'exclusion_tags':[],'required_site_tags':[],'light_level':[0,1]}
    if family in ['tree']:rules.update({'slope_degrees':[0,42],'minimum_spacing':3.5,'density_weight':0.35})
    if family in ['rock','ore','crystal','cave']:rules['slope_degrees']=[0,90]
    if family in ['cave','alien','fungus','root_vine']:rules['attachments']=['floor','wall']
    if family=='premade':rules.update({'required_site_tags':['human_presence'],'minimum_spacing':1.5,'density_weight':0.1})
    rules.update(placement or {})
    d={'prop_id':pid,'display_name':name,'category':category,'generation_method':method,'generator_family':family,'biome_tags':biomes,'geology_tags':[],'premade_asset_path':'','required_components':components or [],'allowed_scale_range':[0.75,1.35],'generation_parameters':params,'material_profile':{'color':COLORS[family],'pattern':{'rock':'geological','ore':'mineral','tree':'bark','root_vine':'bark','plant':'foliage','fungus':'fungal','crystal':'crystal','cave':'layered','alien':'tissue','insect':'nest','debris':'organic'}.get(family,'manufactured'),'roughness':0.78,'metallic':0.0,**(mat or {})},'collision_profile':{'type':'convex' if family in ['rock','ore','crystal','cave'] else 'capsule' if family=='tree' else 'bounds','enabled_when':'promoted','static_only':True},'placement_rules':rules,'resource_definition':res or {},'interaction_type':(res or {}).get('harvesting_requirements',{}).get('method','none'),'damage_states':DAMAGE.get(family,['undamaged','damaged','heavily_damaged','depleted']),'destruction_behavior':{'mode':'fall_and_remove' if family=='tree' else 'replace_prepared_state','persistent_removal':True,'terrain_excavation':False},'lod_profile':{'levels':[{'quality':2,'distance':0},{'quality':1,'distance':35},{'quality':0,'distance':85}],'cull_distance':120 if family in ['plant','debris'] else 350,'variant_pool_size':16 if family in ['tree','ore'] else 12 if family in ['rock','plant'] else 8,'distant_strategy':'simplified_foliage' if family in ['plant','tree'] else 'low_mesh'},'source_groups':[group],'source_label':name,'asset_status':'procedural' if method=='procedural' else 'component_assembly' if method=='hybrid' else 'missing','authorship_note':'Definition is not a claim that a modeled asset exists.'}
    if method=='premade' or (method=='hybrid' and not components):
        aid=slug(name); path='res://assets/blender_premade/'+aid+'.glb'
        d['premade_asset_path']=path;d['asset_status']='missing';d['asset_id']=aid
        if method=='hybrid':d['required_components']=[aid]
        ASSETS[aid]={'asset_id':aid,'display_name':name,'file_path':path,'category':category,'default_scale':[1,1,1],'allowed_variation':['rotation','uniform_scale','material','dirt','rust','moss','snow','ash','damage','alien_overgrowth'],'collision_information':d['collision_profile'],'interaction_metadata':{'interaction_type':d['interaction_type']},'status':'missing','source':'Required external modeled asset; not supplied','export_policy':'block_when_missing'}
    BY_ID[pid]=d;PROPS.append(d);SOURCE_COVERAGE.setdefault(group,[]).append(pid);return d

def select_biomes(n,default):
    n=n.lower()
    if any(w in n for w in ['snow','frost','frozen','ice ','icicle','alpine','mountain','dwarf conifer','ancient mountain','cliffside pine']):return COLD
    if any(w in n for w in ['radiation','wasteland']):return tags('radiation_wasteland')
    if 'alien' in n:return ALIEN
    if any(w in n for w in ['crystal','petrified']):return CRYSTAL+tags('badlands')
    if any(w in n for w in ['burned','charred']):return VOLCANIC+tags('radiation_wasteland')
    if any(w in n for w in ['desert','agave','yucca','cactus','cacti','succulent','sagebrush','rabbitbrush','creosote']):return ARID
    if any(w in n for w in ['savanna','acacia','baobab','thorn tree','elephant grass']):return tags('savanna')
    if any(w in n for w in ['cypress','swamp','wetland','waterlogged','marsh','cattail','reed','sedge']):return WET
    if any(w in n for w in ['beach','coastal','marram','sea oats','sea thrift']):return COAST
    if any(w in n for w in ['tropical','rainforest','palm','banana','breadfruit','papaya','fig','frangipani','hibiscus','heliconia','bird-of-paradise','orchid','monstera','philodendron','bromeliad','rattan','rubber','latex','giant fern','tree fern']):return TROPICAL
    return default

def tree(n,g):
    lower=n.lower(); form='deciduous'; comp='leaf_ovate'
    if g=='trees_conifer':form='conifer';comp='leaf_needle'
    if 'palm' in lower:form='palm';comp='leaf_palm'
    if 'acacia' in lower or 'thorn tree' in lower:form='acacia';comp='leaf_lance'
    if 'baobab' in lower:form='baobab'
    if 'willow' in lower:form='willow';comp='leaf_lance'
    if 'mangrove' in lower or g=='trees_wetland':form='mangrove'
    if 'bamboo' in lower:form='bamboo';comp='leaf_lance'
    if 'oak' in lower or 'maple' in lower:comp='leaf_lobed'
    dead=any(w in lower for w in ['dead','leafless','charred','burned','petrified'])
    base={'trees_temperate':TEMPERATE,'trees_conifer':COLD+tags('forest'),'trees_tropical':TROPICAL,'trees_arid':ARID,'trees_wetland':WET,'trees_variants':TEMPERATE}[g]
    bs=select_biomes(n,base)
    if 'mangrove' in lower:bs=TROPICAL+WET+COAST
    params={'species':slug(n),'growth_form':form,'height':9.0,'trunk_radius':0.38,'trunk_taper':0.78,'trunk_curvature':0.14,'branch_count':18,'branch_angle':0.75,'branch_length':2.8,'canopy_density':0.8,'canopy_dimensions':[5,4,5],'leaf_density':0 if dead else 0.85,'leaf_size':0.45,'leaf_shape':comp,'root_density':7,'buttress_intensity':0.75 if 'buttress' in lower else 0.1,'age':0.65,'alive':not dead,'environmental_adaptation':bs[0],'component_paths':['res://assets/hybrid_components/'+comp+'.obj']}
    if any(w in lower for w in ['sapling','young','dwarf']):params.update({'height':3.0,'trunk_radius':0.12,'branch_count':9,'leaf_size':0.27})
    if 'giant' in lower:params.update({'height':19.0,'trunk_radius':0.9,'branch_count':28})
    if form=='baobab':params.update({'height':11,'trunk_radius':1.65,'branch_count':9,'canopy_density':0.55})
    if form=='palm':params.update({'height':8,'trunk_radius':0.25,'branch_count':10,'leaf_size':1.4})
    if form=='conifer':params.update({'branch_angle':1.12,'canopy_density':0.65,'leaf_size':0.28})
    if form=='acacia':params.update({'height':6,'branch_angle':1.05,'branch_length':4,'canopy_dimensions':[8,2,8]})
    if 'hollow' in lower:params['hollow']=True
    if 'broken' in lower:params['damage_level']=0.45
    if 'uprooted' in lower:params['uprooted']=True
    r=resource('wood','chopping',100,2)
    r['secondary_yields']=['resin','fiber']
    if any(w in lower for w in ['coconut','banana','breadfruit','papaya','fig']):r['secondary_yields']+=['fruit']
    add(n,'tree','Trees',bs,'hybrid',params,res=r,group=g,components=[comp])

for g in ['trees_temperate','trees_conifer','trees_tropical','trees_arid','trees_wetland','trees_variants']:
    for n in GROUPS[g]:tree(n,g)

for g,form,default in [('grass','grass',TEMPERATE+tags('savanna')),('shrubs','shrub',TEMPERATE),('flowers','flower',TEMPERATE),('special_plants','broadleaf',TEMPERATE+TROPICAL+tags('lush')),('aquatic','aquatic',WET+tags('sunken','underwater'))]:
    for n in GROUPS[g]:
        l=n.lower(); f=form;bs=select_biomes(n,default);co=['leaf_lance' if g=='grass' else 'leaf_ovate'];h=.65
        if any(w in l for w in ['fern','bracken']):f='fern';co=['leaf_fern_pinna','leaf_fern_simple'];h=1.2
        if any(w in l for w in ['agave','yucca','aloe','succulent']):f='agave';co=['leaf_lance'];h=1
        if 'cactus' in l:f='cactus';co=[];h=1.8
        if any(w in l for w in ['seaweed','kelp','marine algae']):f='kelp';bs=COAST+tags('underwater');co=['leaf_lance'];h=2
        if g=='flowers':co+=['petal'];h=.45
        if 'giant' in l or 'tree fern' in l:h=3.0
        if any(w in l for w in ['tall','elephant']):h=1.8
        if any(w in l for w in ['short','cushion','duckweed','creeping','moss','liverwort']):h=.18
        if g=='shrubs':h=1.4
        if 'large' in l:h*=1.6
        if 'small' in l:h*=.7
        params={'growth_form':f,'height':h,'blade_count':18,'blade_width':0.035,'blade_curvature':0.4,'density':0.75,'age':0.5,'seed_head_probability':0.25,'wind_response':0.65,'leaf_size':.28,'flower_color':'#d2b9cf','component_paths':['res://assets/hybrid_components/'+c+'.obj' for c in co]}
        method='hybrid' if co else 'procedural'
        yieldtype='fiber';interaction='cutting'
        if g=='flowers':yieldtype='medicinal_herbs' if 'herb' in l or 'medicinal' in l else 'flowers';interaction='picking'
        if 'berry' in l:yieldtype='berries';interaction='picking'
        if 'cotton' in l:yieldtype='cotton';interaction='picking'
        if 'seed' in l:yieldtype='seeds'
        if 'latex' in l or 'rubber' in l:yieldtype='latex';interaction='collecting_fluids'
        rules={'minimum_spacing':.2,'density_weight':2.5 if g=='grass' else 1}
        if g=='aquatic':rules.update({'attachments':['water','floor'],'water_proximity':[0,1.5],'water_depth':[0.01,15]})
        if f=='aquatic':rules['water_depth']=[0.01,3]
        if 'kelp' in l:rules['light_level']=[.25,1]
        if 'lush' in [b.replace('cave_','') for b in bs] and g=='flowers':rules['light_level']=[.35,1]
        add(n,'plant',{'grass':'Grasses','shrubs':'Shrubs','flowers':'Flowers and herbs','special_plants':'Specialized plants','aquatic':'Aquatic plants'}[g],bs,method,params,res=resource(yieldtype,interaction,12,.4),group=g,components=co,placement=rules)

for n in GROUPS['wood']:
    l=n.lower();form='root_network';bs=ROOTS;params={}
    if any(w in l for w in ['log','deadwood','driftwood']):form='log';bs=ALL_S+tags('rootbound','lush','sunken','underwater','tar')
    elif 'stump' in l:form='stump';bs=TEMPERATE+TROPICAL+tags('swamp')
    elif any(w in l for w in ['vine','liana','ivy']):form='ivy' if 'ivy' in l else 'vine';bs=TROPICAL+tags('forest','swamp','lush','rootbound')
    elif any(w in l for w in ['hanging','curtain','hair']):form='root_curtain'
    elif any(w in l for w in ['twig','stick','branch','bark','chip','fragment','frond']):form='log';params['height']=1.2
    params.update({'growth_form':form,'height':params.get('height',3.2),'trunk_radius':.24 if form=='log' else .14,'branch_count':9,'root_density':14,'curve':.45,'decay':.75 if 'rotten' in l else .1,'hollow':'hollow' in l,'split':'split' in l})
    rules={'attachments':['ceiling','wall'] if form=='root_curtain' else ['floor','wall'],'water_depth':[-10000,12] if 'driftwood' in l else [-10000,.25]}
    add(n,'root_vine','Wood, roots and vines',bs,params=params,res=resource('wood' if form in ['log','stump'] else 'fiber','chopping' if form in ['log','stump'] else 'cutting',45,1.5),group='wood',placement=rules)

ROCK_MATERIAL={'granite':'#938780','basalt':'#47484a','limestone':'#b8af96','sandstone':'#b18d68','slate':'#646c71','shale':'#6e6a66','marble':'#d4c8be','claystone':'#aa795c','mudstone':'#85715b','quartz_rich_rock':'#c8bcb1','obsidian':'#242730','pumice':'#aeab9d','scoria':'#743e31','fossil_bearing_sedimentary_rock':'#9f8d75','petrified_wood':'#9e765b','mineral_encrusted_stone':'#909483','volcanic_glass':'#29303a','salt_encrusted_stone':'#c9bfb2','sulfur_encrusted_stone':'#aba34d'}
for g in ['rock_shapes','rock_materials']:
    for n in GROUPS[g]:
        l=n.lower();rt=slug(n) if g=='rock_materials' else 'granite';rt={'quartz_rich_rock':'quartz','volcanic_glass':'obsidian','salt_encrusted_stone':'salt','sulfur_encrusted_stone':'sulfur','fossil_bearing_sedimentary_rock':'limestone','mineral_encrusted_stone':'limestone'}.get(rt,rt)
        form='boulder'
        for word,shape in [('pebble','pebble'),('rounded','rounded'),('angular','angular'),('slab','slab'),('block','fractured'),('fractured','fractured'),('rubble','rubble'),('pile','pile'),('cluster','pile'),('outcrop','outcrop'),('column','column'),('pillar','column')]:
            if word in l:form=shape
        bs=VOLCANIC if rt in ['basalt','obsidian','pumice','scoria'] else tags('badlands','desert','sand','fossil') if rt in ['sandstone','shale','claystone','petrified_wood'] else GEOLOGICAL
        if rt=='salt':bs=COAST+tags('desert','salt')
        if rt=='sulfur':bs=VOLCANIC
        if 'fossil-bearing' in l:bs=tags('badlands','fossil','sand')
        if 'shoreline' in l or 'wave' in l:bs=COAST
        if 'water-rounded' in l:bs=WET+COAST+tags('sunken','underwater')
        params={'rock_type':rt,'shape':form,'count':7 if form in ['pile','rubble'] else 1,'angularity':.8 if rt in ['basalt','obsidian','slate'] or form=='angular' else .4,'strata':.8 if rt in ['sandstone','shale','slate','limestone'] else .15,'fracture':.6 if form=='fractured' else .25}
        if any(w in l for w in ['tiny','pebble','gravel']):params['scale_hint']=.2
        if 'giant' in l:params['scale_hint']=3.5
        mat={'color':ROCK_MATERIAL.get(slug(n),'#8f8b82'),'roughness':.18 if rt=='obsidian' else .84}
        d=add(n,'rock','Rocks and geology',bs,params=params,mat=mat,res=resource('stone','mining',60,5),group=g,placement={'water_depth':[-10000,10000]})
        d['geology_tags']=['host:'+rt] if g=='rock_materials' else []

for g in ['metal_ores','fuel_ores','industrial_ores']:
    for n in GROUPS[g]:
        key=slug(n);rd=RESOURCES[key];params={'resource_type':key,'host_rock':rd['host_rock'],'secondary_minerals':rd['secondary_minerals'],'node_shape':'vein' if key in ['gold','silver','coal','graphite'] else 'ore_boulder','richness':.42 if key=='gold' else .6,'hardness':rd['hardness'],'applicable_node_shapes':rd['applicable_node_shapes']}
        d=add(n,'ore','Ores and resources',GEOLOGICAL,params=params,mat={'color':rd['color'],'pattern':'mineral','metallic':.25 if g=='metal_ores' else .05},res=resource(key,'mining',80,rd['hardness'],params['richness']),group=g)
        d['geology_tags']=['resource:'+key];d['placement_rules']['density_weight']=.05 if key in ['gold','uranium','tungsten'] else .3
        for shape in rd['applicable_node_shapes']:
            sd=add(n+' — '+shape.replace('_',' ').title(),'ore','Resource shape presets',GEOLOGICAL,params={**params,'node_shape':shape},mat=d['material_profile'],res=d['resource_definition'].copy(),group='resource_shape_presets',ident='ore_'+key+'__'+shape)
            sd['geology_tags']=d['geology_tags'];sd['placement_rules']['density_weight']=0.0 # explicit presets; base mineral handles population
for n,shape in zip(GROUPS['ore_shapes'],SHAPES):
    d=add(n,'ore','Resource shape presets',GEOLOGICAL,params={'resource_type':'iron','host_rock':'basalt','node_shape':shape,'richness':.5,'hardness':5.5},res=resource('iron','mining',50,5.5),group='ore_shapes')
    d['geology_tags']=['resource:iron'];d['placement_rules']['density_weight']=0.0

for n in GROUPS['crystals']+['Rainbow/Prismatic Crystal','Specialized Erythra crystal deposits','Clear quartz crystals','Amethyst crystals','Rose quartz crystals','Smoky quartz crystals','Citrine crystals','Blue crystal deposits','Green crystal deposits','Red crystal deposits']:
    l=n.lower();habit='prism'
    for word,h in [('blade','blade'),('needle','needle'),('plate','plate'),('branch','branching'),('flower','flower'),('crust','crust'),('geode','geode'),('cavity','geode')]:
        if word in l:habit=h
    key='prismatic_crystal' if 'prismatic' in l else 'erythra_crystal' if 'erythra' in l else 'quartz'
    color='#b5cbd4'
    for word,c in [('amethyst','#9270b8'),('rose','#d7a8b4'),('smoky','#7c7475'),('citrine','#c5aa58'),('blue','#6d9cbf'),('green','#74a790'),('red','#bb6665'),('erythra','#c33b54')]:
        if word in l:color=c
    density=16 if 'large' in l else 1 if any(w in l for w in ['individual','spire','pillar']) else 9
    d=add(n,'crystal','Crystals',ALIEN if 'alien' in l else CRYSTAL,params={'habit':habit,'facets':6,'cluster_density':density,'color':color,'luminescence':.15 if key!='quartz' else 0,'prismatic':key=='prismatic_crystal','resource_type':key,'height':4 if any(w in l for w in ['giant','pillar']) else 1.8},mat={'color':color,'roughness':.2,'metallic':.15,'transparency':.15},res=resource(key,'mining',40,7),group='crystals' if n in GROUPS['crystals'] else 'crystal_variants')
    d['geology_tags']=['resource:'+key]
    if key=='prismatic_crystal':d['placement_rules']['density_weight']=.015
    if 'vegetation' in l:d['placement_rules']['attachments']=['prop']

for n in GROUPS['cave']:
    l=n.lower();morph='stalagmite';mineral='calcite'
    for word,form in [('stalactite','stalactite'),('hanging','stalactite'),('icicle','stalactite'),('column','column'),('pillar','column'),('flowstone','flowstone'),('curtain','curtain'),('straw','straw'),('helictite','helictite'),('popcorn','popcorn'),('nodule','nodule'),('cluster','nodule'),('crust','crust'),('overhang','curtain')]:
        if word in l:morph=form
    for word in ['gypsum','salt','sulfur','lava','ice']:
        if word in l:mineral=word
    if 'halite' in l:mineral='salt'
    if 'volcanic' in l:mineral='lava'
    if 'frozen' in l or 'icicle' in l:mineral='ice'
    if n in ['Calcite clusters','Gypsum formations','Halite clusters','Sulfur mineral clusters']:morph='crystal'
    if n=='Water-eroded standalone cave stones':morph='stone'
    if n=='Small rock overhang decorations':morph='flowstone'
    bs=tags('salt') if mineral=='salt' else VOLCANIC if mineral in ['lava','sulfur'] else COLD if mineral=='ice' else ALL_C
    att=['ceiling'] if morph in ['stalactite','straw'] else ['wall'] if morph in ['flowstone','curtain','crust'] else ['floor','wall'] if morph in ['nodule','popcorn','helictite'] else ['floor']
    add(n,'cave','Cave formations',bs,params={'morphology':morph,'mineral':mineral,'count':7 if morph in ['straw','popcorn','nodule'] else 1,'height':2.6},res=resource('stone' if mineral in ['calcite','lava','ice'] else mineral,'mining',35,3),group='cave',placement={'attachments':att,'water_depth':[-10000,40]})

for n in GROUPS['fungus']:
    l=n.lower();form='mushroom'
    for words,f in [(['shelf','bracket'],'shelf'),(['puffball','spore sac'],'puffball'),(['coral','branching'],'coral'),(['mycelium','thread','network','mat','mold','strand'],'mycelium'),(['club','pillar','tower'],'club')]:
        if any(w in l for w in words):form=f
    bs=INSECT if 'insect' in l else FUNGI
    height=5 if 'giant' in l or 'tower' in l or 'pillar' in l else .65
    add(n,'fungus','Fungi',bs,params={'growth_form':form,'height':height,'cluster_density':12 if any(w in l for w in ['carpet','cluster','mat']) else 4,'cap_width':2.2 if 'wide' in l else 1.2,'luminescence':.6 if 'bioluminescent' in l else 0,'hollow':'hollow' in l},res=resource('fungal_tissue','gathering',35,.7),group='fungus',placement={'attachments':['ceiling','wall'] if 'hanging' in l else ['wall','prop'] if form=='shelf' or 'covering' in l else ['floor'],'humidity':[.35,1]})

for g in ['insect','insect_debris']:
    for n in GROUPS[g]:
        l=n.lower();form='mound'
        for word,f in [('chimney','chimney'),('tower','chimney'),('pillar','pillar'),('wall','wall'),('lining','lining'),('rim','rim'),('barrier','wall'),('garden','garden'),('resin','resin'),('egg','egg'),('cocoon','cocoon'),('web','web'),('silk','web'),('pellet','pellet'),('debris','debris'),('fragment','debris'),('patch','patch')]:
            if word in l:form=f
        rtype='silk' if any(w in l for w in ['silk','web']) else 'resin' if 'resin' in l else 'eggs' if 'egg' in l else 'chitin' if 'chitin' in l else 'organic_matter'
        add(n,'insect','Insect colony',INSECT+tags('savanna','jungle') if 'termite' in l or 'anthill' in l else INSECT,params={'growth_form':form,'structure':form,'count':12 if 'cluster' in l else 1,'height':3 if any(w in l for w in ['giant','tower','pillar']) else 1.5},res=resource(rtype,'cutting' if rtype=='silk' else 'gathering',30,1),group=g,placement={'attachments':['ceiling','wall'] if 'hanging' in l else ['floor','wall'],'required_site_tags':[]})
for n in GROUPS['insect_remains']:
    add(n,'insect','Insect remains',INSECT,'hybrid',res=resource('chitin','breaking',35,1.8),group='insect_remains')

for g in ['alien_large','alien_small']:
    for n in GROUPS[g]:
        l=n.lower();form='biomass'
        for word,f in [('column','column'),('tower','column'),('conduit','conduit'),('neural','neural'),('brain','neural'),('vine','tendril'),('root','tendril'),('nerve','neural'),('tendril','tendril'),('membrane','membrane'),('wall','membrane'),('lining','membrane'),('bridge','bridge'),('arch','arch'),('sac','sac'),('pod','pod'),('sponge','sponge'),('porous','sponge'),('holey','sponge'),('cavit','sponge'),('sensory','sensory'),('slime','slime'),('plate','armor'),('resin','resin')]:
            if word in l:form=f
        rtype='alien_neural_tissue' if form=='neural' else 'organic_sacs' if form in ['sac','pod'] else 'alien_resin' if form=='resin' else 'alien_biomass'
        d=add(n,'alien','Alien environmental growth',ALIEN,params={'growth_form':form,'structure':form,'height':4 if g=='alien_large' else 1.5,'light_sensitivity':.85,'shielding':'underground_or_shade','infection_intensity':.7},mat={'color':'#96826b','pattern':'tissue','roughness':.25 if form in ['slime','sac'] else .72},res=resource(rtype,'cutting',60,2),group=g,placement={'attachments':['ceiling','wall'] if 'hanging' in l else ['floor','wall','prop'],'light_level':[0,.35]})
        d['interaction_metadata']={'light_sensitive':True,'shielding_types':['shade','underground','membrane'],'retract_in_direct_light':True}

for n in GROUPS['remains']:
    l=n.lower();bs=tags('badlands','desert','fossil','sand') if 'fossil' in l or l in ['ammonites','trilobites','petrified wood','bone beds'] else ALL_S+tags('fossil')
    if any(w in l for w in ['nest','den','burrow']):bs=TEMPERATE+TROPICAL+tags('savanna','swamp')
    if 'shell' in l:bs=COAST+tags('underwater','fossil')
    method='hybrid' if any(w in l for w in ['arrangement','bed','embedded','giant animal skeleton','fossil skeleton']) else 'premade'
    d=add(n,'premade','Animal remains and fossils',bs,method,res=resource('bones' if any(w in l for w in ['bone','skull','jaw','vertebr','rib','skeleton','fossil']) else slug(n),'gathering',15,1.5),group='remains',placement={'required_site_tags':[]})
    d['placement_rules']['density_weight']=.12
    if 'fossil' in l:d['geology_tags']=['fossil_bearing']

for n in GROUPS['debris']:
    l=n.lower();form='leaf_litter';family='debris';method='procedural';co=[];bs=ALL_S+tags('rootbound','lush')
    complex_words=['pinecone','fruit','coconut','shell','urchin','coral','exoskeleton','bone']
    if any(w in l for w in complex_words):method='hybrid'
    elif any(w in l for w in ['leaf','leaves','petal','flower','grass','plant fragment','vegetation']):method='hybrid';co=['petal' if 'petal' in l else 'leaf_ovate']
    if any(w in l for w in ['twig','stick','reed','stem','driftwood']):form='twigs'
    if any(w in l for w in ['bark','wood','charcoal']):form='bark'
    if any(w in l for w in ['seed','acorn']):form='seed'
    if 'petal' in l:form='petal'
    if any(w in l for w in ['crystal','mineral','volcanic','obsidian','pumice','pebble','sulfur','salt']):family='crystal' if 'crystal' in l else 'rock';form='rubble';bs=CRYSTAL if 'crystal' in l else VOLCANIC if any(w in l for w in ['volcanic','obsidian','pumice','sulfur']) else GEOLOGICAL
    if any(w in l for w in ['shell','urchin','coral','driftwood']):bs=COAST+tags('underwater')
    add(n,family,'Natural debris',bs,method,params={'growth_form':form,'shape':form,'count':9,'height':.35,'cluster_density':7},res=resource('stone' if family=='rock' else 'quartz' if family=='crystal' else 'organic_matter','gathering',6,.5),group='debris',components=co,placement={'minimum_spacing':.1,'density_weight':1.5,'required_site_tags':[],'water_depth':[-10000,10] if 'floating' in l or 'driftwood' in l else [-10000,.15]})

for g in ['containers','research','mining','settlement','ruins','cultural','salvage']:
    bs=tags('quarry','radiation_wasteland','crystal_wastes','abyssal_rift') if g in ['mining','research','salvage'] else tags('wise_chinese_mountains') if g=='cultural' else ALL_S+tags('sunken','abyssal_rift','sand','underwater')
    for n in GROUPS[g]:add(n,'premade',{'containers':'Containers','research':'Military and research','mining':'Mining equipment','settlement':'Survivor and settlement','ruins':'Ruins and infrastructure','cultural':'Mountain cultural objects','salvage':'Salvage'}[g],bs,'premade',res=resource('salvage','searching' if g=='containers' else 'dismantling',35,3),group=g)

# Cross-cutting harvest entries remain direct selectable definitions, reusing the correct family.
HARVEST_ALIASES={'Trees':('tree_oak','tree'),'Bamboo':(None,'tree'),'Bushes':('plant_medium_bush','plant'),'Berry bushes':('plant_berry_bush','plant'),'Fruit trees':('tree_breadfruit_tree','tree'),'Coconuts':(None,'premade'),'Banana plants':('tree_banana_plant','tree'),'Cacti':('plant_columnar_cactus','plant'),'Grasses':('plant_medium_grass','plant'),'Reeds':('plant_reeds','plant'),'Cattails':('plant_cattails','plant'),'Vines':('root_vine_vine_clusters','root_vine'),'Roots':('root_vine_exposed_root_networks','root_vine'),'Medicinal plants':('plant_generic_medicinal_herbs','plant'),'Cotton-like plants':('plant_cotton_like_fiber_plants','plant'),'Seed-bearing plants':('plant_seed_bearing_harvestable_plants','plant'),'Rubber/latex plants':('plant_rubber_latex_producing_plants','plant'),'Resin-producing trees':('tree_pine','tree'),'Mushrooms':('fungus_small_mushrooms','fungus'),'Giant mushrooms':('fungus_giant_mushrooms','fungus'),'Moss':(None,'plant'),'Seaweed':('plant_seaweed','plant'),'Kelp':('plant_kelp','plant')}
for n in GROUPS['harvest_plants']:
    src,family=HARVEST_ALIASES[n]
    if src and src in BY_ID:
        d=BY_ID[src]; alias=add(n,family,'Harvestable vegetation',d['biome_tags'],d['generation_method'],params=d['generation_parameters'],mat=d['material_profile'],res=d['resource_definition'],group='harvest_plants',components=d['required_components'],ident='harvest_'+slug(n),placement=d['placement_rules']);alias['based_on']=src
    elif n=='Bamboo':
        d=add(n,'tree','Harvestable vegetation',TROPICAL+tags('wise_chinese_mountains'),'hybrid',params={'species':'bamboo','growth_form':'bamboo','height':7,'trunk_radius':.12,'branch_count':12,'leaf_size':.28},res=resource('bamboo','cutting',45,1.2),group='harvest_plants',components=['leaf_lance'])
    elif n=='Moss':add(n,'plant','Harvestable vegetation',FUNGI+ROOTS,'hybrid',params={'growth_form':'grass','height':.08,'blade_count':50,'leaf_size':.07},res=resource('moss','gathering',10,.2),group='harvest_plants',components=['leaf_lance'],placement={'attachments':['floor','wall','prop'],'humidity':[.5,1]})
    else:add(n,'premade','Harvestable vegetation',TROPICAL,'premade',res=resource('coconut','breaking',5,1.5),group='harvest_plants',placement={'required_site_tags':[]})
for n in GROUPS['harvest_ores']:
    k={'Common stone':'granite','All metallic ores':'iron','Salt':'salt_halite','Flint':'flint_chert','Clay':'clay_bearing_rock','Crystal deposits':'quartz','Specialized Erythra crystal deposits':'erythra_crystal'}.get(n,slug(n));rd=RESOURCES[k]
    d=add(n,'ore','Mineable resources',GEOLOGICAL,params={'resource_type':k,'host_rock':rd['host_rock'],'node_shape':'ore_boulder','richness':.5,'hardness':rd['hardness'],'applicable_node_shapes':rd['applicable_node_shapes']},res=resource(k,'mining',60,rd['hardness']),mat={'color':rd['color']},group='harvest_ores',ident='harvest_'+slug(n))
    d['geology_tags']=['resource:'+k] if n!='Common stone' else [];d['placement_rules']['density_weight']=0.0
for n in GROUPS['harvest_bio']:
    if n in ['Bones','Horns','Antlers','Feathers','Eggs','Shells','Chitin']:family='premade';method='premade';bs=ALL_S
    elif n in ['Silk','Resin']:family='insect';method='procedural';bs=INSECT
    elif n in ['Fungal tissue','Spores']:family='fungus';method='procedural';bs=FUNGI
    else:family='alien';method='procedural';bs=ALIEN
    add(n,family,'Biological resources',bs,method,params={'growth_form':'web' if n=='Silk' else 'resin' if 'resin' in n.lower() else 'neural' if 'neural' in n.lower() else 'sac' if 'sac' in n.lower() else 'mycelium' if n=='Fungal tissue' else 'puffball' if n=='Spores' else 'biomass'},res=resource(slug(n),'collecting_fluids' if 'resin' in n.lower() else 'gathering',30,1),group='harvest_bio',ident='harvest_'+slug(n),placement={'required_site_tags':[]})

# Explicit infection definitions preserve a recognizable host at low coverage.
INFECT_TARGETS={'Trees':'tree_oak','Bushes':'plant_medium_bush','Rocks':'rock_granite','Boulders':'rock_medium_boulders','Fallen logs':'root_vine_fallen_logs','Cave formations':'cave_stalagmites','Crystals':'crystal_crystal_clusters','Ruins':'premade_modular_bunker_components','Military machinery':'premade_generators','Research equipment':'premade_scientific_instruments','Abandoned containers':'premade_metal_storage_containers'}
for n,base_id in INFECT_TARGETS.items():
    base=BY_ID[base_id]
    d=add('Alien-infected '+n.lower(),base['generator_family'],'Infected object variants',ALIEN,base['generation_method'],params={**base['generation_parameters'],'infection_intensity':.35,'infection':.35,'infection_host_prop_id':base_id,'host_prop_id':base_id},mat=base['material_profile'],res=base['resource_definition'],group='infected',ident='infected_'+slug(n),components=base['required_components'],placement={'light_level':[0,.35]})
    d['source_label']=n;d['base_prop_id']=base_id;d['overlay_generator_family']='alien';d['overlay_parameters']={'growth_form':'tendril','infection_intensity':.35}
    if base['premade_asset_path']:d['premade_asset_path']=base['premade_asset_path'];d['asset_id']=base.get('asset_id','');d['asset_status']='missing'

# Additional concrete objects explicitly named by the biome descriptions.
EXTRAS=[
 ('Lichens','plant',FUNGI,'grass'),('Barnacles','premade',COAST,'marine'),('Mussels','premade',COAST,'marine'),('Limpets','premade',COAST,'marine'),('Marine sponges','premade',tags('underwater'),'marine'),
 ('Peat-resource nodes','ore',WET,'peat'),('Silt resource nodes','ore',tags('sunken'),'silt'),('Mineral-rich beach-sand resource nodes','ore',COAST,'titanium'),('Titanium-bearing heavy-mineral collections','ore',COAST,'titanium'),
 ('Rock concretions','rock',tags('badlands','fossil'),'limestone'),('Cooled lava rock props','rock',VOLCANIC,'basalt'),('Geothermal vent props','rock',VOLCANIC,'basalt'),('Heat-resistant plants','plant',tags('volcanic'),'grass'),
 ('Tar seep props','ore',tags('tar'),'natural_bitumen'),('Hardened bitumen masses','ore',tags('tar'),'natural_bitumen'),('Tar-coated stones','rock',tags('tar'),'sandstone'),('Pitch formations','ore',tags('tar'),'natural_bitumen'),('Tar-covered logs','root_vine',tags('tar'),'log'),
 ('Glowing mushrooms','fungus',tags('bioluminescent','spore_forest'),'mushroom'),('Luminous moss','plant',tags('bioluminescent','lush'),'grass'),('Luminous microbial mats','fungus',tags('bioluminescent'),'mycelium'),('Glowing tendrils','alien',tags('bioluminescent','alien_hive'),'tendril'),('Crystal stalactites','crystal',tags('crystal'),'prism'),('Crystal stalagmites','crystal',tags('crystal'),'prism'),('Root-covered rock props','rock',tags('rootbound'),'granite'),('Moss-covered rocks','rock',FUNGI,'granite'),('Snow-covered boulders','rock',COLD,'granite')]
for n,fam,bs,form in EXTRAS:
    method='premade' if fam=='premade' else 'hybrid' if fam=='plant' else 'procedural';params={'growth_form':form,'height':.18 if fam=='plant' else 1.5};co=['leaf_lance'] if fam=='plant' else [];r=resource('organic_matter','gathering',10,.5)
    if fam=='ore':
        rd=RESOURCES[form];params={'resource_type':form,'host_rock':rd['host_rock'],'node_shape':'placer' if form=='titanium' else 'crust','richness':.6,'hardness':rd['hardness']};r=resource(form,'digging' if form in ['peat','silt','titanium'] else 'mining',60,rd['hardness'])
    if fam=='rock':params={'rock_type':form,'shape':'column' if 'vent' in n.lower() else 'boulder','moss_coverage':.7 if 'moss' in n.lower() else 0,'snow_coverage':.7 if 'snow' in n.lower() else 0};r=resource('stone','mining',40,4)
    if any(w in n.lower() for w in ['glowing','luminous']):params['luminescence']=.7
    d=add(n,fam,'Biome-specialized props',bs,method,params=params,res=r,group='biome_extras',components=co,placement={'required_site_tags':[],'water_depth':[-10000,50] if 'marine' in n.lower() else [-10000,.2]})
    if fam=='ore':d['geology_tags']=['resource:'+form]
    if 'stalactite' in n.lower():d['placement_rules']['attachments']=['ceiling']
    if 'vent' in n.lower():d['local_effects']=[{'type':'steam','radius':1.2,'world_weather':False}]

# Source biome descriptions add precise eligibility beyond broad family defaults.
BIOME_FIXES={
 'root_vine_twigs':['surface_grass'], 'plant_dry_grass':['surface_desert'],
 'crystal_salt_crystals':['surface_desert','cave_salt'],
 'rock_moss_covered_rocks':['surface_jungle'], 'plant_moss':['surface_mountain_range'],
 'plant_lichens':['surface_mountain_range'], 'premade_bird_nests':['surface_rocky_coast']}
for pid,extra in BIOME_FIXES.items():
    if pid in BY_ID:BY_ID[pid]['biome_tags']=sorted(set(BY_ID[pid]['biome_tags']+extra))
if 'crystal_salt_crystals' in BY_ID:
    d=BY_ID['crystal_salt_crystals'];d['resource_definition']=resource('salt_halite','gathering',8,2.5);d['generation_parameters'].update({'habit':'prism','facets':4,'resource_type':'salt_halite','color':'#d7ccc3'});d['geology_tags']=['resource:salt_halite']
for d in PROPS:
    if d['generator_family']=='crystal' and not d['geology_tags']:
        d['geology_tags']=['resource:'+d['resource_definition'].get('resource_type','quartz')]
# Keep exact labels and source lines for independent coverage audits.
source_lines={}
matrix_path=ROOT/'docs'/'requirements_matrix.json'
if matrix_path.exists():
    for group in json.loads(matrix_path.read_text()).get('catalog_groups',[]):
        for item in group.get('items',[]):source_lines.setdefault(item['label'],[]).append(item['source_line'])
for d in PROPS:
    d['source_labels']=list(dict.fromkeys([d['source_label'],d['display_name']]))
    d['source_lines']=sorted({line for label in d['source_labels'] for line in source_lines.get(label,[])})

# Local effects are opt-in prop effects, never a weather/water system.
for d in PROPS:
    f=d['generator_family'];n=d['display_name'].lower()
    effects=d.setdefault('local_effects',[])
    if f=='fungus':effects.append({'type':'spores','radius':.8,'world_weather':False})
    if f=='fungus' and any(word in n for word in ['shelf','bracket']):d['placement_rules']['orientation']='wall_upright'
    if f in ['ore','rock']:effects.append({'type':'impact_dust','on_event':'harvest','radius':.4,'world_weather':False})
    if f=='tree':effects.append({'type':'falling_leaves','radius':1.5,'world_weather':False})
    if f=='crystal':effects.append({'type':'crystal_glints','radius':1,'world_weather':False})
    if f=='alien':effects.append({'type':'organic_drips','radius':.4,'world_weather':False})
    if d['required_components'] and d['generation_method']=='hybrid' and not d['premade_asset_path']:
        d['asset_status']='component_assembly'
    if any(word in n for word in ['snow-covered','frost-covered','frozen','ice stalactite','icicle']):d['placement_rules']['temperature']=[-80,3]
    d['selection_weight']=d['placement_rules']['density_weight']
    d['visual_coverage']={'status':'requires_external_model' if d['premade_asset_path'] else 'shared_generator_profile','species_fidelity':'growth_family_approximation' if f in ['tree','plant'] else 'not_applicable','notes':[]}
    if f in ['tree','plant']:
        d['visual_coverage']['notes'].append('Shared growth-family geometry, not a one-to-one authored botanical species model.')
    if f=='tree' and any(word in n for word in ['fruit','coconut','banana','fig','papaya','latex','resin']):
        d['visual_coverage']['notes'].append('Fruit, resin and latex harvest outputs are metadata; recognizable fruit/collection anatomy is not guaranteed by the tree generator.')
    if f=='tree' and any(word in n for word in ['crystal','fungal','alien','snow']):
        d['visual_coverage']['notes'].append('Named coating/infection appearance may be approximate; snow uses foliage tint rather than geometric snow. Dedicated infected_* host+overlay definitions compose alien growth.')


biomes=[]
for underground,names,prefix in [(False,SURFACE,'surface_'),(True,CAVES,'cave_')]:
    for name in names:
        bid=prefix+slug(name);eligible=[d['prop_id'] for d in PROPS if bid in d['biome_tags']]
        biomes.append({'biome_id':bid,'display_name':name,'underground':underground,'prop_ids':eligible,'distribution_scope':'environmental_only','geology_is_independent':True,'default_coatings':['snow'] if slug(name)=='snow' else ['ash'] if slug(name) in ['volcanic','magma'] else ['moss'] if slug(name) in ['forest','swamp','lush','rootbound'] else ['salt'] if slug(name) in ['salt','rocky_coast'] else [],'density_multiplier':1.4 if slug(name) in ['forest','jungle','fungal','spore_forest'] else .6 if slug(name) in ['desert','snow','abyssal_rift'] else 1.0})
geology=[{'geology_id':g,'display_name':g.replace('_',' ').title(),'host_rocks':hosts,'resource_weights':{r:.02 if r in ['gold','uranium','prismatic_crystal'] else .35 for r,rd in RESOURCES.items() if g in rd['geology_tags']},'ordinary_rock_weight':4.0,'resources_require_region_declaration':True} for g,hosts in {'igneous':['granite','basalt'],'volcanic':['basalt','obsidian','pumice','scoria'],'sedimentary':['sandstone','limestone','shale','claystone','mudstone'],'carbonate':['limestone'],'metamorphic':['slate','marble'],'hydrothermal':['quartz','granite','limestone'],'placer':['sandstone'],'lateritic':['claystone'],'coal_bearing':['shale'],'petroleum_bearing':['shale','sandstone'],'evaporite':['salt','gypsum'],'fossil_bearing':['limestone','shale','sandstone'],'erythra_deposit':['quartz'],'prismatic_deposit':['quartz'],'peat_bearing':['mudstone']}.items()]
referenced_asset_ids={d.get('asset_id','') for d in PROPS}|{c for d in PROPS for c in d['required_components']}
ASSETS={key:value for key,value in ASSETS.items() if key in referenced_asset_ids}
manifest={'schema_version':1,'generator_version':'1.0.0','definition_count':len(PROPS),'biome_count':len(biomes),'surface_biome_count':20,'cave_biome_count':16,'resource_count':len(RESOURCES),'expected_external_asset_count':len(ASSETS),'claims':{'registered_definition_is_modeled_asset':False,'external_assets_supplied':False,'terrain_generation':False},'source_coverage':SOURCE_COVERAGE,'source_groups':GROUPS}
for fn,data in [('props.json',PROPS),('biomes.json',biomes),('resources.json',list(RESOURCES.values())),('geology.json',geology),('premade_assets.json',list(ASSETS.values())),('catalog_manifest.json',manifest)]:
    (ROOT/'definitions'/fn).write_text(json.dumps(data,indent=2,ensure_ascii=False)+'\n')
print(json.dumps({k:v for k,v in manifest.items() if k not in ['source_coverage','source_groups']},indent=2))
