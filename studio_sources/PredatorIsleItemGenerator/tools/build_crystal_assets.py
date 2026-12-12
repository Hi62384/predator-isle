"""Distinct original fictional field equipment foundations. No canonical crystal effects."""
import bpy,math,json,importlib.util
from pathlib import Path
P=Path(__file__).resolve().parents[1]
spec=importlib.util.spec_from_file_location('equipment_helpers',P/'tools/build_equipment_assets.py');E=importlib.util.module_from_spec(spec);spec.loader.exec_module(E)
E.OUT=P/'assets/crystal';E.OUT.mkdir(exist_ok=True)
box=E.box;cyl=E.cyl;tube=E.tube;ring=E.ring;screen=E.screen
E.mat('Unconfigured crystal',(.34,.40,.45),.15,.25)

def begin(id):
 E.begin(id);E.root['fictional_effect_profile']='unconfigured';E.root['crystal_effects_enabled']=False;E.root['source_note']='Original fixed fictional device foundation. Crystal module is separately named for configurable appearance and effects, no canon powers assigned.'
def crystal(loc=(0,0,.1),radius=.025,height=.10):
 x,y,z=loc;v=[]
 # Positive-depth mechanical seat: the crystal penetrates its retainer rather than hovering.
 floors={'high_intensity_defensive_lamp':.438,'portable_light_barrier':.382,'automated_defensive_spotlight':.352,'protective_light_perimeter_modules':.198,'hive_activity_detector':.225,'alien_contamination_detector':.165,'portable_biological_containment_unit':.055,'crystal_housing':.040,'crystal_power_cell':.040,'crystal_powered_lamp':.040,'crystal_detector':.067,'resonance_scanner':.180,'crystal_containment_case':.119,'crystal_extraction_tool':.252,'crystal_research_apparatus':.090,'crystal_field_stabilizer':.240,'crystal_assisted_protective_module':.032,'portable_crystal_beacon':.120,'prismatic_research_device':.045}
 floor=floors[E.root['asset_id']]
 seat=cyl('Seated crystal retaining socket',(x,y,(floor+z+.012)/2),radius*.94,z+.012-floor,'Graphite anodized alloy',vertices=24,bevel=.001)
 seat['intended_contact']='CrystalModule';seat['insertion_depth_m']=.012
 ring('Socket clamping lip',(x,y,z+.007),radius*.86,radius*.10,'Satin alloy')
 E.root['crystal_seat_bottom_m']=floor;E.root['crystal_insertion_depth_m']=.012
 for rr,zz in [(radius*.72,z),(radius,z+.018),(radius,z+height*.7),(radius*.25,z+height)]:
  for i in range(6):a=i*math.tau/6;v.append((x+rr*math.cos(a),y+rr*math.sin(a),zz))
 f=[]
 for j in range(3):
  for i in range(6):f.append((j*6+i,j*6+(i+1)%6,(j+1)*6+(i+1)%6,(j+1)*6+i))
 f.extend([tuple(range(5,-1,-1)),tuple(range(18,24))]);m=bpy.data.meshes.new('Configurable crystal');m.from_pydata(v,[],f);m.update();o=bpy.data.objects.new('CrystalModule',m);bpy.context.collection.objects.link(o);bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o;E.finish(o,'CrystalModule','Unconfigured crystal');o['component_id']='crystal_module';o['configurable_material']=True;E.root['crystal_socket_position_blender']=[x,y,z]
 return o

def tripod(height=.35,radius=.20):
 tube('Instrument mast',[(0,0,.04),(0,0,height)],.011)
 for a in [0,math.tau/3,math.tau*2/3]:tube('Stabilizing leg',[(0,0,.17),(radius*math.cos(a),radius*math.sin(a),.02)],.008)
def cage(loc=(0,0,.1),r=.05,h=.14):
 x,y,z=loc
 for zz in [z,z+h]:ring('Module retainer',(x,y,zz),r,.004,'Satin alloy')
 for a in [0,math.pi/2,math.pi,math.pi*1.5]:tube('Retainer radial brace',[(x,y,z),(x+r*math.cos(a),y+r*math.sin(a),z)],.003,'Satin alloy')
 for a in [0,math.pi/2,math.pi,math.pi*1.5]:tube('Module cage rail',[(x+r*math.cos(a),y+r*math.sin(a),z),(x+r*math.cos(a),y+r*math.sin(a),z+h)],.004)
def status(loc=(0,-.05,.12),w=.055):screen('Status',loc,(w,w*.45))

def high_intensity_defensive_lamp():
 begin('high_intensity_defensive_lamp');tripod(.38,.19)
 cyl('Broad optical housing',(0,0,.43),.10,.13,axis='Y',vertices=32,bevel=.007)
 E.optical_objective('Defensive lamp optics',(0,-.077,.43),.09)
 box('Power pod structural bridge',(.092,0,.40),(.065,.055,.055),'Graphite anodized alloy',.004)
 box('Side power pod',(.13,0,.39),(.075,.09,.12),'Olive polymer',.007);crystal((.13,0,.45),.019,.075)

def portable_light_barrier():
 begin('portable_light_barrier')
 for x in [-.23,.23]:
  box('Weighted foot',(x,0,.025),(.15,.13,.05),'Olive polymer',.008)
  box('Light tower',(x,0,.22),(.065,.065,.35),'Graphite anodized alloy',.006)
  for z in [.12,.21,.30]:box('Optical strip',(x,-.036,z),(.045,.005,.065),'Offwhite ceramic',.004)
  crystal((x,0,.40),.018,.075)
 tube('Power link',[(-.23,0,.05),(-.15,.06,.025),(0,.08,.02),(.15,.06,.025),(.23,0,.05)],.004,'Charcoal rubber')

def automated_defensive_spotlight():
 begin('automated_defensive_spotlight');tripod(.34,.22)
 cyl('Pan platform',(0,0,.36),.07,.035,'Olive polymer',bevel=.005)
 for x in [-.095,.095]:tube('Gimbal yoke',[(x,0,.37),(x,0,.50)],.010)
 cyl('Tilting lamp',(0,0,.50),.075,.14,axis='Y',vertices=32,bevel=.006)
 E.optical_objective('Automated spotlight optics',(0,-.077,.50),.066)
 box('Rear crystal mounting shelf',(0,.060,.36),(.065,.08,.025),'Graphite anodized alloy',.004)
 for x in [-.09,.09]:cyl('Tilt bearing',(x,0,.50),.022,.022,'Satin alloy','X')
 crystal((0,.075,.36),.021,.085)

def protective_light_perimeter_modules():
 begin('protective_light_perimeter_modules')
 for i,x in enumerate([-.18,0,.18]):
  cyl('Weighted module foot',(x,0,.018),.065,.035,'Olive polymer',bevel=.004)
  cyl('Module tower',(x,0,.12),.025,.18,bevel=.004)
  for a in [0,2.094,4.189]:
   o=box('Directional light strip',(x+.029*math.cos(a),.029*math.sin(a),.14),(.018,.012,.10),'Offwhite ceramic',.003);o.rotation_euler.z=a
  crystal((x,0,.22),.018,.07)

def hive_activity_detector():
 begin('hive_activity_detector');box('Field instrument',(0,0,.105),(.13,.062,.17),'Olive polymer',.01);status((0,-.035,.13),.085)
 for x in [-.040,0,.040]:cyl('Sensing aperture',(x,0,.21),.016,.055,'Graphite anodized alloy',bevel=.003)
 crystal((0,0,.24),.02,.075)
 for x in [-.035,0,.035]:cyl('Control',(x,-.036,.07),.006,.004,'Charcoal rubber','Y',12)

def alien_contamination_detector():
 begin('alien_contamination_detector');box('Sampling instrument',(0,0,.10),(.10,.06,.15),'Offwhite ceramic',.01);status((0,-.034,.13),.07)
 cyl('External sampling wand',(.095,0,.13),.013,.20,'Graphite anodized alloy',bevel=.003)
 cyl('Sampling guard',(.095,0,.24),.024,.037,'Olive polymer',bevel=.004)
 box('Probe mounting bridge',(.065,0,.10),(.055,.035,.035),'Graphite anodized alloy',.003)
 ring('Probe retention collar',(.095,0,.10),.014,.004,'Satin alloy')
 tube('Sensor lead',[(.095,0,.025),(.07,.05,.015),(.01,.04,.025)],.003,'Charcoal rubber')
 crystal((0,0,.18),.018,.06)

def portable_biological_containment_unit():
 begin('portable_biological_containment_unit');cyl('Sealed base',(0,0,.035),.11,.07,'Olive polymer',vertices=32,bevel=.008)
 cyl('Observation vessel',(0,0,.20),.085,.25,'Clear protective glass',vertices=32,bevel=.004)
 cyl('Sealed lid',(0,0,.34),.11,.045,'Olive polymer',vertices=32,bevel=.008)
 cage((0,0,.07),.105,.25)
 tube('Carry bail',[(.07*math.cos(i*math.pi/16),0,.365+.075*math.sin(i*math.pi/16)) for i in range(17)],.007,'Charcoal rubber')
 crystal((0,0,.10),.03,.14)

def crystal_housing():
 begin('crystal_housing');cyl('Socket base',(0,0,.025),.08,.05,'Graphite anodized alloy',vertices=8,bevel=.004);cage((0,0,.055),.065,.18);crystal((0,0,.065),.035,.15)
 for a in [0,math.pi/2,math.pi,math.pi*1.5]:box('Mount foot',(.09*math.cos(a),.09*math.sin(a),.015),(.045,.035,.02),'Satin alloy',.003)

def crystal_power_cell():
 begin('crystal_power_cell');cyl('Cell base',(0,0,.025),.045,.05,'Olive polymer',bevel=.005);cyl('Cell cap',(0,0,.19),.045,.035,'Olive polymer',bevel=.005);cage((0,0,.05),.039,.12);crystal((0,0,.052),.024,.12)
 for x in [-.016,.016]:cyl('External terminal cap',(x,0,.213),.007,.012,'Charcoal rubber',vertices=16)

def crystal_powered_lamp():
 begin('crystal_powered_lamp');cyl('Lamp plinth',(0,0,.025),.075,.05,'Olive polymer',bevel=.006);cage((0,0,.055),.052,.14);crystal((0,0,.06),.025,.12)
 cyl('Diffuser',(0,0,.25),.062,.14,'Offwhite ceramic',vertices=32,bevel=.005);cyl('Top cap',(0,0,.33),.07,.018,'Graphite anodized alloy',bevel=.004)
 tube('Carry hoop',[(.045*math.cos(i*math.pi/16),0,.34+.06*math.sin(i*math.pi/16)) for i in range(17)],.004)

def crystal_detector():
 begin('crystal_detector');tube('Sensor shaft',[(0,0,.04),(0,0,.42)],.012);ring('Annular sensor',(0,0,.49),.075,.011,'Olive polymer','Y')
 box('Grip control',(0,0,.20),(.05,.055,.13),'Charcoal rubber',.008);status((0,-.032,.22),.04);crystal((0,0,.08),.017,.08)

def resonance_scanner():
 begin('resonance_scanner');box('Instrument handle',(0,0,.105),(.065,.05,.17),'Charcoal rubber',.01);status((0,-.029,.13),.045)
 tube('Fork structural stem',[(0,0,.178),(0,0,.225)],.014,'Graphite anodized alloy')
 for x in [-.047,.047]:tube('Resonance fork',[(0,0,.20),(x,0,.24),(x,0,.39)],.011,'Satin alloy');cyl('Fork sensing cap',(x,0,.40),.017,.03,'Olive polymer',bevel=.003)
 crystal((0,0,.22),.02,.08)

def crystal_containment_case():
 begin('crystal_containment_case');E.root['assembly_state']='deployed_inspection';E.root['deployment_note']='Open inspection platform with deployed removable cartridge. Cartridge must be removed and stowed separately before closing; no closed-case fit is claimed.';E.root['closure_validated']=False;E.root['lid_hinge_position_blender']=[0,.105,.12];box('Protective hard case',(0,0,.06),(.30,.22,.12),'Olive polymer',.016);box('Recessed foam bed',(0,0,.125),(.26,.18,.015),'Charcoal rubber',.008)
 lid=box('Open case lid',(0,.105,.205),(.30,.025,.20),'Olive polymer',.012);lid.rotation_euler.x=math.radians(-12);lid['pose']='fixed open inspection';lid['hinge_axis']='X';lid['moving']=True;lid['motion_type']='hinge';lid['component_id']='inspection_lid'
 bpy.context.scene.cursor.location=(0,.105,.12);bpy.ops.object.select_all(action='DESELECT');lid.select_set(True);bpy.context.view_layer.objects.active=lid;bpy.ops.object.origin_set(type='ORIGIN_CURSOR');lid.select_set(False)
 cyl('Inspection lid hinge',(0,.105,.12),.012,.24,'Graphite anodized alloy','X',24,.001)
 cage((0,0,.14),.055,.10);crystal((0,0,.14),.029,.095)
 for x in [-.11,.11]:box('Latch',(x,-.115,.09),(.033,.018,.045),'Graphite anodized alloy',.004)
 tube('Case handle',[(-.06,-.118,.045),(-.06,-.15,.045),(.06,-.15,.045),(.06,-.118,.045)],.006,'Charcoal rubber')

def crystal_extraction_tool():
 begin('crystal_extraction_tool');box('Operator grip',(0,0,.12),(.045,.05,.19),'Charcoal rubber',.009);tube('Reinforced shaft',[(0,0,.20),(0,0,.43)],.013,'Satin alloy')
 for side in [-1,1]:tube('Exterior jaw',[(0,0,.42),(side*.04,0,.48),(side*.055,0,.57),(side*.035,0,.61)],.010,'Graphite anodized alloy')
 crystal((0,0,.27),.022,.08);cage((0,0,.265),.033,.09)

def crystal_research_apparatus():
 begin('crystal_research_apparatus');box('Instrument base',(0,0,.035),(.28,.22,.07),'Olive polymer',.012);cyl('Sample stage',(0,0,.09),.065,.025,'Satin alloy',bevel=.004);crystal((0,0,.11),.025,.11)
 for x in [-.09,.09]:tube('Measurement bridge',[(x,.05,.07),(x,.05,.30),(x*.4,.05,.32)],.010)
 box('Measurement head',(0,.05,.30),(.12,.09,.06),'Graphite anodized alloy',.008);status((0,-.115,.04),.095)

def crystal_field_stabilizer():
 begin('crystal_field_stabilizer');tripod(.20,.24);cyl('Central platform',(0,0,.23),.11,.045,'Olive polymer',bevel=.006)
 for a in [0,math.tau/3,math.tau*2/3]:
  x,y=.10*math.cos(a),.10*math.sin(a);tube('Raised field arm',[(x,y,.25),(x*1.4,y*1.4,.43)],.012);cyl('Arm tip',(x*1.4,y*1.4,.44),.025,.035,'Graphite anodized alloy',bevel=.004)
 cage((0,0,.26),.052,.17);crystal((0,0,.27),.032,.15)

def crystal_assisted_protective_module():
 begin('crystal_assisted_protective_module');box('Wearable carrier',(0,0,.08),(.12,.042,.14),'Olive polymer',.012);box('Back mounting shoe',(0,.029,.08),(.08,.02,.10),'Charcoal rubber',.005)
 crystal((0,-.026,.045),.024,.10);cage((0,-.026,.035),.035,.11)
 for x in [-.065,.065]:box('Harness attachment',(x,0,.08),(.014,.03,.07),'Graphite anodized alloy',.004)

def portable_crystal_beacon():
 begin('portable_crystal_beacon');cyl('Beacon tripod hub',(0,0,.11),.05,.045,'Olive polymer',bevel=.005)
 for a in [0,math.tau/3,math.tau*2/3]:tube('Folding foot',[(0,0,.12),(.15*math.cos(a),.15*math.sin(a),.018)],.009)
 cage((0,0,.15),.045,.17);crystal((0,0,.16),.025,.14);cyl('Beacon crown',(0,0,.34),.052,.025,'Graphite anodized alloy',bevel=.004)

def prismatic_research_device():
 begin('prismatic_research_device');box('Optical base',(0,0,.03),(.25,.22,.06),'Graphite anodized alloy',.01);crystal((0,0,.08),.036,.14)
 ring('Outer calibration ring',(0,0,.16),.105,.009,'Satin alloy','Y');ring('Inner calibration ring',(0,0,.16),.084,.007,'Olive polymer','X')
 for x in [-.10,.10]:tube('Ring support',[(x,0,.05),(x,0,.16)],.009)
 status((0,-.115,.035),.09)

BUILDERS={fn.__name__:fn for fn in [high_intensity_defensive_lamp,portable_light_barrier,automated_defensive_spotlight,protective_light_perimeter_modules,hive_activity_detector,alien_contamination_detector,portable_biological_containment_unit,crystal_housing,crystal_power_cell,crystal_powered_lamp,crystal_detector,resonance_scanner,crystal_containment_case,crystal_extraction_tool,crystal_research_apparatus,crystal_field_stabilizer,crystal_assisted_protective_module,portable_crystal_beacon,prismatic_research_device]}
manifest=[]
for id,fn in BUILDERS.items():
 fn();faces=E.export_asset(id);col=bpy.data.collections[id]
 for ob in [E.root]+list(E.root.children_recursive):
  for old in list(ob.users_collection):old.objects.unlink(ob)
  col.objects.link(ob)
 E.root.location=(len(manifest)%5*.85,len(manifest)//5*.85,0)
 manifest.append({'id':id,'path':f'res://assets/crystal/{id}.glb','polygon_faces':faces,'crystal_node':'CrystalModule','effects':'unconfigured','original':True,'status':'authored; native visual review pending'})
bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(E.OUT/'Predator_Isle_Crystal_Equipment.blend'))
(E.OUT/'manifest.json').write_text(json.dumps(manifest,indent=2))
(E.OUT/'README.md').write_text('# Original fictional crystal equipment\n\nDistinct authored external field-equipment foundations for Predator Isle, with named CrystalModule meshes. No crystal effects or permanent canon powers are assigned. Crystal appearance and game effects are configured by the application. These static assets have no operating mechanisms, engineering specifications or certified protective properties. Original authored materials use shared project PBR normals; see assets/materials provenance.\n')
print('CRYSTAL_BUILD_DONE',len(manifest))
