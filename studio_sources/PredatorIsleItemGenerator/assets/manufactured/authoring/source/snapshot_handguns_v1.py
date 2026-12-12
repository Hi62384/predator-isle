"""Original exterior game-art revision, approved M1911 visual target.
No functional internals or manufacturing information. Fixed configurations only.
Manufacturer reference imagery is used for visual study, never shipped as textures.
"""
from math import sin, cos, pi, sqrt
from pathlib import Path
import lane_handguns as legacy
from lane_m1911_realism import S, catmull, cut_profile, subtle_bevel, cleanup_native, union_frame_guard

ROSTER=('PipePistol','ScrapRevolver','Glock17','BerettaM9','SmithWesson686','Glock19','DesertEagle','FNFiveSeven','ColtPython','RugerSuperRedhawk','SnubNoseRevolver')
PRIORITY=ROSTER[:5]


def install_materials(api):
    import bpy
    from PIL import Image
    import numpy as np
    root=Path(__file__).resolve().parent/'textures_handguns';root.mkdir(exist_ok=True)
    size=1024; y,x=np.mgrid[0:size,0:size];rng=np.random.default_rng(73)
    for name,check,base,rough in [('moulded_polymer',False,(.036,.038,.037),.58),('grip_checkered',True,(.020,.021,.020),.66),('grip_rubber',False,(.015,.016,.015),.76)]:
        noise=rng.normal(0,1,(size,size)); h=noise*.035
        if check:h+=.16*(np.cos((x+y)*2*pi/16)+np.cos((x-y)*2*pi/16))
        else:h+=.025*np.sin(x*.41)*np.sin(y*.37)
        dy,dx=np.gradient(h);n=np.stack([-dx,-dy,np.ones_like(h)],2);n/=np.linalg.norm(n,axis=2)[:,:,None]
        normal=(np.clip(n*.5+.5,0,1)*255).astype('uint8'); npath=root/(name+'_normal.png');Image.fromarray(normal).save(npath)
        gray=np.clip(rough+noise*.014,0,1);rpath=root/(name+'_roughness.png');Image.fromarray((gray*255).astype('uint8')).save(rpath)
        m=bpy.data.materials.new('REALISM_'+name);m.use_nodes=True;m.diffuse_color=(*base,1);m.roughness=rough
        bs=m.node_tree.nodes.get('Principled BSDF');bs.inputs['Base Color'].default_value=(*base,1);bs.inputs['Roughness'].default_value=rough;bs.inputs['Specular IOR Level'].default_value=.30
        for p,slot in [(npath,'Normal'),(rpath,'Roughness')]:
            tex=m.node_tree.nodes.new('ShaderNodeTexImage');tex.image=bpy.data.images.load(str(p),check_existing=True);tex.image.colorspace_settings.name='Non-Color';tex.image.pack()
            if slot=='Normal':
                nm=m.node_tree.nodes.new('ShaderNodeNormalMap');nm.inputs['Strength'].default_value=.34 if check else .22;m.node_tree.links.new(tex.outputs['Color'],nm.inputs['Color']);m.node_tree.links.new(nm.outputs['Normal'],bs.inputs['Normal'])
            else:m.node_tree.links.new(tex.outputs['Color'],bs.inputs[slot])
        api.materials[name]=m
    api.materials['polymer']=api.materials['moulded_polymer'];api.materials['rubber']=api.materials['grip_rubber']


def loft_profile(s,name,ps,width,mat='blued_matte',part='fixed',x=0,bulge=0,bevel=.14):
    """Continuous crowned side panels and frames, not layered flat plaques."""
    ps=catmull(ps,3) if len(ps)<30 else ps
    cy=sum(p[0] for p in ps)/len(ps);cz=sum(p[1] for p in ps)/len(ps)
    # Cross-width rounds return into planar side cap. Entire mesh is watertight.
    rings=[(-.5,.965),(-.46,.99),(-.35,1),(.35,1),(.46,.99),(.5,.965)]
    vs=[(x+t*width,cy+(y-cy)*scale,cz+(z-cz)*scale) for t,scale in rings for y,z in ps]
    N=len(ps);fs=[]
    for j in range(len(rings)-1):
        for i in range(N):fs.append((j*N+i,j*N+(i+1)%N,(j+1)*N+(i+1)%N,(j+1)*N+i))
    fs+=[tuple(reversed(range(N))),tuple((len(rings)-1)*N+i for i in range(N))]
    ob=s.mesh(name,vs,fs,mat,part,bevel=bevel,smooth=True)
    for p in ob.data.polygons:
        if len(p.vertices)>4:p.use_smooth=False
    return ob


def ring(s,name,outer,inner,width,mat,part='fixed'):
    outer=catmull(outer,4);inner=catmull(inner,4);assert len(outer)==len(inner)
    N=len(outer);vs=[(x,y,z) for x,ps in [(-width/2,outer),(width/2,outer),(-width/2,inner),(width/2,inner)] for y,z in ps];fs=[]
    for i in range(N):
        j=(i+1)%N;fs +=[(i,j,N+j,N+i),(2*N+j,2*N+i,3*N+i,3*N+j),(i,2*N+i,2*N+j,j),(N+j,3*N+j,3*N+i,N+i)]
    return s.mesh(name,vs,fs,mat,part,bevel=.12,smooth=True)


def slide_shell(s,name,y1,y2,section,mat,grooves=(),part='slide',slant=0):
    stations=[(y1,0),(y1+.8,0),(y2-.8,0),(y2,0)]
    for y in grooves:stations.extend([(y-.72,0),(y-.4,1),(y+.32,1),(y+.62,0)])
    stations.sort();vs=[]
    for y,depth in stations:
        for x,z in section:
            groove=depth*.38*min(1,max(0,(z-35)/3))*min(1,max(0,(63-z)/3))
            xx=x-(1 if x>0 else -1)*groove
            yy=y+slant*(z-40) if depth or (grooves and min(grooves)-1<y<max(grooves)+1) else y
            vs.append((xx,yy,z))
    N=len(section);fs=[]
    for j in range(len(stations)-1):
        for i in range(N):fs.append((j*N+i,j*N+(i+1)%N,(j+1)*N+(i+1)%N,(j+1)*N+i))
    fs +=[tuple(reversed(range(N))),tuple((len(stations)-1)*N+i for i in range(N))]
    ob=s.mesh(name,vs,fs,mat,part,smooth=False,weighted=True);subtle_bevel(ob,.13,2)
    return ob


def screws(s,positions,x,r=2.2,mat='blued_matte'):
    for j,(y,z) in enumerate(positions):
        for side in [-1,1]:
            ob=s.cyl('Inset_screw_%s_%s'%(j,side),(side*(x-.3),y,z),(side*(x+.22),y,z),r,mat,v=24)
            cut_profile(s,ob,'Cut_screw_slot',[(y-r*.8,z-.28),(y+r*.8,z-.28),(y+r*.8,z+.28),(y-r*.8,z+.28)],side*x-.5,side*x+.5)


def trigger(s,y,z,mat='blued_matte',width=7):
    ps=[(y,z),(y+3.8,z-1),(y+2,z-8),(y+2.5,z-15),(y+6,z-21),(y+7,z-23),(y+4,z-23.3),(y-.2,z-19),(y-2,z-13),(y-2.2,z-7)]
    s.profile('Curved_trigger_shoe',catmull(ps,3),width,mat,'trigger',bevel=.15);s.pivot('trigger',(0,y+1,z),'X','rotation')


def muzzle(s,y,z,r=7.4,ri=4.3,mat='blued'):
    s.tube('Machined_muzzle_crown',(0,y,z),(0,y+3,z),r,ri,mat,v=48)
    s.cyl('Capped_muzzle_shadow',(0,y+2.6,z),(0,y+2.9,z),ri*.98,'black_oxide',v=32)


def sights(s,front,rear,z,part='slide',white=True):
    s.profile('Fixed_front_blade',[(front-4,z),(front+4,z),(front+3,z+4.3),(front-2,z+4.3)],3.3,'blued_matte',part,bevel=.12)
    s.box('Rear_sight_foot',(0,rear,z+.7),(15,7,1.7),'blued_matte',part,.12)
    for side in [-1,1]:s.box('Rear_notch_wing'+str(side),(side*4.6,rear,z+2.5),(5.2,6,3.8),'blued_matte',part,.13)
    if white:s.box('Front_sight_paint',(0,front+3.1,z+2.5),(1.4,.2,1.4),'sight_white',part,.04)


def finish(w,notes):
    w.root['art_revision']='Reference-led realism revision after approved M1911'
    return w.finish(notes+' Fixed complete visual game prop. Exterior only; no functional internals. Material-aligned tiling UVs and shared PBR maps, not a unique bake atlas.')


def build_glock(api,compact=False):
    ident='Glock19' if compact else 'Glock17';w=api.weapon(ident,'Glock 19' if compact else 'Glock 17','Pistol');s=S(w)
    front=-146 if not compact else -132;heel=-72 if not compact else -60
    ps=[(front+3,32),(33,32),(39,27),(38,21),(31,18),(31,9),(36,-13),(45,-42),(53,heel+6),(49,heel),(13,heel),(8,heel+6),(3,-43),(-3,-23),(-6,-2),(-12,13),(-53,13),(front+3,20)]
    frame=loft_profile(s,'Continuous_moulded_frame',ps,27,'polymer',bevel=.25)
    guard=ring(s,'Integral_square_guard',[(-63,15),(-64,-13),(-58,-24),(-43,-28),(-20,-29),(-10,-23),(-8,2),(-12,14)],[(-57,8),(-58,-12),(-53,-19),(-42,-22),(-21,-23),(-16,-18),(-15,1),(-19,8)],11,'polymer')
    union_frame_guard(s,frame,guard)
    # Separate inset skin has no raised stud geometry; normal map carries fine texture.
    gp=[(2,3),(24,7),(28,-1),(34,-23),(44,heel+9),(18,heel+7),(12,-43),(5,-24)]
    for side in [-1,1]:loft_profile(s,'Fine_stipple_grip_'+str(side),gp,.55,'grip_checkered',x=side*13.3,bevel=.05)
    section=[(-12.7,33),(12.7,33),(12.7,55),(10.1,59.5),(-10.1,59.5),(-12.7,55)]
    ob=slide_shell(s,'Continuous_nitrided_slide',front,35,section,'blued_matte',[9+i*2.4 for i in range(9)])
    cut_profile(s,ob,'Rounded_exterior_ejection_port',catmull([(-36,65),(-7,65),(-7,46),(-9,44),(-33,44),(-36,47)],3),-7.5,15)
    subtle_bevel(ob,.1,2)
    s.profile('Curved_chamber_hood',[(-35,46),(-9,46),(-9,58),(-35,58)],19,'black_oxide',bevel=.25)
    muzzle(s,front-.4,47.5,7.3,4.2,'black_oxide');s.cyl('Recoil_face',(0,front-.2,37.5),(0,front+.5,37.5),3.1,'black_oxide',v=32)
    sights(s,front+9,22,59.5)
    for side in [-1,1]:
        s.box('Takedown_tab'+str(side),(side*13.6,-27,25),(1.0,7,3),'black_oxide',bevel=.12)
    s.profile('Left_slide_stop',[(-10,29),(9,29),(11,26),(1,24),(-10,25)],1.4,'blued',x=-14,bevel=.13)
    for y,z in [(-13,20),(14,19)]:s.cyl('Frame_pin',( -13.6,y,z),(-13.2,y,z),1.65,'black_oxide',v=24)
    s.box('Magazine_release',(-13.9,-4,1),(1.3,8,5),'polymer',bevel=.25)
    trigger(s,-23,11,'polymer',7)
    s.profile('Trigger_safety_tab',[(-24,9),(-25,2),(-24,-8),(-20,-12),(-19,-10),(-22,-6),(-23,4)],1.1,'black_oxide','trigger',bevel=.1)
    s.profile('Magazine_visual_body',[(10,-4),(27,-2),(45,heel+4),(18,heel+4)],20,'black_oxide','magazine',bevel=.3)
    s.profile('Magazine_baseplate',[(12,heel+3),(49,heel+3),(51,heel-2),(13,heel-3)],29,'polymer','magazine',bevel=.4)
    s.pivot('slide',(0,0,47),'Y','translation');s.pivot('magazine',(0,26,heel),'Z','translation')
    return finish(w,'Gen3-family fixed iron-sight silhouette. Continuous chamfered steel slide with incised rear serrations, bounded exterior port, continuous polymer frame and inset grip surface. References: https://eu.glock.com/en/products/pistols/g17 ; https://eu.glock.com/en/Newsletter/Evolution-of-GLOCK17')


def build_beretta(api):
    w=api.weapon('BerettaM9','Beretta M9','Pistol');s=S(w)
    # Photo landmarks of production open-slide family; no attached rail or accessory.
    p=[(-160,32),(-36,33),(30,33),(34,26),(45,21),(47,17),(34,16),(29,11),(28,1),(31,-16),(38,-57),(33,-68),(7,-69),(-2,-61),(-9,-35),(-12,-15),(-12,3),(-16,12),(-55,12),(-74,17),(-158,22)]
    frame=loft_profile(s,'Continuous_alloy_frame',p,27,'blued_matte',bevel=.16)
    gu=ring(s,'Integral_curved_guard',[(-64,14),(-67,-6),(-62,-20),(-49,-27),(-28,-29),(-14,-23),(-10,-8),(-13,13)],[(-57,7),(-60,-6),(-56,-15),(-46,-21),(-28,-23),(-20,-18),(-17,-7),(-20,7)],10,'blued_matte')
    union_frame_guard(s,frame,gu)
    gp=[(-4,12),(22,15),(26,6),(25,-8),(34,-56),(29,-64),(8,-64),(1,-54),(-5,-29),(-8,-9)]
    for side in [-1,1]:
        loft_profile(s,'Crowned_grip_panel'+str(side),gp,4.4,'polymer',x=side*14,bevel=.16)
        inset=[(-1,1),(18,5),(20,-6),(28,-53),(24,-59),(11,-59),(5,-50),(-1,-27),(-4,-9)]
        loft_profile(s,'Inset_cut_checkering'+str(side),inset,.35,'grip_checkered',x=side*16.3,bevel=.04)
    screws(s,[(8,-1),(19,-54)],16.55,2.7,'blued')
    crown=[(-14,33.6),(14,33.6),(14,46),(11.8,54),(8,58.5),(-8,58.5),(-11.8,54),(-14,46)]
    ob=slide_shell(s,'Continuous_open_slide',-160,32,crown,'blued_polished',[(-20+i*2.0) for i in range(19)],slant=-.22)
    # One continuous casing, genuinely open along the top, with lower cheeks remaining.
    cut_profile(s,ob,'Long_open_top',catmull([(-145,70),(-38,70),(-38,49),(-43,45),(-133,45),(-145,50)],3),-15.5,15.5)
    subtle_bevel(ob,.12,2)
    s.cyl('Exposed_barrel_exterior',(0,-166,48),(0,-35,48),7.1,'blued',v=56);muzzle(s,-168,48,7.2,4.1,'blued')
    s.profile('Exterior_hood',[(-45,46),(-32,46),(-32,58),(-44,58)],16,'blued',bevel=.3)
    for side in [-1,1]:
        s.cyl('Safety_pivot'+str(side),(side*14,19,51),(side*15.7,19,51),3.8,'blued','slide',v=32)
        s.profile('Decocker_paddle'+str(side),[(14,54),(25,54),(29,49),(26,46),(16,48)],2.3,'blued','slide',x=side*16,bevel=.22)
    s.profile('Slide_stop',[(-31,28),(5,28),(11,24),(4,21),(-30,23)],1.6,'blued',x=-14.5,bevel=.2)
    s.cyl('Takedown_pivot',(-14,-45,24),(-15.8,-45,24),4.2,'blued',v=32)
    s.profile('Takedown_lever',[(-47,24),(-39,24),(-36,16),(-42,14)],1.8,'blued',x=-15,bevel=.2)
    s.cyl('Magazine_release',(-15,-10,-1),(-17,-10,-1),3.4,'blued',v=32)
    trigger(s,-25,11,'blued',7)
    # Ring hammer with the same visual width as production-family reference.
    ring(s,'Exposed_ring_hammer',[(29,39),(38,39),(44,51),(38,58),(30,54)],[(32,44),(36,44),(39,51),(36,54),(32,51)],6,'blued','hammer')
    s.pivot('hammer',(0,33,40),'X','rotation')
    sights(s,-153,22,58.5)
    s.profile('Magazine_body',[(1,-5),(22,-3),(31,-65),(9,-67)],20,'black_oxide','magazine',bevel=.3)
    s.profile('Magazine_floorplate',[(4,-67),(35,-67),(35,-72),(6,-72)],29,'polymer','magazine',bevel=.4)
    s.pivot('slide',(0,0,46),'Y','translation');s.pivot('magazine',(0,18,-67),'Z','translation')
    return finish(w,'M9/92FS classic non-railed exterior study. Production-family profile referenced to https://www.berettadefense.com/products/92fs-bdt/ ; continuous open-top slide and machined frame, crowned black checkered grips, fixed iron sights.')


def build_all(api,only=None):
    install_materials(api)
    builders={'Glock17':lambda:build_glock(api),'Glock19':lambda:build_glock(api,True),'BerettaM9':lambda:build_beretta(api)}
    return [builders[i]() for i in ROSTER if i in builders and (only is None or i in only)]
