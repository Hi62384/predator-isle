"""Original exterior game-art revision, approved M1911 visual target.
No functional internals or manufacturing information. Fixed configurations only.
Manufacturer reference imagery is used for visual study, never shipped as textures.
"""
from math import sin, cos, pi, sqrt, exp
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
    control=api.materials['moulded_polymer'].copy();control.name='REALISM_neutral_control_polymer';control.diffuse_color=(.12,.13,.14,1);control.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(.12,.13,.14,1);api.materials['control_polymer']=control

    period=24;wave=(.5+.5*np.cos(x*2*pi/period))*(.5+.5*np.cos(y*2*pi/period))
    h=np.minimum(wave*2.4,.30);dy,dx=np.gradient(h);n=np.stack([-dx,-dy,np.ones_like(h)],2);n/=np.linalg.norm(n,axis=2)[:,:,None]
    path=root/'glock_polymer_stipple_normal.png';Image.fromarray((np.clip(n*.5+.5,0,1)*255).astype('uint8')).save(path)
    m=api.materials['moulded_polymer'].copy();m.name='Glock_polymer_stipple';bs=m.node_tree.nodes.get('Principled BSDF');bs.inputs['Base Color'].default_value=(.022,.024,.023,1)
    for link in list(m.node_tree.links):
        if link.to_node==bs and link.to_socket==bs.inputs['Normal']:m.node_tree.links.remove(link)
    tex=m.node_tree.nodes.new('ShaderNodeTexImage');tex.image=bpy.data.images.load(str(path),check_existing=True);tex.image.colorspace_settings.name='Non-Color';tex.image.pack();nm=m.node_tree.nodes.new('ShaderNodeNormalMap');nm.inputs['Strength'].default_value=.65;m.node_tree.links.new(tex.outputs['Color'],nm.inputs['Color']);m.node_tree.links.new(nm.outputs['Normal'],bs.inputs['Normal']);api.materials['grip_stipple']=m


def bounded_curve(ps,steps=3):
    n=len(ps);out=[];tang=[]
    for i,p in enumerate(ps):
        a=ps[(i-1)%n];b=ps[(i+1)%n];t=((b[0]-a[0])*.5,(b[1]-a[1])*.5)
        le=sqrt(t[0]**2+t[1]**2);limit=.45*min(sqrt(sum((p[k]-a[k])**2 for k in (0,1))),sqrt(sum((b[k]-p[k])**2 for k in (0,1))))
        tang.append(tuple(v*min(1,limit/max(le,1e-9)) for v in t))
    for i,p in enumerate(ps):
        q=ps[(i+1)%n];a=tang[i];b=tang[(i+1)%n]
        for j in range(steps):
            t=j/steps;out.append(tuple((2*t**3-3*t*t+1)*p[k]+(t**3-2*t*t+t)*a[k]+(-2*t**3+3*t*t)*q[k]+(t**3-t*t)*b[k] for k in (0,1)))
    return out


def planar_slide_normals(ob):
    # Machined planar sides must not interpolate across full-side triangulation.
    for p in ob.data.polygons:p.use_smooth=False


def loft_profile(s,name,ps,width,mat='blued_matte',part='fixed',x=0,bulge=0,bevel=.14):
    """Continuous crowned side panels and frames, not layered flat plaques."""
    ps=bounded_curve(ps,3) if len(ps)<30 else ps
    # Constant-radius local return: never shrink a long frame toward its centroid.
    # The former 3.5% global shrink made the dust cover a thick rounded capsule.
    area=sum(ps[i][0]*ps[(i+1)%len(ps)][1]-ps[(i+1)%len(ps)][0]*ps[i][1] for i in range(len(ps)))
    sign=1 if area>0 else -1
    inward=[]
    for i,p in enumerate(ps):
        a=ps[(i-1)%len(ps)];b=ps[(i+1)%len(ps)]
        edges=[(p[0]-a[0],p[1]-a[1]),(b[0]-p[0],b[1]-p[1])]
        ns=[(-sign*e[1]/max(1e-9,sqrt(e[0]**2+e[1]**2)),sign*e[0]/max(1e-9,sqrt(e[0]**2+e[1]**2))) for e in edges]
        v=(ns[0][0]+ns[1][0],ns[0][1]+ns[1][1]);le=max(1e-9,sqrt(v[0]**2+v[1]**2));v=(v[0]/le,v[1]/le)
        miter=min(1.35,1/max(.3,v[0]*ns[0][0]+v[1]*ns[0][1]));inward.append((v[0]*miter,v[1]*miter))
    radius=min(1.1,width*.23)
    rings=[(-width/2,radius),(-width/2+radius*.29,radius*.29),(-width/2+radius,0),(width/2-radius,0),(width/2-radius*.29,radius*.29),(width/2,radius)]
    vs=[(x+t,y+inward[i][0]*offset,z+inward[i][1]*offset) for t,offset in rings for i,(y,z) in enumerate(ps)]
    N=len(ps);fs=[]
    for j in range(len(rings)-1):
        for i in range(N):fs.append((j*N+i,j*N+(i+1)%N,(j+1)*N+(i+1)%N,(j+1)*N+i))
    fs+=[tuple(reversed(range(N))),tuple((len(rings)-1)*N+i for i in range(N))]
    ob=s.mesh(name,vs,fs,mat,part,bevel=bevel,smooth=True)
    for p in ob.data.polygons:
        if len(p.vertices)>4 or abs(p.normal.x)>.999:p.use_smooth=False
    return ob


def ring(s,name,outer,inner,width,mat,part='fixed'):
    outer=catmull(outer,4);inner=catmull(inner,4);assert len(outer)==len(inner)
    N=len(outer);vs=[(x,y,z) for x,ps in [(-width/2,outer),(width/2,outer),(-width/2,inner),(width/2,inner)] for y,z in ps];fs=[]
    for i in range(N):
        j=(i+1)%N;fs +=[(i,j,N+j,N+i),(2*N+j,2*N+i,3*N+i,3*N+j),(i,2*N+i,2*N+j,j),(N+j,3*N+j,3*N+i,N+i)]
    return s.mesh(name,vs,fs,mat,part,bevel=0,smooth=True)


def slide_shell(s,name,y1,y2,section,mat,grooves=(),part='slide',slant=0,groove_top=None):
    top=max(z for x,z in section) if groove_top is None else groove_top
    stations=[(y1,0),(y1+.8,0),(y2-.8,0),(y2,0)]
    for y in grooves:stations.extend([(y-.72,0),(y-.4,1),(y+.32,1),(y+.62,0)])
    stations.sort();vs=[]
    for y,depth in stations:
        for x,z in section:
            groove=depth*.28*min(1,max(0,(z-35)/3))*min(1,max(0,(top-z)/2))
            xx=x-(1 if x>0 else -1)*groove
            yy=y+slant*(z-40) if depth or (grooves and min(grooves)-1<y<max(grooves)+1) else y
            vs.append((xx,yy,z))
    N=len(section);fs=[]
    for j in range(len(stations)-1):
        for i in range(N):fs.append((j*N+i,j*N+(i+1)%N,(j+1)*N+(i+1)%N,(j+1)*N+i))
    fs +=[tuple(reversed(range(N))),tuple((len(stations)-1)*N+i for i in range(N))]
    ob=s.mesh(name,vs,fs,mat,part,smooth=False,weighted=True);subtle_bevel(ob,.13,2);planar_slide_normals(ob)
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
    record=w.finish(notes+' Fixed complete visual game prop. Exterior only; no functional internals. Material-aligned tiling UVs and shared PBR maps, not a unique bake atlas.')
    for ob in w.collection.objects:
        if ob.type!='MESH':continue
        uv=ob.data.uv_layers.active
        for p in ob.data.polygons:
            name=ob.data.materials[p.material_index].name.lower()
            if not any(k in name for k in ('polymer','grip_checkered','grip_rubber')):continue
            for li in p.loop_indices:
                v=ob.matrix_world@ob.data.vertices[ob.data.loops[li].vertex_index].co
                if abs(p.normal.x)>=max(abs(p.normal.y),abs(p.normal.z)):uv.data[li].uv=(-v.y/.05,v.z/.05)
                elif abs(p.normal.z)>=abs(p.normal.y):uv.data[li].uv=(-v.y/.05,v.x/.05)
                else:uv.data[li].uv=(v.x/.05,v.z/.05)
    from mathutils import Vector
    corrected=0
    for ob in w.collection.objects:
        if ob.type!='MESH':continue
        mesh=ob.data;mesh.calc_loop_triangles();normals=[v.vector.copy() for v in mesh.corner_normals]
        for tri in mesh.loop_triangles:
            avg=sum((normals[i] for i in tri.loops),Vector())
            if avg.length and tri.normal.dot(avg.normalized())<-.05:
                for i in tri.loops:normals[i]=tri.normal.copy()
                corrected+=1
        mesh.normals_split_custom_set(normals)
    record['source_boolean_corner_normal_corrections']=corrected
    return record


def build_glock(api,compact=False):
    ident='Glock19' if compact else 'Glock17';w=api.weapon(ident,'Glock 19' if compact else 'Glock 17','Pistol');s=S(w)
    front=-146 if not compact else -132;heel=-72 if not compact else -60
    front_grip=[(-9-.25*z-sum(1.8*exp(-((z-c)/4)**2) for c in (-18,-39,-59)),z) for z in range(heel+7,8,4)]
    ps=[(front+5,32),(33,32),(39,27),(38,21),(31,18),(31,9),(36,-13),(45,-42),(53,heel+6),(49,heel),(13,heel),(8,heel+6)]+front_grip+[(-12,13),(-53,13),(front+5,20)]
    frame=loft_profile(s,'Continuous_moulded_frame',ps,27,'polymer',bevel=.25)
    # Integral Gen3 dust-cover grooves, fixed to the body, not attachment objects.
    for side in [-1,1]:
        a,b=sorted([side*12.6,side*15])
        cut_profile(s,frame,'Moulded_dustcover_groove',[(front+12,23),(front+58,23),(front+58,25.3),(front+12,25.3)],a,b)
    cut_profile(s,frame,'Single_integral_rail_slot',[(front+22,18),(front+27,18),(front+27,22),(front+22,22)],-16,16)

    guard=ring(s,'Integral_square_guard',[(-62,15),(-63,-10),(-58,-21),(-43,-25),(-22,-26),(-13,-21),(-11,2),(-14,14)],[(-57,8),(-58,-9),(-53,-16),(-42,-20),(-23,-21),(-18,-16),(-16,1),(-20,8)],11,'polymer')
    for v in guard.data.vertices:
        if v.co.z<0:v.co.z*=.70
    union_frame_guard(s,frame,guard)
    import bmesh
    bm=bmesh.new();bm.from_mesh(frame.data)
    bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>3],quad_method='BEAUTY',ngon_method='BEAUTY')
    bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=1e-7)
    bmesh.ops.dissolve_degenerate(bm,dist=1e-7,edges=list(bm.edges));bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(frame.data);bm.free();frame.data.update()
    for p in frame.data.polygons:
        if abs(p.normal.x)>.999:p.use_smooth=False
    # Separate inset skin has no raised stud geometry; normal map carries fine texture.
    gp=[(2,3),(24,7),(28,-1),(34,-23),(44,heel+9),(18,heel+7),(12,-43),(5,-24)]
    for side in [-1,1]:loft_profile(s,'Fine_stipple_grip_'+str(side),gp,.55,'grip_stipple',x=side*13.3,bevel=.05)
    section=[(-12.7,33),(12.7,33),(12.7,55),(10.1,59.5),(-10.1,59.5),(-12.7,55)]
    ob=slide_shell(s,'Continuous_nitrided_slide',front,35,section,'blued_matte',[9+i*2.4 for i in range(9)])
    cut_profile(s,ob,'Rounded_exterior_ejection_port',catmull([(-36,65),(-7,65),(-7,46),(-9,44),(-33,44),(-36,47)],3),-7.5,15)
    subtle_bevel(ob,.1,2);planar_slide_normals(ob)
    s.profile('Curved_chamber_hood',[(-35.7,44.5),(-7.4,44.5),(-7.4,58.9),(-8.2,59.2),(-35,59.2),(-35.7,58.5)],24.0,'black_oxide',bevel=.22)
    from item_studio_revolver_reference import visual_muzzle
    import bpy
    cavity=api.materials['black_oxide'].copy();cavity.name='Glock_matte_closed_visual_recess';bs=cavity.node_tree.nodes.get('Principled BSDF')
    for link in list(cavity.node_tree.links):
        if link.to_node==bs:cavity.node_tree.links.remove(link)
    bs.inputs['Base Color'].default_value=(.003,.003,.003,1);bs.inputs['Metallic'].default_value=0;bs.inputs['Roughness'].default_value=.95;api.materials['cavity_shadow']=cavity
    visual_muzzle(s,front-.4,47.5,7.3,4.2,'black_oxide',surface=ob);s.cyl('Recoil_face',(0,front-.2,37.5),(0,front+.5,37.5),3.1,'black_oxide',v=32)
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
    for component in w.parts['trigger']:
        for v in component.data.vertices:v.co.z=.011+(v.co.z-.011)*.75
    s.pivot('slide',(0,0,47),'Y','translation');s.pivot('magazine',(0,26,heel),'Z','translation')
    return finish(w,'Gen3-family fixed iron-sight silhouette. Continuous chamfered steel slide with incised rear serrations, bounded exterior port, continuous polymer frame and inset grip surface. References: https://eu.glock.com/en/products/pistols/g17 ; https://eu.glock.com/en/Newsletter/Evolution-of-GLOCK17')


def build_beretta(api):
    w=api.weapon('BerettaM9','Beretta M9','Pistol');s=S(w)
    # Photo landmarks of production open-slide family; no attached rail or accessory.
    p=[(-160,32),(-36,33),(30,33),(34,26),(45,21),(47,17),(34,16),(29,11),(28,1),(31,-16),(38,-57),(33,-68),(7,-69),(-2,-61),(-9,-35),(-12,-15),(-12,3),(-16,12),(-55,12),(-74,17),(-158,22)]
    frame=loft_profile(s,'Continuous_alloy_frame',p,27,'blued_matte',bevel=.16)
    gu=ring(s,'Integral_curved_guard',[(-64,14),(-67,-6),(-62,-20),(-49,-27),(-28,-29),(-14,-23),(-10,-8),(-13,13)],[(-57,7),(-60,-6),(-56,-15),(-46,-21),(-28,-23),(-20,-18),(-17,-7),(-20,7)],10,'blued_matte')
    union_frame_guard(s,frame,gu)
    for p in frame.data.polygons:
        if p.center.z<.008 and p.center.y>-.02 and abs(p.normal.x)>.7:p.use_smooth=True
        elif abs(p.normal.x)>.999:p.use_smooth=False
    gp=[(-4,12),(22,15),(26,6),(25,-8),(34,-56),(29,-64),(8,-64),(1,-54),(-5,-29),(-8,-9)]
    for side in [-1,1]:
        loft_profile(s,'Crowned_grip_panel'+str(side),gp,4.4,'polymer',x=side*14,bevel=.16)
        inset=[(-1,1),(18,5),(20,-6),(28,-53),(24,-59),(11,-59),(5,-50),(-1,-27),(-4,-9)]
        loft_profile(s,'Inset_cut_checkering'+str(side),inset,.35,'grip_checkered',x=side*16.3,bevel=.04)
    screws(s,[(8,-1),(19,-54)],16.55,2.7,'blued')
    crown=[(-14,33.6),(14,33.6),(14,46),(11.8,54),(8,58.5),(-8,58.5),(-11.8,54),(-14,46)]
    ob=slide_shell(s,'Continuous_open_slide',-160,32,crown,'blued_polished',[(-20+i*2.0) for i in range(19)],slant=-.22,groove_top=53)
    # One continuous casing, genuinely open along the top, with lower cheeks remaining.
    cut_profile(s,ob,'Long_open_top',catmull([(-145,70),(-38,70),(-38,49),(-43,45),(-133,45),(-145,50)],3),-15.5,15.5)
    subtle_bevel(ob,.12,2);planar_slide_normals(ob)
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
    from item_studio_m1911_integrity import CleanStudyWeapon
    api.weapon=lambda ident,label,category:CleanStudyWeapon(api,ident,label,category)
    install_materials(api)
    builders={'Glock17':lambda:build_glock(api),'Glock19':lambda:build_glock(api,True),'BerettaM9':lambda:build_beretta(api)}
    return [builders[i]() for i in ROSTER if i in builders and (only is None or i in only)]


def cylinder_shell(s,front,rear,z,r,mat,n=6,rough=False):
    seg=96;rings=[(front,0),(front+.6,0),(front+2,0),(front+5,1.7),(front+10,2.25),(rear-10,2.25),(rear-5,1.6),(rear-2,0),(rear,0)]
    vs=[]
    for y,d in rings:
        for i in range(seg):
            a=2*pi*i/seg;dip=max(0,cos(n*a))**2
            rr=r-d*dip+(0.12*sin(17*a) if rough else 0)
            vs.append((rr*cos(a),y,z+rr*sin(a)))
    N=seg;fs=[]
    for j in range(len(rings)-1):
        for i in range(N):fs.append((j*N+i,j*N+(i+1)%N,(j+1)*N+(i+1)%N,(j+1)*N+i))
    fs+=[tuple(reversed(range(N))),tuple((len(rings)-1)*N+i for i in range(N))]
    ob=s.mesh('Scalloped_cylinder_shell',vs,fs,mat,'cylinder',smooth=True)
    for p in ob.data.polygons:
        if len(p.vertices)>4 or abs(p.normal.x)>.999:p.use_smooth=False
    for i in range(n):
        a=2*pi*i/n+pi/2;x=.61*r*cos(a);zz=z+.61*r*sin(a)
        s.tube('Shallow_capped_drum_face_'+str(i),(x,front-.12,zz),(x,front+.5,zz),3.9,3.2,mat,'cylinder',v=24)
        s.cyl('Face_shadow_'+str(i),(x,front+.35,zz),(x,front+.5,zz),3.18,'black_oxide','cylinder',v=20)
    s.cyl('Rear_drum_rim',(0,rear-.4,z),(0,rear+.7,z),r*.96,mat,'cylinder',v=64)
    s.pivot('cylinder',(0,(front+rear)/2,z),'Y','rotation')


def build_revolver(api,ident='SmithWesson686'):
    o={
      'SmithWesson686':('Smith & Wesson Model 686',-239,'stainless',20.5,43,58,'rubber'),
      'ColtPython':('Colt Python',-228,'blued_polished',20,43,61,'wood'),
      'RugerSuperRedhawk':('Ruger Super Redhawk',-270,'stainless',23,46,64,'ruger'),
      'SnubNoseRevolver':('Snub-Nose Revolver',-115,'blued',18,39,53,'round')
    }[ident]
    label,front,mat,r,bz,top,grip=o;cz=bz-12;cf=-72 if grip=='ruger' else -68;cr=-22
    w=api.weapon(ident,label,'Revolver');s=S(w)
    # Continuous outer forged frame with actual cylinder window cut out.
    p=[(cf-9,top-2),(-11,top+1),(11,top-1),(22,top-6),(28,44),(35,28),(31,16),(23,6),(24,-10),(45,-59),(40,-69),(16,-68),(8,-52),(1,-23),(-2,-2),(-23,1),(cf-9,cz-r-6)]
    ob=loft_profile(s,'Continuous_forged_frame',p,25 if grip!='ruger' else 29,mat,bevel=.16)
    window=[(cf-.8,cz-r-1),(cr+1,cz-r-1),(cr+1,cz+r+1),(cf-.8,cz+r+1)]
    cut_profile(s,ob,'Cylinder_window',window,-20,20);subtle_bevel(ob,.13,2)
    out=[(-45,5),(-49,-9),(-44,-21),(-32,-27),(-17,-27),(-5,-18),(-2,-4),(-4,6)]
    inn=[(-40,1),(-43,-9),(-39,-17),(-30,-22),(-18,-22),(-11,-15),(-8,-3),(-9,1)]
    g=ring(s,'Integral_oval_guard',out,inn,9,mat);union_frame_guard(s,ob,g)
    for p in ob.data.polygons:
        if abs(p.normal.x)>.999:p.use_smooth=False
    if grip=='round':gp=[(12,9),(28,9),(35,-3),(47,-42),(45,-53),(35,-60),(21,-58),(12,-47),(7,-24),(7,-5)]
    else:gp=[(10,12),(29,14),(36,7),(38,-7),(50,-45),(56,-61),(51,-73),(18,-75),(9,-68),(6,-49),(1,-27),(4,-8)]
    material='walnut' if grip in ('wood','round') else 'grip_rubber'
    loft_profile(s,'Rounded_grip_envelope',gp,31 if grip!='ruger' else 34,material,bevel=.3)
    if grip in ('wood','round'):
        ins=[(12,0),(27,2),(32,-9),(43,-48),(41,-60),(23,-63),(15,-54),(11,-29)]
        if grip=='round':ins=[(14,-2),(27,0),(31,-10),(39,-39),(37,-48),(25,-51),(19,-44),(13,-23)]
        for side in [-1,1]:loft_profile(s,'Checkered_walnut_panel'+str(side),ins,.55,'walnut_checkered',x=side*15.55,bevel=.06)
    elif grip=='ruger':
        ins=[(13,-8),(27,-8),(32,-21),(41,-49),(36,-57),(22,-56),(14,-39),(10,-23)]
        for side in [-1,1]:loft_profile(s,'Wood_insert'+str(side),ins,.9,'walnut',x=side*17,bevel=.12)
    else:
        ins=[(10,-7),(28,-7),(33,-20),(45,-58),(39,-65),(21,-65),(14,-50),(7,-25)]
        for side in [-1,1]:loft_profile(s,'Fine_moulded_grip_texture'+str(side),ins,.35,'grip_checkered',x=side*15.5,bevel=.04)
    screws(s,[(26,-38)],17.6 if grip=='ruger' else 15.8,2.4,mat)
    # Extruded exterior barrel shrouds have smooth-continuous transitions, not stacked boxes.
    rear=cf-8
    if grip=='ruger':
        s.cyl('Round_heavy_barrel',(0,front,bz),(0,-101,bz),11.4,mat,v=64)
        sec=[(-15,bz-18),(15,bz-18),(15,bz+11),(11,top),(-11,top),(-15,bz+11)]
        slide_shell(s,'Extended_reinforced_frame',-115,cf+4,sec,mat,part='fixed')
        s.profile('Short_ejector_shroud',[(-135,bz-18),(cf,bz-18),(cf,bz-9),(-135,bz-9)],15,mat,bevel=.3)
    elif grip=='round':
        s.cyl('Short_round_barrel',(0,front,bz),(0,rear,bz),8.9,mat,v=48)
        s.profile('Partial_underlug',catmull([(front+16,bz-13),(rear+3,bz-13),(rear+3,bz-4),(front+13,bz-4)],3),12,mat,bevel=.2)
    else:
        # Rounded full underlug and sides, integral to the one fixed shroud.
        sec=[(-8,bz-19),(8,bz-19),(10,bz-17),(10.5,bz-11),(10.5,bz+1),(9,bz+7),(6,bz+10),(-6,bz+10),(-9,bz+7),(-10.5,bz+1),(-10.5,bz-11),(-10,bz-17)]
        slide_shell(s,'Continuous_full_underlug_shroud',front,rear,sec,mat,part='fixed')
        if grip=='wood':
            s.profile('Ventilated_rib',[(front+2,top),(rear,top),(rear,top+3),(front+2,top+3)],10,mat,bevel=.18)
            for j,y in enumerate([front+6,front+49,front+93,rear-4]):s.box('Rib_bridge'+str(j),(0,y,top-3),(10,5.3,7),mat,bevel=.2)
        else:s.profile('Solid_barrel_rib',[(front+1,bz+8),(rear,bz+8),(rear,top),(front+1,top)],10,mat,bevel=.22)
    muzzle(s,front-.35,bz,9 if grip=='round' else 10.4,4.2,mat)
    cylinder_shell(s,cf,cr,cz,r,mat,5 if grip=='round' else 6)
    s.profile('Crane_arm',[(cf-3,cz-r+2),(cr,cz-r+2),(cr,cz-r+7),(cf+4,cz-r+7),(cf+4,cz-6),(cf-3,cz-6)],7.5,mat,'crane',x=-6,bevel=.22)
    s.pivot('crane',(-6,cr,cz-r+2),'Y','rotation')
    # Cosmetic sideplate is close-flush and follows the recoil-shield outline.
    plate=[(-18,37),(6,39),(22,31),(26,21),(17,8),(-11,7),(-18,12)]
    s.profile('Flush_sideplate',catmull(plate,3),.35,mat,x=12.55 if grip!='ruger' else 14.55,bevel=.06)
    screws(s,[(-11,31),(18,24),(2,10)],12.85 if grip!='ruger' else 14.85,1.65,mat)
    s.profile('Cylinder_release',catmull([(-13,36),(-1,37),(3,32),(-1,27),(-12,28)],3),2.2,'blued_matte',x=-14 if grip!='ruger' else -16,bevel=.18)
    trigger(s,-21,8,mat,7)
    h=[(21,34),(28,35),(31,43),(36,48),(43,51),(43,54),(36,56),(27,48),(24,42)]
    s.profile('Exposed_hammer_spur',catmull(h,2),6.5,mat,'hammer',bevel=.15);s.pivot('hammer',(0,25,38),'X','rotation')
    sights(s,front+12,-4,top+1,'fixed',False)
    if grip!='round':s.box('Front_red_inlay',(0,front+14.7,top+3.4),(2.8,.2,1.8),'sight_red',bevel=.05)
    return finish(w,'Reference-led '+label+' fixed iron-sight configuration. Continuous forged frame, scalloped drum, crowned grips and family-specific barrel silhouette. Primary family reference https://assets.contentstack.io/v3/assets/bltb61dcb3c40854cd9/blt4a7d2ae60ea1f425/63b41bb5ce24c111bb1092fe/164224_Spec_050914.pdf ; remaining family proportions are visual approximations, not manufacturer measurements.')


def build_fiveseven(api):
    w=api.weapon('FNFiveSeven','FN Five-seveN','Pistol');s=S(w)
    ps=[(-156,32),(30,33),(38,29),(44,22),(34,16),(29,7),(32,-17),(40,-63),(34,-77),(4,-77),(-3,-69),(-9,-32),(-12,-4),(-17,9),(-56,9),(-76,17),(-154,21)]
    frame=loft_profile(s,'Sculpted_polymer_frame',ps,28,'polymer',bevel=0)
    g=ring(s,'Integral_large_guard',[(-65,12),(-67,-13),(-60,-27),(-44,-31),(-23,-32),(-12,-23),(-9,-4),(-13,11)],[(-58,5),(-60,-12),(-55,-21),(-43,-25),(-24,-26),(-18,-20),(-16,-3),(-20,5)],11,'polymer')
    for v in g.data.vertices:
        if v.co.z<0:v.co.z*=.55
    union_frame_guard(s,frame,g)
    # Broad grip cross-section is gently crowned, with a shaped thumb transition.
    # Refine only cap triangles for smooth volumetric shading, not the whole gun.
    import bmesh
    bm=bmesh.new();bm.from_mesh(frame.data)
    caps=[f for f in bm.faces if len(f.verts)>4]
    bmesh.ops.triangulate(bm,faces=caps)
    edges=[e for e in bm.edges if all(abs(abs(v.co.x)-.014)<1e-5 for v in e.verts) and all(v.co.z<.014 and v.co.y>-.025 for v in e.verts)]
    if edges:bmesh.ops.subdivide_edges(bm,edges=edges,cuts=2,use_grid_fill=True)
    bm.to_mesh(frame.data);bm.free()
    def grip_crown(obj):
        for v in obj.data.vertices:
            x,y,z=(c*1000 for c in v.co)
            blend=min(1,max(0,(10-z)/24))*min(1,max(0,(y+20)/12))
            if not blend:continue
            center=12+.17*max(0,-z);u=min(1,abs((y-center)/22))
            factor=1-blend*.16*(1-sqrt(max(0,1-u*u)))
            v.co.x*=factor
    grip_crown(frame)
    for side in (-1,1):
        lo,hi=sorted((side*12.7,side*16))
        cut_profile(s,frame,'Fixed_dustcover_side_rebate', [(-145,23),(-83,20),(-83,24),(-145,27)],lo,hi)
    for y in (-139,-126,-113,-100):
        base=21-4*(y+154)/78
        cut_profile(s,frame,'Fixed_underbody_cross_groove',[(y,base-2),(y+4.5,base-2),(y+4.5,base+2),(y,base+2)],-17,17)
    import bmesh
    bm=bmesh.new();bm.from_mesh(frame.data)
    bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>3],quad_method='BEAUTY',ngon_method='BEAUTY');bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=1e-7);bmesh.ops.dissolve_degenerate(bm,dist=1e-7,edges=list(bm.edges));bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(frame.data);bm.free();frame.data.update()
    for p in frame.data.polygons:
        if abs(p.normal.x)>.999:p.use_smooth=False
    gp=[(0,-24),(21,-22),(26,-29),(34,-59),(30,-69),(11,-70),(4,-59),(-1,-35)]
    for side in [-1,1]:
        panel=loft_profile(s,'Inset_grip_skin_'+str(side),gp,.65,'grip_stipple',x=side*13.8,bevel=0)
        # Conform the entire tiny skin shell to the actual frame, not just its border.
        bm=bmesh.new();bm.from_mesh(panel.data);bmesh.ops.triangulate(bm,faces=list(bm.faces))
        bmesh.ops.subdivide_edges(bm,edges=list(bm.edges),cuts=3,use_grid_fill=True)
        bm.to_mesh(panel.data);bm.free();panel.data.update()
        from mathutils import Vector
        frame.data.update()
        for v in panel.data.vertices:
            thickness=(side*v.co.x-.0138)*1.0+.00010
            hit,location,normal,index=frame.ray_cast(Vector((side*.05,v.co.y,v.co.z)),Vector((-side,0,0)))
            if not hit:raise RuntimeError('Grip skin missed its supporting frame')
            v.co.x=location.x+side*thickness
        panel.data.update();panel.data.calc_loop_triangles()
        min_gap=1.0
        for triangle in panel.data.loop_triangles:
            if triangle.normal.x*side<.5:continue
            center=sum((panel.data.vertices[i].co for i in triangle.vertices),Vector())/3
            hit,location,normal,index=frame.ray_cast(Vector((side*.05,center.y,center.z)),Vector((-side,0,0)))
            if not hit:raise RuntimeError('Grip skin triangle lacks frame support')
            gap=(center.x-location.x)*side;min_gap=min(min_gap,gap)
            if gap<.000015 or gap>.0007:raise RuntimeError('Grip skin contact coverage out of bounds: '+str(gap))
        panel['minimum_outer_skin_clearance_m']=min_gap
        for polygon in panel.data.polygons:polygon.use_smooth=True

    sec=[(-14.2,34),(14.2,34),(14.5,47),(14.3,53),(13.5,56),(12.2,59),(10.4,61),(7,62.4),(0,62.7),(-7,62.4),(-10.4,61),(-12.2,59),(-13.5,56),(-14.3,53),(-14.5,47)]
    ob=slide_shell(s,'Continuous_polymer_covered_slide',-158,35,sec,'polymer',[-147+i*2.7 for i in range(10)]+[5+i*2.5 for i in range(11)],slant=.13)
    cut_profile(s,ob,'Bounded_exterior_port',catmull([(-36,69),(-9,69),(-9,48),(-11,46),(-33,46),(-36,49)],3),-7,17)
    subtle_bevel(ob,.10,2)
    for face in ob.data.polygons:face.use_smooth=abs(face.normal.y)<.99
    s.profile('Exterior_hood',[(-35,47),(-10,47),(-10,60),(-35,60)],18,'stainless',bevel=.2)
    from item_studio_revolver_reference import visual_muzzle
    cavity=api.materials['black_oxide'].copy();cavity.name='FN_matte_closed_visual_recess';bs=cavity.node_tree.nodes.get('Principled BSDF')
    for link in list(cavity.node_tree.links):
        if link.to_node==bs:cavity.node_tree.links.remove(link)
    bs.inputs['Base Color'].default_value=(.003,.003,.003,1);bs.inputs['Metallic'].default_value=0;bs.inputs['Roughness'].default_value=.95;api.materials['cavity_shadow']=cavity
    visual_muzzle(s,-159,49,7.1,3.3,'black_oxide',surface=ob);s.cyl('Lower_face_plug',(0,-158.5,38.5),(0,-157.7,38.5),3.6,'black_oxide',v=28)
    trigger(s,-25,10,'polymer',7)
    for side in [-1,1]:
        s.cyl('Seated_safety_disc_'+str(side),(side*13.6,-33,20),(side*14.7,-33,20),5.5,'polymer',v=40)
        s.profile('Low_diagonal_control_tab_'+str(side),[(-39,17),(-30,25),(-27,23),(-36,15)],1.1,'polymer',x=side*15,bevel=.18)
    s.profile('Slide_stop',[(0,28),(21,28),(24,24),(4,22)],1.6,'black_oxide',x=-14.5,bevel=.18)
    s.box('Takedown_lever',(-14.5,-69,25),(1.7,10,6),'control_polymer',bevel=.3)
    s.profile('Magazine_release',[(-8,5),(-1,5),(2,-2),(-4,-5),(-8,-1)],1.6,'control_polymer',x=-14.6,bevel=.25)
    sights(s,-147,24,63)
    s.profile('Magazine_visual_body',[(2,-4),(24,-3),(34,-71),(9,-74)],22,'polymer','magazine',bevel=.3)
    s.profile('Magazine_floorplate',[(2,-73),(39,-72),(40,-78),(5,-79)],31,'polymer','magazine',bevel=.4)
    for component in w.parts['trigger']:
        for v in component.data.vertices:v.co.z=.010+(v.co.z-.010)*.75
    s.pivot('slide',(0,0,48),'Y','translation');s.pivot('magazine',(0,19,-72),'Z','translation')
    return finish(w,'Original Five-seveN family in black, with tall polymer-covered slide, incised front/rear grooves, broad grip, light side controls and fixed iron sights. Exterior source https://fnamerica.com/products/pistols/fn-five-seven/ .')


class RefinedLegacyShape(legacy.Shape):
    """Improvised meshes retain handmade character, with properly sized finish details."""
    def profile(self,n,p,width,mat='steel',x=0,bevel=.7,part='fixed'):
        if ('grip' in n.lower() and 'strap' not in n.lower() and 'band' not in n.lower()) or 'panel' in n.lower():
            return loft_profile(S(self.w),n,p,width,'walnut' if mat in ('wood','wood_dark') else mat,part,x,bevel=min(.22,bevel*.3))
        return super().profile(n,p,width,mat,x,min(.25,bevel*.35),part)
    def box(self,n,c,size,mat='steel',bevel=.7,part='fixed'):
        return super().box(n,c,size,mat,min(.22,bevel*.3),part)


def fine_grip_texture(s,poly,x,mat='rubber',spacing=4.4,depth=.35):
    key='walnut_checkered' if mat in ('wood','wood_dark') else 'grip_checkered'
    for side in [-1,1]:loft_profile(S(s.w),'Fine_inset_surface'+str(side),poly,.25,key,x=side*(x-.5),bevel=.04)


def incised_serrations(s,start,end,zlow,zhigh,halfx,part='slide',slant=0,count=9,mat='steel_dark'):
    import bpy
    for obj in list(s.w.parts[part]):
        if not any(t in obj.name for t in ('shell','Slide','slide','Polymer')):continue
        coords=[obj.matrix_world@v.co for v in obj.data.vertices];lo=min(v.y for v in coords)*1000;hi=max(v.y for v in coords)*1000
        if hi<start or lo>end:continue
        for i in range(count):
            y=start+(end-start)*i/max(1,count-1)
            ps=[(y-.6,zlow),(y+.6,zlow),(y+.6+slant,zhigh),(y-.6+slant,zhigh)]
            for side in [-1,1]:
                a,b=sorted([side*(halfx-.65),side*(halfx+1)])
                cut_profile(S(s.w),obj,'Incised_slide_groove',ps,a,b)
        cleanup_native(obj)


def refined_legacy(api,ident):
    old={k:getattr(legacy,k) for k in ['Shape','grip_texture','serrations','screws','note']}
    legacy.Shape=RefinedLegacyShape;legacy.grip_texture=fine_grip_texture;legacy.serrations=incised_serrations
    legacy.screws=lambda s,positions,width,mat='steel_dark',r=2.2:screws(S(s.w),positions,width,r,mat)
    legacy.note=lambda w,ident,extra='':finish(w,legacy.PROPORTIONS[ident]+' '+extra+' Refined exterior radii, crowned surfaces, incised fasteners and fine material detail replace oversized raised toy details.')
    try:
        return {'PipePistol':legacy.build_pipe,'ScrapRevolver':legacy.build_scrap,'DesertEagle':legacy.build_desert_eagle}[ident](api)
    finally:
        for k,v in old.items():setattr(legacy,k,v)


# Replaces the early three-model preview entry point once the whole lane is authored.
def build_all(api,only=None):
    from item_studio_m1911_integrity import CleanStudyWeapon
    api.weapon=lambda ident,label,category:CleanStudyWeapon(api,ident,label,category)
    install_materials(api)
    builders={'Glock17':lambda:build_glock(api),'Glock19':lambda:build_glock(api,True),'BerettaM9':lambda:build_beretta(api),'FNFiveSeven':lambda:build_fiveseven(api)}
    builders.update({i:(lambda ident=i:build_revolver(api,ident)) for i in ('SmithWesson686','ColtPython','RugerSuperRedhawk','SnubNoseRevolver')})
    builders.update({i:(lambda ident=i:refined_legacy(api,ident)) for i in ('PipePistol','ScrapRevolver','DesertEagle')})
    return [builders[i]() for i in ROSTER if i in builders and (only is None or i in only)]
