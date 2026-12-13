"""Original exterior game-prop art. No operational machinery or fabrication plans.

Blender authoring source for distinct crafting stations and compact utility tools.
Run through run_guarded.py. Optional --ids comma,separated selects a checkpoint.
"""
import bpy, math, json, os, sys, random
from pathlib import Path
from mathutils import Vector

ROOT=Path(__file__).resolve().parents[1]
STATIONS=ROOT/'assets/stations'; UTILITY=ROOT/'assets/utility'
for p in [STATIONS,UTILITY]:p.mkdir(parents=True,exist_ok=True)
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
random.seed(731)
MATS={}

def material(name,color,metal=0,rough=.6,surface=None,normal=.12):
    m=bpy.data.materials.new(name);m.use_nodes=True;m.diffuse_color=(*color,1)
    p=m.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=(*color,1)
    p.inputs['Metallic'].default_value=metal;p.inputs['Roughness'].default_value=rough
    if surface:
        for kind,socket in [('albedo','Base Color'),('roughness_multiplier','Roughness'),('normal','Normal')]:
            path=ROOT/'assets/materials'/f'{surface}_{kind}.png'
            if not path.exists():continue
            node=m.node_tree.nodes.new('ShaderNodeTexImage');node.image=bpy.data.images.load(str(path),check_existing=True)
            node.interpolation='Linear';node.extension='REPEAT'
            if kind!='albedo':node.image.colorspace_settings.name='Non-Color'
            if kind=='normal':
                n=m.node_tree.nodes.new('ShaderNodeNormalMap');n.inputs['Strength'].default_value=normal
                m.node_tree.links.new(node.outputs['Color'],n.inputs['Color']);m.node_tree.links.new(n.outputs['Normal'],p.inputs['Normal'])
            elif kind=='albedo':
                mix=m.node_tree.nodes.new('ShaderNodeMixRGB');mix.blend_type='MULTIPLY';mix.inputs[0].default_value=1;mix.inputs[2].default_value=(*color,1)
                m.node_tree.links.new(node.outputs['Color'],mix.inputs[1]);m.node_tree.links.new(mix.outputs[0],p.inputs[socket])
                # glTF cannot export arbitrary color mixers. Bake the tint into a
                # reusable small image, retaining an ordinary portable PBR input.
                source=node.image
                tint_name=f'{name.replace(" ","_")}_albedo.png'
                out=STATIONS/'textures'/tint_name;out.parent.mkdir(exist_ok=True)
                if not out.exists():
                    source.scale(min(source.size[0],512),min(source.size[1],512))
                    tinted=bpy.data.images.new(name+' tinted surface',width=source.size[0],height=source.size[1],alpha=True)
                    pixels=list(source.pixels)
                    for i in range(0,len(pixels),4):
                        for c in range(3):pixels[i+c]*=color[c]
                    tinted.pixels=pixels;tinted.filepath_raw=str(out);tinted.file_format='PNG';tinted.save()
                node.image=bpy.data.images.load(str(out),check_existing=True)
                m.node_tree.links.new(node.outputs['Color'],p.inputs[socket])
                m.node_tree.nodes.remove(mix)
            else:
                # A scalar roughness is more portable than multiplying a texture.
                # Source normal/albedo preserve subtle microsurface variation.
                m.node_tree.nodes.remove(node)
    MATS[name]=m;return m

wood=material('Oiled workshop walnut',(.85,.79,.66),0,.68,'walnut',.13)
woodlight=material('Cut ash endgrain',(.93,.84,.65),0,.72,'walnut',.10)
steel=material('Satin tool steel',(.66,.69,.72),1,.43,'satin',.10)
dark=material('Blackened iron',(.20,.215,.22),.9,.65,'steel',.12)
paint=material('Worn industrial green',(.18,.25,.20),.15,.62,'polymer',.08)
cream=material('Aged enamel ivory',(.72,.70,.60),.05,.48,'polymer',.06)
rust=material('Oxidized cast metal',(.28,.17,.10),.48,.83,'steel',.14)
brass=material('Dull brass fittings',(.51,.38,.18),.85,.46,'steel',.08)
rubber=material('Charcoal rubber',(.055,.06,.06),0,.82,'polymer',.10)
stone=material('Workshop stone',(.53,.52,.48),0,.88,'stone',.16)
brick=material('Refractory brick',(.48,.31,.22),0,.91,'stone',.12)
coal=material('Cold charcoal',(.025,.027,.026),0,.95,'stone',.12)
cloth=material('Heavy woven work cloth',(.58,.51,.38),0,.90,'canvas',.10)
leather=material('Tool saddle leather',(.47,.29,.15),0,.79,'leather',.12)
glass=material('Smoked instrument glass',(.09,.16,.17),.15,.22)
ceramic=material('Glazed ceramic',(.76,.77,.70),0,.31)
red=material('Faded red grip',(.35,.07,.055),0,.75,'polymer',.08)
blue=material('Muted blue container',(.12,.21,.29),.1,.61,'polymer',.08)

def addmat(o,m):o.data.materials.append(m);return o
def active(o):bpy.context.view_layer.objects.active=o;o.select_set(True)
def bevel(o,width=.006,segments=2):
    active(o);mod=o.modifiers.new('Restrained edge radii','BEVEL');mod.width=width;mod.segments=segments
    bpy.ops.object.modifier_apply(modifier=mod.name)
    mod=o.modifiers.new('Weighted face normals','WEIGHTED_NORMAL');mod.keep_sharp=True;mod.weight=35
    try:bpy.ops.object.modifier_apply(modifier=mod.name)
    except RuntimeError:pass
    o.select_set(False);return o
def box(name,loc,size,mat=wood,r=.006):
    bpy.ops.mesh.primitive_cube_add(size=1,location=loc);o=bpy.context.object;o.name=name;o.dimensions=size
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);addmat(o,mat)
    if r:bevel(o,min(r,min(size)*.22))
    return o
def cyl(name,loc,radius,depth,mat=steel,vertices=20,rotation=None,r=.002):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices,radius=radius,depth=depth,location=loc)
    o=bpy.context.object;o.name=name
    if rotation:o.rotation_euler=rotation
    addmat(o,mat)
    if r:bevel(o,min(r,radius*.15,depth*.18),2)
    for p in o.data.polygons:p.use_smooth=len(p.vertices)==4
    return o
def rod(name,a,b,radius,mat=steel,vertices=14):
    a,b=Vector(a),Vector(b);o=cyl(name,(a+b)*.5,radius,(b-a).length,mat,vertices,r=.001)
    o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler();return o
def torus(name,loc,major,minor,mat=dark,rotation=(0,0,0),segments=24):
    bpy.ops.mesh.primitive_torus_add(major_radius=major,minor_radius=minor,major_segments=segments,minor_segments=6,location=loc,rotation=rotation)
    o=bpy.context.object;o.name=name;addmat(o,mat)
    for p in o.data.polygons:p.use_smooth=True
    return o
def mesh(name,verts,faces,mat=steel,r=0):
    data=bpy.data.meshes.new(name);data.from_pydata(verts,[],faces);data.update();o=bpy.data.objects.new(name,data);bpy.context.collection.objects.link(o);addmat(o,mat)
    active(o);bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.mesh.normals_make_consistent(inside=False);bpy.ops.object.mode_set(mode='OBJECT');o.select_set(False)
    if r:bevel(o,r)
    return o
def profile(name,points,depth,loc=(0,0,0),mat=steel,r=.004,bevel_segments=2):
    # X/Z silhouette, thickness along Y.
    n=len(points);v=[(x+loc[0],y+loc[1],z+loc[2]) for y in [-depth/2,depth/2] for x,z in points]
    f=[tuple(range(n-1,-1,-1)),tuple(range(n,n*2))]
    for i in range(n):j=(i+1)%n;f.append((i,j,j+n,i+n))
    o=mesh(name,v,f,mat,0)
    return bevel(o,r,bevel_segments) if r else o
def loft(name,rings,mat=steel,sides=20,axis='Z'):
    # rings: axial coordinate, radiusA, radiusB, centerA, centerB
    v=[]
    for d,ra,rb,ca,cb in rings:
        for j in range(sides):
            a=j*math.tau/sides;u=ca+math.cos(a)*ra;w=cb+math.sin(a)*rb
            v.append((u,w,d) if axis=='Z' else (d,u,w))
    f=[]
    for i in range(len(rings)-1):
        for j in range(sides):k=(j+1)%sides;f.append((i*sides+j,i*sides+k,(i+1)*sides+k,(i+1)*sides+j))
    f.extend([tuple(range(sides-1,-1,-1)),tuple((len(rings)-1)*sides+j for j in range(sides))])
    o=mesh(name,v,f,mat)
    for p in o.data.polygons:p.use_smooth=len(p.vertices)==4
    return o
def tube(name,points,radius,mat=dark,sides=8):
    c=bpy.data.curves.new(name,'CURVE');c.dimensions='3D';c.resolution_u=2;c.bevel_depth=radius;c.bevel_resolution=1;c.resolution_u=3
    s=c.splines.new('BEZIER');s.bezier_points.add(len(points)-1)
    for p,co in zip(s.bezier_points,points):p.co=co;p.handle_left_type='AUTO';p.handle_right_type='AUTO'
    o=bpy.data.objects.new(name,c);bpy.context.collection.objects.link(o);o.data.materials.append(mat);active(o);bpy.ops.object.convert(target='MESH');o.select_set(False);return o
def bolt(name,loc,radius=.008,rotation=(math.pi/2,0,0)):
    return cyl(name,loc,radius,.006,dark,6,rotation,r=.0008)
def subtract(obj,cutter):
    active(obj);mod=obj.modifiers.new('Bounded exterior recess','BOOLEAN');mod.operation='DIFFERENCE';mod.solver='EXACT';mod.object=cutter
    bpy.ops.object.modifier_apply(modifier=mod.name);obj.select_set(False)
def feet(width=.65,depth=.6,height=.83,mat=dark):
    for x in [-width/2,width/2]:
        for y in [-depth/2,depth/2]:
            box('Load-bearing square leg',(x,y,height/2),(.065,.065,height),mat,.006)
            box('Foot pad',(x,y,.018),(.10,.10,.036),rubber,.008)
def bench(width=1.4,depth=.64,height=.86,metal=False,drawers=True):
    feet(width-.16,depth-.12,height-.055,dark if metal else wood)
    if metal:box('Folded steel worktop',(0,0,height),(width,depth,.055),steel,.012)
    else:
        for i in range(4):box('Thick wooden worktop board',(0,(i-1.5)*depth/4,height),(width,depth/4-.004,.065),wood,.008)
    for y in [-depth*.36,depth*.36]:box('Bench apron rail',(0,y,height-.13),(width-.11,.055,.15),dark if metal else wood,.005)
    for x in [-width*.42,width*.42]:box('Bench lower stretcher',(x,0,.25),(.055,depth-.06,.075),dark if metal else wood,.004)
    if drawers:
        box('Shallow drawer carcass',(-width*.20,0,height-.16),(width*.35,depth*.74,.19),wood,.006)
        box('Inset drawer face',(-width*.20,-depth*.43,height-.16),(width*.36,.038,.17),paint if metal else wood,.006)
        pull_offset=.54 if depth<.60 else .50
        tube('Drawer pull',[(-width*.29,-depth*.47,height-.16),(-width*.29,-depth*pull_offset,height-.16),(-width*.11,-depth*pull_offset,height-.16),(-width*.11,-depth*.47,height-.16)],.009,dark)
    return height+.033
def tray(name,loc,size,mat=steel):
    x,y,z=loc;w,d,h=size
    box(name+' bottom',(x,y,z),(w,d,.012),mat,.003)
    for sx in [-1,1]:box(name+' side',(x+sx*w/2,y,z+h/2),(.012,d,h),mat,.003)
    for sy in [-1,1]:box(name+' end',(x,y+sy*d/2,z+h/2),(w,.012,h),mat,.003)
def container(name,loc,radius,height,mat=steel,lid=True):
    x,y,z=loc
    loft(name,[(z,radius*.85,radius*.85,x,y),(z+.018,radius,radius,x,y),(z+height-.02,radius,radius,x,y),(z+height,radius*.94,radius*.94,x,y)],mat)
    if lid:cyl(name+' rolled lid',(x,y,z+height+.005),radius*.98,.014,mat,24,r=.003)
    return z+height
def gauge(loc,radius=.034):
    x,y,z=loc
    cyl('Gauge bezel',(x,y,z),radius,.016,steel,24,(math.pi/2,0,0),.002)
    cyl('Gauge recessed dial',(x,y-.01,z),radius*.80,.003,cream,24,(math.pi/2,0,0),.0003)
    rod('Gauge pointer',(x,y-.014,z),(x+radius*.45,y-.014,z+radius*.4),.0018,dark,6)
def cloth_panel(name,loc,width,depth,drop=.12,mat=cloth):
    x,y,z=loc;v=[];rows=10;cols=16
    for j in range(rows+1):
        t=j/rows
        for i in range(cols+1):
            u=i/cols
            v.append((x+(u-.5)*width,y+(t-.5)*depth,z-.008*math.sin(u*math.pi*7)+(.004*math.cos(t*9))-(drop*max(0,(t-.7)/.3)**1.5)))
    f=[]
    for j in range(rows):
        for i in range(cols):a=j*(cols+1)+i;f.append((a,a+1,a+cols+2,a+cols+1))
    o=mesh(name,v,f,mat);mod=o.modifiers.new('Fabric thickness','SOLIDIFY');mod.thickness=.002;active(o);bpy.ops.object.modifier_apply(modifier=mod.name);o.select_set(False)
    for p in o.data.polygons:p.use_smooth=True
    return o
def label_plate(loc,size=(.12,.004,.045),mat=brass):box('Inset identification plate',loc,size,mat,.002)

def make_anvil_station():
    loft('Seasoned stump pedestal',[(0,.24,.22,0,0),(.035,.26,.23,0,0),(.30,.23,.215,.008,0),(.57,.245,.22,0,0),(.60,.23,.21,0,0)],wood,18)
    for z,rx,ry in [(.12,.260,.235),(.49,.247,.228)]:
        tube('Fitted elliptical stump band',[(math.cos(i*math.tau/24)*rx,math.sin(i*math.tau/24)*ry,z) for i in range(25)],.010,dark)
    outline=[(-.21,.60),(.20,.60),(.19,.65),(.105,.68),(.085,.79),(.18,.84),(.24,.85),(.24,.93),(-.23,.93),(-.23,.85),(-.11,.80),(-.09,.68),(-.20,.65)]
    body=profile('Forged anvil body and heel',outline,.17,mat=dark,r=.008)
    face=box('Hardened working face',(0,0,.938),(.46,.183,.025),steel,.005)
    loft('Rounded tapering horn',[(.20,.083,.055,0,.875),(.30,.068,.046,0,.88),(.42,.038,.032,0,.884),(.52,.006,.008,0,.89)],steel,20,'X')
    cutter=box('Temporary recess cutter',(-.17,-.01,.945),(.035,.035,.11),rubber,.001)
    subtract(body,cutter);subtract(face,cutter);bpy.data.objects.remove(cutter,do_unlink=True)
    for x in [-.16,.15]:
        for y in [-.10,.10]:bolt('Base retaining bolt',(x,y,.603),.012,(0,0,0))
    tube('Seated hanging tool hook',[(-.14,-.16,.47),(-.20,-.22,.46),(-.24,-.24,.40),(-.25,-.22,.31)],.009,dark)
    # Decorative hammer is seated on the existing face, not hovering at the stump edge.
    before=set(bpy.context.scene.objects)
    hammer((0,0,0),.22)
    tools=[o for o in bpy.context.scene.objects if o not in before]
    from mathutils import Matrix
    turn=Matrix.Rotation(-math.pi/2,4,'Z')@Matrix.Rotation(-math.pi/2+.041,4,'X')
    for o in tools:o.matrix_world=turn@o.matrix_world
    bpy.context.view_layer.update()
    low=min((o.matrix_world@vertex.co).z for o in tools for vertex in o.data.vertices)
    face_top=max((face.matrix_world@vertex.co).z for vertex in face.data.vertices)
    for o in tools:o.location+=Vector((-.15,0,face_top-low))
    bpy.context.view_layer.update()
    contact=min((o.matrix_world@vertex.co).z for o in tools for vertex in o.data.vertices)
    assert abs(contact-face_top)<1e-5,('Anvil hammer contact',contact,face_top)
    print('ANVIL_HAMMER_CONTACT',contact,face_top,flush=True)
    for o in bpy.context.scene.objects:
        if o.name.startswith('Base retaining bolt'):
            bottom=min((o.matrix_world@vertex.co).z for vertex in o.data.vertices)
            assert abs(bottom-.60)<1e-5,('Anvil pedestal fastener contact',bottom)
    print('ANVIL_PEDESTAL_FASTENERS_CONTACT_PASS',flush=True)

def make_forge():
    # Cold, non-operational artistic hearth with a substantial masonry silhouette.
    for layer in range(5):
        for side in [-1,1]:
            for j in range(3):box('Hearth side refractory block',(side*.37,(j-1)*.22,(layer+.5)*.12),(.15,.213,.116),brick,.008)
        for j in range(3):box('Hearth rear refractory block',((j-1)*.22,.30,(layer+.5)*.12),(.213,.15,.116),brick,.008)
    box('Hearth lower slab',(0,0,.065),(.90,.82,.13),stone,.018)
    box('Coal bed support',(0,0,.62),(.84,.72,.095),dark,.012)
    tray('Fire bowl rim',(0,-.015,.67),(.68,.53,.08),dark)
    rng=random.Random(8)
    for i in range(24):
        x=rng.uniform(-.27,.27);y=rng.uniform(-.20,.20)
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1,radius=rng.uniform(.025,.047),location=(x,y,.70+rng.uniform(0,.025)));o=bpy.context.object;o.name='Cold coal';addmat(o,coal)
    for x in [-.39,.39]:rod('Hood rear support',(x,.28,.60),(x,.28,1.39),.019,dark)
    v=[(-.47,-.33,1.16),(.47,-.33,1.16),(.47,.35,1.16),(-.47,.35,1.16),(-.14,.04,1.60),(.14,.04,1.60),(.14,.30,1.60),(-.14,.30,1.60)]
    mesh('Sheet metal extraction hood',v,[(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7),(4,5,6,7)],dark,.008)
    box('Square chimney neck',(0,.17,1.82),(.28,.26,.46),dark,.008)
    for x in [-.43,.43]:rod('Hood lip reinforcement',(x,-.33,1.16),(x,.35,1.16),.010,steel)
    box('Front tool rest',(0,-.40,.69),(.73,.08,.035),steel,.006)
    cyl('Decorative blower housing',(.55,.15,.37),.14,.16,paint,28,(math.pi/2,0,0),.009)
    torus('Blower housing seam',(.55,.059,.37),.12,.008,dark,(math.pi/2,0,0))
    gauge((.55,.055,.37),.06)

def make_sewing_station():
    z=bench(1.16,.58,.77,False,True)
    # Curved cast machine silhouette, with open working throat.
    outline=[(-.22,0),(.21,0),(.23,.035),(.21,.06),(.12,.06),(.10,.22),(.07,.31),(-.04,.35),(-.19,.34),(-.22,.30),(-.22,.24),(-.17,.22),(-.13,.24),(-.03,.25),(.025,.22),(.035,.065),(-.22,.06)]
    profile('Cast sewing machine body',outline,.115,(-.08,-.02,z+.012),dark,.014)
    box('Polished needle plate',(-.21,-.02,z+.079),(.13,.11,.009),steel,.003)
    rod('Visual needle bar',(-.27,-.02,z+.25),(-.27,-.02,z+.082),.004,steel)
    box('Presser foot',(-.27,-.02,z+.084),(.027,.025,.007),steel,.001)
    torus('Handwheel',(.15,-.02,z+.22),.073,.013,dark,(0,math.pi/2,0),28)
    # A visible seated bearing/axle joins the wheel to the cast column. The
    # spokes connect its rim to the hub rather than leaving an isolated torus.
    cyl('Handwheel column bearing',(.025,-.02,z+.22),.030,.045,dark,20,(0,math.pi/2,0),.003)
    rod('Handwheel seated axle',(-.005,-.02,z+.22),(.17,-.02,z+.22),.012,steel,16)
    cyl('Handwheel hub',(.15,-.02,z+.22),.022,.04,steel,16,(0,math.pi/2,0))
    for a in [0,math.pi*.5,math.pi,math.pi*1.5]:
        rod('Handwheel spoke',(.15,-.02,z+.22),(.15,-.02+math.cos(a)*.067,z+.22+math.sin(a)*.067),.006,dark,10)
    rod('Seated spool pin',(-.02,-.02,z+.31),(-.02,-.02,z+.405),.003,steel)
    cyl('Thread spool',(-.02,-.02,z+.38),.021,.05,cream,20)
    label_plate((-.10,-.081,z+.30),(.11,.003,.025))
    cloth_piece=cloth_panel('Draped cloth under needle',(-.31,-.08,z+.09),.30,.40,0)
    # Raised at the needle plate, settling onto the worktop beyond its edges.
    # Preserve the two-sided cloth thickness while removing a floating sheet.
    half=len(cloth_piece.data.vertices)//2
    for i,vertex in enumerate(cloth_piece.data.vertices):
        x,y=vertex.co.x,vertex.co.y
        beyond=max(max(0,abs(x+.21)-.065),max(0,abs(y+.02)-.055))
        support=max(0,min(1,1-beyond/.10));support=support*support*(3-2*support)
        vertex.co.z=z+.004+.078*support+.0015*math.sin(x*55)*math.sin(y*23)-(0.002 if i>=half else 0)
    cloth_piece.data.update()
    # Broad treadle and connecting stand are visually non-operational.
    profile('Treadle cast side left',[(-.48,.08),(-.43,.60),(-.36,.63),(-.39,.08)],.035,(0,.19,0),dark,.006)
    profile('Treadle cast side right',[(.48,.08),(.43,.60),(.36,.63),(.39,.08)],.035,(0,.19,0),dark,.006)
    box('Foot treadle',(.0,-.07,.16),(.40,.25,.025),dark,.008)
    for x in [-.435,.435]:box('Pedal axle support bracket',(x,.10,.16),(.05,.24,.05),dark,.005)
    rod('Supported treadle pedal axle',(-.465,0,.16),(.465,0,.16),.010,steel,16)
    for i in range(7):rod('Treadle opening rail',(-.17+i*.056,-.18,.174),(-.17+i*.056,.04,.174),.004,steel)
    torus('Treadle drive wheel',(.40,.10,.38),.15,.015,dark,(0,math.pi/2,0),28)
    box('Treadle wheel bearing bracket',(.435,.10,.38),(.04,.20,.05),dark,.005)
    rod('Treadle wheel seated axle',(.37,.10,.38),(.48,.10,.38),.014,steel)
    for a in [0,math.tau/3,math.tau*2/3]:rod('Wheel spoke',(.40,.10,.38),(.40,.10+math.cos(a)*.13,.38+math.sin(a)*.13),.008,dark)

def hammer(loc,length=.30):
    x,y,z=loc
    o=box('Contoured hammer handle',(x,y,z+length*.45),(.026,.032,length*.9),wood,.010);o.rotation_euler[1]=-.13
    box('Hammer forged head',(x-.02,y,z+length),(.13,.05,.045),dark,.007)
    return o
def vice(loc,scale=1):
    x,y,z=loc;s=scale
    cyl('Vise swivel base',(x,y,z+.025*s),.09*s,.05*s,dark,24)
    box('Vise fixed body',(x,y,z+.10*s),(.14*s,.17*s,.11*s),paint,.012*s)
    for xx in [-.055,.055]:box('Vise serrated jaw',(x+xx*s,y,z+.18*s),(.035*s,.17*s,.045*s),steel,.003*s)
    rod('Vise screw shroud',(x-.15*s,y,z+.105*s),(x+.11*s,y,z+.105*s),.022*s,dark)
    rod('Vise sliding handle',(x-.17*s,y-.09*s,z+.105*s),(x-.17*s,y+.09*s,z+.105*s),.007*s,steel)

def make_stoneworking_station():
    z=bench(1.32,.75,.76,False,False)
    box('Thick quarried work slab',(0,0,z+.045),(1.10,.65,.09),stone,.025)
    for i in range(3):
        o=box('Rough stone blank',(-.33+i*.26,.13,z+.14),(.20,.23,.10+i*.022),stone,.022);o.rotation_euler[2]=.08*(i-1)
    hammer((-.43,-.16,z+.088),.22)
    for i in range(4):
        o=box('Stone chisel',(.12+i*.055,-.22,z+.106),(.019,.22,.018),steel,.003);o.rotation_euler[2]=.12*i
    box('Leather tool roll',(.24,-.20,z+.094),(.34,.29,.008),leather,.002)
    for i in range(2):box('Canvas catch tray rail',(0,-.38,z-.10),(1.2,.055,.12),wood,.004)
    container('Water cooling pail',(.48,.23,0),.13,.25,dark)

def make_metalworking_bench():
    z=bench(1.5,.72,.86,True,True);vice((-.43,-.11,z),1.05)
    for x in [-.63,.63]:box('Back tool rack post',(x,.30,1.15),(.035,.035,.55),dark,.003)
    box('Perforated backboard',(0,.31,1.17),(1.30,.024,.45),paint,.008)
    for i in range(7):
        x=-.49+i*.15;rod('Hanging tool shaft',(x,.275,1.02),(x,.275,1.31),.009,steel)
        box('Hanging tool grip',(x,.275,1.03),(.029,.027,.11),rubber,.007)
        rod('Backboard tool retaining peg',(x,.311,1.30),(x,.257,1.30),.006,dark,10)
    tray('Machining offcut tray',(.32,.07,z+.012),(.43,.36,.06),steel)
    for i in range(5):rod('Metal stock rod',(.14+i*.05,-.03,z+.055),(.14+i*.05,.20,z+.055),.012,steel)
    gauge((.45,-.16,z+.035),.05)

def make_leatherworking_station():
    z=bench(1.35,.70,.83,False,True)
    cloth_panel('Shaped hide working sheet',(.12,0,z+.012),.82,.52,.04,leather)
    box('Thick cutting block',(-.39,.08,z+.045),(.35,.37,.09),woodlight,.020)
    for i in range(5):
        rod('Leather awl tool',(-.28+i*.10,.20,z+.015),(-.28+i*.10,.39,z+.015),.007,steel)
        rod('Awl wooden grip',(-.28+i*.10,.29,z+.015),(-.28+i*.10,.40,z+.015),.014,wood)
    # Tall stitching pony with opposed rounded wooden jaws.
    for x in [.43,.51]:box('Stitching pony jaw',(x,-.08,z+.28),(.055,.16,.55),wood,.015)
    rod('Pony clamp crossbar',(.35,-.08,z+.25),(.58,-.08,z+.25),.012,steel)
    cyl('Thread spool',(-.50,-.18,z+.06),.045,.12,cloth,24)
    hammer((-.16,-.22,z+.02),.20)

def make_armor_assembly_bench():
    bench(1.60,.75,.83,True,True)
    bpy.context.view_layer.update()
    surface=bpy.data.objects.get('Folded steel worktop')
    z=max((surface.matrix_world@vertex.co).z for vertex in surface.data.vertices)
    # Tailoring form and curved pieces distinguish it from a generic workbench.
    rod('Torso form stand',(.38,.08,z),(.38,.08,z+.25),.025,dark)
    loft('Padded torso assembly form',[(z+.20,.17,.10,.38,.08),(z+.32,.15,.105,.38,.08),(z+.53,.22,.13,.38,.08),(z+.69,.23,.11,.38,.08),(z+.75,.09,.08,.38,.08)],cloth,20)
    for zz in [z+.32,z+.51]:torus('Form securing belt',(.38,.08,zz),.17,.008,leather)
    for i in range(3):
        o=box('Shaped protective panel blank',(-.34+i*.10,-.07,z+.006+i*.012),(.29,.22,.012),steel,.018);o.rotation_euler=(0,0,.18*(i-1))
    tray('Rivet sorting tray',(-.49,.22,z+.006),(.26,.15,.04),dark)
    for i in range(6):bolt('Loose broad rivet',(-.57+(i%3)*.07,.18+(i//3)*.07,z+.015),.008,(0,0,0))
    # Decorative tool rests on the work surface instead of hovering upright.
    before=set(bpy.context.scene.objects)
    hammer((0,0,0),.21)
    tools=[o for o in bpy.context.scene.objects if o not in before]
    from mathutils import Matrix
    turn=Matrix.Rotation(-math.pi/2+.043,4,'X')
    for o in tools:o.matrix_world=turn@o.matrix_world
    bpy.context.view_layer.update()
    low=min((o.matrix_world@vertex.co).z for o in tools for vertex in o.data.vertices)
    surface=bpy.data.objects.get('Folded steel worktop')
    table_top=max((surface.matrix_world@vertex.co).z for vertex in surface.data.vertices)
    for o in tools:o.location+=Vector((-.60,-.28,table_top-low))
    bpy.context.view_layer.update()
    contact=min((o.matrix_world@vertex.co).z for o in tools for vertex in o.data.vertices)
    assert abs(contact-table_top)<1e-5, ('Hammer/table contact',contact,table_top)
    print('ARMOR_HAMMER_CONTACT',contact,table_top,flush=True)
    for o in bpy.context.scene.objects:
        target=None
        if o.name=='Torso form stand' or o.name=='Rivet sorting tray bottom':target=z
        if o.name.startswith('Shaped protective panel blank'):
            index=int(o.name.rsplit('.',1)[1]) if '.' in o.name else 0
            target=z+index*.012
        if o.name.startswith('Loose broad rivet'):target=z+.012
        if target is not None:
            bottom=min((o.matrix_world@vertex.co).z for vertex in o.data.vertices)
            assert abs(bottom-target)<1e-5,(o.name,bottom,target)
    print('ARMOR_TABLETOP_CONTACTS_PASS',flush=True)


def make_cooking_station():
    # Masonry cookstand, not a simple bench alias.
    for x in [-.48,.48]:box('Masonry cookstand pier',(x,0,.39),(.22,.65,.78),brick,.018)
    box('Firebox back',(0,.25,.37),(.80,.15,.70),brick,.014)
    box('Iron cooking top',(0,0,.81),(1.22,.75,.06),dark,.013)
    for x in [-.26,.28]:
        torus('Cast hob ring',(x,-.02,.85),.15,.021,steel,segments=32)
        container('Cooking vessel',(x,-.02,.86),.125,.20,steel)
        for sx in [-1,1]:tube('Vessel handle',[(x+sx*.13,-.02,1.0),(x+sx*.19,-.02,1.02),(x+sx*.20,-.02,.96),(x+sx*.13,-.02,.95)],.008,dark)
    box('Split wood storage shelf',(0,.0,.13),(.74,.49,.04),wood,.005)
    for i in range(5):rod('Stored split firewood',(-.32+i*.15,-.19,.20),(-.32+i*.15,.22,.20),.045,wood,7)
    box('Chopping sideboard',(.78,0,.81),(.36,.65,.07),wood,.008)

def make_food_preservation_station():
    # Tall smoked-food cabinet with a small adjacent drying rack.
    box('Preservation cabinet body',(-.18,.04,.76),(.72,.60,1.40),wood,.013)
    box('Dark cabinet opening',(-.18,-.268,.76),(.61,.012,1.25),dark,.003)
    for z in [.32,.58,.84,1.10]:
        for i in range(6):rod('Removable drying slat',(-.45+i*.11,-.27,z),(-.45+i*.11,.27,z),.008,woodlight)
        rod('Shelf front rail',(-.48,-.28,z),(.12,-.28,z),.012,wood)
    # Door partly opened, hinges and handle clearly tied to case.
    angle=-.90;hinge=Vector((-.53,-.29,.76));door_center=hinge+Vector((math.cos(angle)*.29,math.sin(angle)*.29,0))
    door=box('Opened slatted door',door_center,(.58,.045,1.26),wood,.010);door.rotation_euler[2]=angle
    for z in [.28,1.20]:cyl('Door hinge',(-.53,-.29,z),.015,.10,steel,12)
    grip=hinge+Vector((math.cos(angle)*.49,math.sin(angle)*.49,0));outward=Vector((math.sin(angle)*.025,-math.cos(angle)*.025,0))
    tube('Door pull',[tuple(grip+Vector((0,0,-.07))),tuple(grip+outward+Vector((0,0,-.07))),tuple(grip+outward+Vector((0,0,.07))),tuple(grip+Vector((0,0,.07)))],.009,dark)
    box('Cabinet crown',(-.18,.04,1.49),(.80,.67,.07),dark,.009)
    cyl('Short exhaust cap',(-.18,.10,1.60),.065,.18,dark,20)
    for x in [.38,.84]:rod('Side drying rack post',(x,.1,.06),(x,.1,1.18),.026,wood)
    for z in [.45,.73,1.0]:rod('Drying rack horizontal rail',(.37,.1,z),(.85,.1,z),.018,wood)

def make_water_purification_station():
    z=bench(1.25,.62,.68,True,False)
    for x in [-.30,.14]:
        container('Sealed filter housing',(x,.06,z),.13,.63,cream)
        for zz in [z+.10,z+.50]:torus('Housing clamp band',(x,.06,zz),.132,.008,dark)
        gauge((x,-.08,z+.45),.035)
    container('Collection vessel',(.46,-.03,0),.19,.39,steel)
    tube('Protected connecting hose',[(-.30,.06,z+.65),(-.30,.06,z+.72),(.14,.06,z+.72),(.14,.06,z+.65)],.013,rubber)
    tube('Outlet hose',[(.14,-.08,z+.12),(.37,-.13,z+.12),(.46,-.13,.40)],.012,rubber)
    box('Flow display housing',(-.50,-.17,z+.18),(.13,.085,.17),paint,.012)
    box('Flow controller mounting foot',(-.50,-.17,z+.006),(.12,.10,.012),dark,.003)
    box('Flow controller upright bracket',(-.50,-.17,z+.055),(.045,.045,.10),dark,.004)
    gauge((-.50,-.216,z+.22),.032)
    label_plate((-.50,-.218,z+.13),(.07,.004,.025))

def make_chemistry_laboratory():
    z=bench(1.55,.72,.88,True,True)
    box('Chemical-resistant work surface',(0,0,z),(1.52,.69,.025),ceramic,.009)
    for x in [-.62,.62]:rod('Instrument stand',(x,.25,z),(x,.25,z+.65),.014,steel)
    rod('Instrument rail',(-.62,.25,z+.58),(.62,.25,z+.58),.014,steel)
    for i in range(4):
        x=-.48+i*.23
        container('Stoppered reagent vessel',(x,.16,z+.015),.045,.13+i*.025,cream if i%2 else blue)
        cyl('Vessel stopper',(x,.16,z+.16+i*.025),.022,.027,rubber,16)
    box('Closed laboratory instrument',(.40,-.09,z+.12),(.30,.27,.23),cream,.025)
    box('Recessed instrument display',(.40,-.233,z+.17),(.16,.008,.075),glass,.005)
    for x in [.31,.48]:cyl('Control knob',(x,-.24,z+.07),.023,.024,dark,20,(math.pi/2,0,0))
    tray('Ceramic spill tray',(-.32,-.10,z+.025),(.52,.30,.035),ceramic)
    for i in range(3):cyl('Sealed sample vial',(-.46+i*.13,-.10,z+.10),.026,.13,glass,16)

def make_electronics_bench():
    z=bench(1.45,.68,.86,True,True)
    box('Anti-static work mat',(-.12,-.07,z+.006),(.85,.43,.008),blue,.004)
    box('Instrument shelf',(0,.24,z+.40),(1.32,.28,.035),wood,.005)
    for x in [-.61,.61]:box('Shelf support',(x,.25,z+.20),(.035,.035,.40),dark,.003)
    for x in [-.35,.22]:
        box('Bench instrument housing',(x,.23,z+.53),(.43,.27,.22),cream,.016)
        box('Instrument display',(x-.06,.087,z+.55),(.20,.008,.12),glass,.006)
        for zz in [z+.49,z+.57]:cyl('Control dial',(x+.12,.08,zz),.021,.025,dark,18,(math.pi/2,0,0))
    tube('Flexible inspection lamp stem',[(.55,.20,z),(.61,.20,z+.45),(.30,.05,z+.70)],.014,dark)
    cyl('Inspection lamp shade',(.30,.05,z+.67),.08,.10,paint,24)
    box('Closed visual circuit carrier',(-.20,-.09,z+.026),(.24,.18,.035),paint,.005)
    for i in range(3):rod('Insulated probe handle',(-.36+i*.12,-.24,z+.02),(-.36+i*.12,-.07,z+.02),.010,red if i==0 else rubber)

def make_crystal_research_station():
    z=bench(1.45,.75,.86,True,False)
    box('Isolation plinth',(-.15,.03,z+.08),(.65,.58,.15),dark,.018)
    cyl('Specimen chamber base',(-.15,.03,z+.19),.22,.08,steel,32)
    for i in range(4):
        a=i*math.tau/4;rod('Containment cage upright',(-.15+math.cos(a)*.20,.03+math.sin(a)*.20,z+.22),(-.15+math.cos(a)*.20,.03+math.sin(a)*.20,z+.64),.014,steel)
    torus('Upper specimen ring',(-.15,.03,z+.64),.20,.018,steel,segments=32)
    # Fictional inert faceted sample; no established crystal power or glow assigned.
    loft('Inert research crystal',[(z+.23,.055,.05,-.15,.03),(z+.43,.062,.053,-.14,.03),(z+.55,.006,.005,-.13,.03)],glass,6)
    box('Separated measurement console',(.47,-.08,z+.15),(.30,.35,.30),cream,.023)
    display=box('Sloped console display',(.47,-.265,z+.22),(.21,.012,.12),glass,.006);display.rotation_euler[0]=-.15
    for x in [.40,.52]:cyl('Console dial',(x,-.27,z+.09),.023,.024,dark,18,(math.pi/2,0,0))
    tube('Shielded instrument cable',[(.35,.03,z+.18),(.26,.15,z+.03),(.10,.18,z+.05)],.013,rubber)

def make_medical_station():
    z=bench(1.35,.68,.88,True,True)
    for x in [-.55,.55]:
        rod('Trolley vertical rail',(x,.25,z),(x,.25,z+.20),.015,steel)
    rod('Trolley rear safety rail',(-.55,.25,z+.20),(.55,.25,z+.20),.015,steel)
    tray('Instrument kidney-tray approximation',(-.30,-.08,z+.02),(.40,.28,.05),steel)
    for i in range(3):rod('Sealed medical instrument',(-.43+i*.10,-.17,z+.032),(-.43+i*.10,.03,z+.032),.006,steel)
    box('Folded sterile pack',(.14,-.10,z+.04),(.26,.23,.07),cloth,.012)
    box('Medical storage case',(.40,.12,z+.18),(.34,.29,.35),cream,.021)
    box('Case marked panel',(.40,-.031,z+.20),(.12,.004,.12),red,.004)
    box('Medical cross vertical',(.40,-.035,z+.20),(.025,.004,.09),cream,.001)
    box('Medical cross horizontal',(.40,-.035,z+.20),(.09,.004,.025),cream,.001)
    # Original neutral medical case icon, not an organization emblem.
    container('Closed waste container',(-.48,.07,0),.16,.42,cream)
    for x in [-.52,.52]:
        for y in [-.25,.25]:cyl('Trolley castor',(x,y,.06),.055,.035,rubber,18,(math.pi/2,0,0))

def make_salvage_station():
    z=bench(1.5,.75,.84,True,False);vice((-.43,-.13,z),1.0)
    box('Parts back panel',(0,.31,z+.25),(1.30,.035,.48),rust,.009)
    for i in range(3):tray('Sorting bin',(-.05+i*.24,.14,z+.03),(.21,.26,.12),paint)
    for i in range(5):
        o=box('Recovered metal casing',(.10+i*.07,-.12,z+.06),(.10,.18,.06),steel,.009);o.rotation_euler[2]=i*.33
    box('Lower scrap crate',(0,0,.22),(.88,.52,.30),wood,.010)
    for x in [-.30,.30]:box('Scrap crate ground runner',(x,0,.035),(.08,.52,.07),wood,.005)
    for i in range(4):box('Crate reinforcing band',(-.35+i*.23,-.27,.22),(.035,.018,.32),dark,.003)
    hammer((-.50,.21,z+.03),.25)

def make_resource_processing_station():
    # Hand sorting/crushing visual station: sloped feed hopper, enclosed drum,
    # collection tray and crank; decorative non-operational geometry only.
    feet(.82,.56,.70,dark)
    box('Processing support deck',(0,0,.72),(1.10,.72,.06),wood,.009)
    v=[(-.30,-.24,.98),(.30,-.24,.98),(.30,.24,.98),(-.30,.24,.98),(-.14,-.12,.78),(.14,-.12,.78),(.14,.12,.78),(-.14,.12,.78)]
    mesh('Flared feed hopper',v,[(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7),(4,5,6,7)],dark,.008)
    for x in [-.30,.30]:rod('Hopper rim',(x,-.24,.98),(x,.24,.98),.012,steel)
    cyl('Enclosed processing drum',(0,0,.80),.18,.62,paint,28,(0,math.pi/2,0),.009)
    torus('Crank wheel',(.42,0,.80),.18,.018,dark,(0,math.pi/2,0),28)
    for a in [0,math.tau/3,math.tau*2/3]:rod('Crank spoke',(.42,0,.80),(.42,math.cos(a)*.16,.80+math.sin(a)*.16),.010,steel)
    rod('Crank hand grip',(.42,-.15,.88),(.56,-.15,.88),.020,wood)
    tray('Graded collection tray',(0,-.18,.43),(.69,.46,.12),wood)
    for y in [-.28,.28]:box('Collection shelf cross member',(0,y,.405),(.88,.045,.045),dark,.004)
    for x in [-.29,.29]:box('Collection tray support runner',(x,-.07,.412),(.045,.70,.025),wood,.003)

def make_woodworking_plane():
    profile('Plane cast sole',[(-.115,0),(.12,0),(.135,.013),(.125,.035),(-.12,.035),(-.13,.018)],.065,mat=dark,r=.003)
    box('Machined plane sole',(0,0,.003),(.24,.068,.006),steel,.001)
    box('Angled iron clamp',(-.005,0,.060),(.055,.045,.012),steel,.002).rotation_euler[1]=-.63
    cyl('Plane cap adjustment wheel',(.030,0,.080),.017,.015,brass,16,(0,math.pi/2,0))
    loft('Front wooden knob',[(.035,.018,.018,.083,0),(.060,.020,.020,.083,0),(.088,.025,.025,.083,0),(.101,.014,.014,.083,0)],wood,20)
    profile('Rear shaped wooden tote',[(-.105,.03),(-.085,.03),(-.055,.105),(-.075,.145),(-.097,.151),(-.111,.133),(-.085,.103)],.028,mat=wood,r=.006,bevel_segments=4)

def make_wrench():
    # Open ended silhouette, no working screw dimensions.
    profile('Forged wrench body',[(-.018,0),(-.022,.16),(-.043,.19),(-.046,.23),(-.026,.252),(-.023,.219),(.008,.207),(.032,.233),(.044,.216),(.033,.184),(.017,.160),(.016,0)],.012,mat=steel,r=.003)
    torus('Closed ring end',(0,0,-.010),.025,.009,steel,(math.pi/2,0,0),24)
    box('Inset handle stamping',(0,-.007,.075),(.012,.002,.065),dark,.001)

def make_pliers():
    for side in [-1,1]:
        points=[(side*.008,.12),(side*.028,.07),(side*.052,-.075),(side*.043,-.11),(side*.025,-.105),(side*.008,.04),(-side*.005,.10)]
        profile('Forged plier arm',points,.014,(0,side*.004,0),steel,.004)
        grip=profile('Molded plier grip',[(side*.025,.035),(side*.054,-.075),(side*.045,-.115),(side*.023,-.11),(side*.012,.025)],.022,(0,side*.004,0),red,.007)
        profile('Tapered plier jaw',[(side*.008,.105),(side*.025,.14),(side*.015,.19),(side*.002,.19),(side*.001,.135)],.016,(0,side*.004,0),steel,.002)
    cyl('Plier pivot',(0,-.014,.108),.015,.010,dark,20,(math.pi/2,0,0))

def make_portable_drill():
    profile('Molded drill exterior',[(-.085,.0),(.06,.0),(.09,.035),(.078,.095),(.030,.12),(-.075,.11),(-.10,.08)],.080,(0,0,.16),paint,.012)
    profile('Contoured drill grip',[(-.015,.18),(.035,.18),(.015,.035),(-.025,.025),(-.046,.055)],.058,mat=rubber,r=.009)
    box('Battery pack',(-.020,0,.028),(.12,.085,.055),dark,.010)
    chuck=cyl('Exterior chuck housing',(.10,0,.22),.031,.058,steel,24,(0,math.pi/2,0),.003)
    # A shallow decorative recess and three visible jaw faces, not a mechanism.
    cutter=cyl('Temporary chuck recess',(.133,0,.22),.012,.024,rubber,24,(0,math.pi/2,0),r=0)
    subtract(chuck,cutter);bpy.data.objects.remove(cutter,do_unlink=True)
    for a in [0,math.tau/3,math.tau*2/3]:
        jaw=box('Recessed decorative chuck jaw',(.124,math.cos(a)*.008,.22+math.sin(a)*.008),(.008,.006,.006),dark,.001)
        jaw.rotation_euler[0]=a
    cyl('Chuck collar',(.074,0,.22),.037,.025,rubber,24,(0,math.pi/2,0),.002)
    box('Trigger visual tab',(.023,-.001,.15),(.018,.048,.029),rubber,.005)
    for i in range(5):box('Housing vent inset',(-.071+i*.012,-.041,.226),(.005,.002,.035),dark,.001)
    for x in [-.066,.046]:bolt('Housing fastener',(x,-.043,.19),.005)

def make_multi_tool():
    for side in [-1,1]:
        box('Folded handle shell',(side*.018,0,.060),(.025,.025,.12),steel,.006)
        box('Recessed grip panel',(side*.018,-.013,.060),(.017,.002,.070),dark,.003)
        for z in [.014,.106]:cyl('Handle pivot',(side*.018,-.015,z),.006,.006,steel,16,(math.pi/2,0,0))
    profile('Closed folded jaw silhouette',[(-.021,.115),(-.025,.142),(-.012,.172),(.012,.172),(.025,.142),(.021,.115)],.017,mat=dark,r=.003)
    tube('Carrying lanyard loop',[(-.01,0,.0),(-.012,0,-.013),(.012,0,-.013),(.01,0,.0)],.003,steel)

BUILDERS={
'anvil_station':make_anvil_station,'forge':make_forge,'sewing_station':make_sewing_station,
'stoneworking_station':make_stoneworking_station,'metalworking_bench':make_metalworking_bench,
'leatherworking_station':make_leatherworking_station,'armor_assembly_bench':make_armor_assembly_bench,
'cooking_station':make_cooking_station,'food_preservation_station':make_food_preservation_station,
'water_purification_station':make_water_purification_station,'chemistry_laboratory':make_chemistry_laboratory,
'electronics_bench':make_electronics_bench,'crystal_research_station':make_crystal_research_station,
'medical_station':make_medical_station,'salvage_station':make_salvage_station,
'resource_processing_station':make_resource_processing_station,
'woodworking_plane':make_woodworking_plane,'wrench':make_wrench,'pliers':make_pliers,
'portable_drill':make_portable_drill,'multi_tool':make_multi_tool}
UTIL_IDS={'woodworking_plane','wrench','pliers','portable_drill','multi_tool'}

def unwrap(o):
    # Local box-projected physical UV scale; grain stays coherent along framing.
    uv=o.data.uv_layers.new(name='MaterialUV') if not o.data.uv_layers else o.data.uv_layers.active
    for poly in o.data.polygons:
        normal=poly.normal;dominant=max(range(3),key=lambda i:abs(normal[i]))
        axes=[i for i in range(3) if i!=dominant]
        # Wood grain follows the actual long axis of each framing member;
        # cloth and metal keep stable world-size texel density.
        material_name=o.data.materials[poly.material_index].name.lower() if o.data.materials else ''
        if 'walnut' in material_name or 'endgrain' in material_name:
            long_axis=max(axes,key=lambda i:o.dimensions[i])
            axes=[i for i in axes if i!=long_axis]+[long_axis]
        elif 2 in axes:axes=[i for i in axes if i!=2]+[2]
        for loop in poly.loop_indices:
            co=o.data.vertices[o.data.loops[loop].vertex_index].co
            uv.data[loop].uv=(co[axes[0]]/.35,co[axes[1]]/.35)

def save_asset(id):
    out=UTILITY if id in UTIL_IDS else STATIONS
    objects=list(bpy.context.scene.objects)
    root=bpy.data.objects.new(id+'__ROOT',None);bpy.context.collection.objects.link(root)
    root['asset_id']=id;root['units']='metres';root['generation_method']='original Blender authored fixed exterior'
    root['notes']='Static visual game prop. No operational construction details or safety certification.'
    component_count=0
    for o in objects:
        if o.type!='MESH':continue
        o.parent=root;o['component_id']=o.name;o['moving']=False
        unwrap(o);component_count+=1
    # Keep material image paths relative to the saved blend file.
    for image in bpy.data.images:
        if image.filepath:
            absolute=Path(bpy.path.abspath(image.filepath)).resolve()
            image.filepath='//'+os.path.relpath(absolute,out)
    bpy.ops.wm.save_as_mainfile(filepath=str(out/(id+'.blend')))
    bpy.ops.export_scene.gltf(filepath=str(out/(id+'.glb')),export_format='GLB',export_apply=True,export_yup=True,export_extras=True,export_materials='EXPORT')
    triangles=sum(len(p.vertices)-2 for o in objects if o.type=='MESH' for p in o.data.polygons)
    bounds=[]
    for o in objects:
        if o.type=='MESH':bounds.extend([o.matrix_world@Vector(c) for c in o.bound_box])
    dims=[max(p[i] for p in bounds)-min(p[i] for p in bounds) for i in range(3)]
    record={'id':id,'asset_path':'res://assets/'+('utility' if id in UTIL_IDS else 'stations')+'/'+id+'.glb','triangles':triangles,'components':component_count,'dimensions_blender_xyz':dims,'status':'authored_pending_native_review','provenance':'Original project game art; shared material sources retain assets/materials provenance','method':'premade'}
    json.dump(record,open(out/(id+'.json'),'w'),indent=2)
    # Resolve paths before changing blend directory on next model.
    for image in bpy.data.images:
        if image.filepath:image.filepath=bpy.path.abspath(image.filepath)
    bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
    return record

argv=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
ids=list(BUILDERS)
if '--ids' in argv:ids=argv[argv.index('--ids')+1].split(',')
records=[]
for id in ids:
    BUILDERS[id]();records.append(save_asset(id));print('AUTHORED',id,records[-1]['triangles'],flush=True)
all_records=[]
for directory in [STATIONS,UTILITY]:
    for path in sorted(directory.glob('*.json')):
        if path.name=='build_manifest.json':continue
        try:
            record=json.load(open(path))
            if record.get('id') in BUILDERS and record.get('asset_path'):all_records.append(record)
        except (ValueError,AttributeError):pass
json.dump({'art_source':'Original Predator Isle authored exterior assets','items':all_records,'render_status':'Native review pending; no realism guarantee from structural checks.'},open(STATIONS/'build_manifest.json','w'),indent=2)
print('STATION_AUTHORING_COMPLETE',len(records),flush=True)
