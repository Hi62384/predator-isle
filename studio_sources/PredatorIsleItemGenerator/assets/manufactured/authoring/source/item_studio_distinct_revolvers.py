"""Isolated review corrections to frame/underlug/satin finish of revolver batch."""
from math import pi,sin,cos,sqrt,exp
from lane_handguns_realism import *
from handgun_uv_finish import finish


def sculpted_grip(s,kind):
    # Anatomical external grip envelope built as oval cross-sections, not a side plaque.
    stages=[(-86,48,12,23),(-82,48,16,26),(-68,46,17,27),(-52,43,17.2,26),(-35,37,16.6,27),(-18,24,16.2,30),(-3,24,15.8,24),(10,28,13.6,14),(22,32,10,5)]
    if kind=='wood':stages=[(-87,47,14,28),(-83,47,16,29),(-64,44,16,27),(-43,38,15,25),(-25,29,15,25),(-9,23,15,26),(7,25,13,20),(22,31,10,8)]
    if kind=='ruger':stages=[(-96,50,12,22),(-91,50,17,25),(-73,46,18,26),(-54,42,18,27),(-35,37,17,28),(-18,26,17,28),(-3,27,16,22),(12,32,12,12),(24,35,8,5)]
    if kind=='round':stages=[(-51,37,10,11),(-47,39,14,16),(-35,35,15,17),(-20,31,14.5,16),(-5,30,14,14),(10,33,12,10),(23,37,8,5)]
    sides=40;stations=[]
    for i,(a,b) in enumerate(zip(stages,stages[1:])):
        for j in range(4):
            t=j/4;vals=[]
            for k in range(4):
                prev=stages[max(0,i-1)][k];nex=stages[min(len(stages)-1,i+2)][k]
                m0=(b[k]-prev)*.5;m1=(nex-a[k])*.5
                v=(2*t**3-3*t*t+1)*a[k]+(t**3-2*t*t+t)*m0+(-2*t**3+3*t*t)*b[k]+(t**3-t*t)*m1
                vals.append(max(min(a[k],b[k]),min(max(a[k],b[k]),v)))
            stations.append(vals)
    stations.append(stages[-1]);vs=[]
    for z,cy,rx,ry in stations:
        for j in range(sides):
            a=2*pi*j/sides;x=rx*cos(a);y=cy+ry*sin(a)
            if kind not in ('wood','round'):
                y+=max(0,-sin(a))**8*sum(3.4*exp(-((z-zc)/4.5)**2)for zc in (-28,-47,-65))
            vs.append((x,y,z))
    fs=[tuple(reversed(range(sides)))]
    for j in range(len(stations)-1):
        for i in range(sides):k=j*sides+i;n=j*sides+(i+1)%sides;fs.append((k,n,n+sides,k+sides))
    fs.append(tuple(range((len(stations)-1)*sides,len(stations)*sides)))
    main='walnut' if kind in ('wood','round')else 'grip_rubber'
    obj=s.mesh('Sculpted_oval_grip_body',vs,fs,main,smooth=True)
    patch='grip_checkered' if kind=='ruger'else 'walnut_checkered'if kind in ('wood','round')else 'grip_checkered'
    obj.data.materials.append(s.w.api.materials[patch])
    for face in obj.data.polygons:
        c=face.center
        if abs(face.normal.x)>.72 and -.076<c.z<-.020:face.material_index=1
    return obj

def rounded_window(y0,y1,z0,z1,r=3):
    out=[]
    for cy,cz,start in [(y1-r,z1-r,0),(y0+r,z1-r,90),(y0+r,z0+r,180),(y1-r,z0+r,270)]:
        for i in range(6):
            a=(start+i*90/5)*pi/180;out.append((cy+r*cos(a),cz+r*sin(a)))
    return out

def visual_muzzle(s,y,z,r=7.4,ri=4.3,mat='blued',surface=None):
    # Closed shallow display recess only: the old solid shroud cap occluded its dark backing.
    if surface is not None:
        import bpy
        bpy.ops.mesh.primitive_cylinder_add(vertices=64, radius=ri*.001, depth=.006,
            location=(0,(y+2.4)*.001,z*.001),rotation=(pi/2,0,0))
        cutter=bpy.context.object
        mod=surface.modifiers.new('Closed exterior cap recess','BOOLEAN')
        mod.operation='DIFFERENCE';mod.solver='EXACT';mod.object=cutter
        bpy.context.view_layer.objects.active=surface
        bpy.ops.object.modifier_apply(modifier=mod.name)
        bpy.data.objects.remove(cutter,do_unlink=True)

    s.tube('Recessed_exterior_muzzle_rim',(0,y,z),(0,y+4.5,z),r,ri,mat,v=64)
    s.cyl('Matte_shallow_muzzle_well',(0,y+4.1,z),(0,y+4.4,z),ri*.99,'cavity_shadow',v=48)

def curved_recoil_shield(s,rear,z,r,mat):
    # Closed external cast/forged surface behind the separate cylinder; no internal mechanism.
    stations=[(rear+.8,r*.98),(rear+2.0,r*1.02),(rear+4.0,r*.98),(rear+7,r*.84),(rear+11,r*.65)]
    vs=[];n=48
    for y,rr in stations:
        for i in range(n):a=2*pi*i/n;vs.append((rr*cos(a),y,z+rr*sin(a)))
    fs=[tuple(reversed(range(n)))]
    for j in range(len(stations)-1):
        for i in range(n):k=j*n+i;v=j*n+(i+1)%n;fs.append((k,v,v+n,k+n))
    fs.append(tuple(range((len(stations)-1)*n,len(stations)*n)))
    return s.mesh('Rounded_rear_recoil_shield',vs,fs,mat,smooth=True)

def reference_cylinder(s,front,rear,z,r,mat,n=6):
    seg=96;rows=25;vs=[]
    for j in range(rows):
        u=j/(rows-1);y=front+(rear-front)*u
        longitudinal=sin(pi*min(1,max(0,(u-.06)/.88)))**.50 if .06<u<.94 else 0
        rim=.45*(1-min(1,min(u,1-u)/.035))
        for i in range(seg):
            a=2*pi*i/seg;d=(a+pi/6+pi/n)%(2*pi/n)-pi/n;t=d/(pi/(n*1.95))
            flute=.5*(1+cos(pi*t)) if abs(t)<1 else 0
            rr=r-rim-2.35*longitudinal*flute
            vs.append((rr*cos(a),y,z+rr*sin(a)))
    fs=[tuple(reversed(range(seg)))]
    for j in range(rows-1):
        for i in range(seg):k=j*seg+i;v=j*seg+(i+1)%seg;fs.append((k,v,v+seg,k+seg))
    fs.append(tuple(range((rows-1)*seg,rows*seg)))
    obj=s.mesh('Continuous_rounded_fluted_cylinder',vs,fs,mat,'cylinder',smooth=True)
    for f in obj.data.polygons:f.use_smooth=len(f.vertices)==4
    # Closed shallow face recesses are visual shading details only.
    for i in range(n):
        a=2*pi*i/n+pi/6;x=.61*r*cos(a);zz=z+.61*r*sin(a)
        s.tube('Exterior_drum_face_rim_'+str(i),(x,front-.1,zz),(x,front+.5,zz),3.9,3.25,mat,'cylinder',v=24)
        s.cyl('Exterior_drum_face_shadow_'+str(i),(x,front+.4,zz),(x,front+.55,zz),3.2,'cavity_shadow','cylinder',v=24)
    s.pivot('cylinder',(0,(front+rear)/2,z),'Y','rotation')

def prepare_satin(api):
    if 'satin_stainless' in api.materials:return
    m=api.materials['stainless'].copy();m.name='REALISM_satin_stainless';bs=m.node_tree.nodes.get('Principled BSDF')
    for link in list(m.node_tree.links):
        if link.to_node==bs and link.to_socket==bs.inputs['Roughness']:m.node_tree.links.remove(link)
    bs.inputs['Roughness'].default_value=.28;m.roughness=.28
    api.materials['satin_stainless']=m

def build_revolver(api,ident='SmithWesson686'):
    o={
      'SmithWesson686':('Smith & Wesson Model 686',-178,'stainless',20.5,43,58,'rubber'),
      'ColtPython':('Colt Python',-178,'blued_polished',20,43,57,'wood'),
      'RugerSuperRedhawk':('Ruger Super Redhawk',-270,'stainless',23,46,64,'ruger'),
      'SnubNoseRevolver':('Snub-Nose Revolver',-115,'blued',18,39,53,'round')
    }[ident]
    label,front,mat,r,bz,top,grip=o
    prepare_satin(api)
    if 'cavity_shadow' not in api.materials:
        m=api.materials['black_oxide'].copy();m.name='Matte_visual_cavity';bs=m.node_tree.nodes.get('Principled BSDF')
        for l in list(m.node_tree.links):
            if l.to_node==bs:m.node_tree.links.remove(l)
        bs.inputs['Base Color'].default_value=(.003,.003,.003,1);bs.inputs['Metallic'].default_value=0;bs.inputs['Roughness'].default_value=.95;api.materials['cavity_shadow']=m
    if mat=='stainless':mat='satin_stainless'
    cz=bz-12;cf=-72 if grip=='ruger' else -68;cr=-22
    w=api.weapon(ident,label,'Revolver');s=S(w)
    # Continuous outer forged frame with actual cylinder window cut out.
    p=[(cf-14,top-1),(-19,top+1),(-12,top),(0,top-12),(11,top-23),(23,27),(34,23),(23,9),(15,2),(1,-4),(-10,-8),(-22,-3),(-40,0),(cf-11,-2),(cf-11,6),(cf-12,16),(cf-15,25),(cf-15,46)]
    if grip=='wood':p=[(cf-15,top),(cr+5,top+1),(-6,top),(5,top-14),(16,29),(31,24),(25,12),(10,1),(-9,-5),(-25,-4),(-44,-1),(cf-12,-1),(cf-12,9),(cf-17,24),(cf-17,46)]
    elif grip=='ruger':p=[(cf-20,top),(cr+4,top+1),(-8,top-1),(4,top-16),(14,31),(32,26),(28,10),(10,-1),(-9,-6),(-23,-2),(cf-10,-2),(cf-10,10),(cf-19,22)]
    elif grip=='round':p=[(cf-10,top-1),(cr+4,top),(-10,top-2),(0,top-13),(10,28),(24,24),(22,12),(10,3),(-7,-3),(-20,-2),(cf-9,0),(cf-9,15)]
    ob=s.profile('Continuous_forged_frame',bounded_curve(p,4),20.5 if grip!='ruger' else 25,mat,bevel=.65)
    window=rounded_window(cf-.8,cr+1,cz-r-1,cz+r+1,2.5)
    cut_profile(s,ob,'Cylinder_window',window,-20,20);subtle_bevel(ob,.13,2)
    out=[(-58,3),(-62,-10),(-58,-27),(-46,-36),(-30,-39),(-17,-34),(-10,-24),(-10,1)]
    inn=[(-54,-5),(-57,-11),(-53,-25),(-44,-31),(-31,-34),(-21,-29),(-15,-21),(-15,-8)]
    if grip=='round':
        out=[(y,z*.78) for y,z in out];inn=[(y,z*.78) for y,z in inn]
    g=ring(s,'Integral_oval_guard',out,inn,9,mat);union_frame_guard(s,ob,g)
    for p in ob.data.polygons:
        if abs(p.normal.x)>.999:p.use_smooth=False
    sculpted_grip(s,grip)
    if grip=='round':screws(s,[(35,-31)],14.7,1.7,mat)
    elif grip=='wood':
        screws(s,[(41,-52)],15.4,2.0,mat)
        for side in (-1,1):s.cyl('Plain_inset_grip_medallion_'+str(side),(side*14.7,23,-14),(side*15.1,23,-14),3.8,'brass',v=32)
    else:screws(s,[(43,-52)],17.3,2.0,mat)
    curved_recoil_shield(s,cr,cz,r,mat)
    # Extruded exterior barrel shrouds have smooth-continuous transitions, not stacked boxes.
    rear=cf-8
    if grip=='ruger':
        barrel_surface=s.cyl('Round_heavy_barrel',(0,front,bz),(0,-101,bz),11.4,mat,v=64)
        sec=[(15*cos(a*pi/180),bz+15*sin(a*pi/180)) for a in range(0,360,6)]
        slide_shell(s,'Extended_reinforced_frame',-115,cf+4,sec,mat,part='fixed')
        s.cyl('Short_exterior_lower_shroud',(0,-130,bz-10),(0,cf,bz-10),7,mat,v=40)
    elif grip=='round':
        barrel_surface=s.cyl('Short_round_barrel',(0,front,bz),(0,rear,bz),8.9,mat,v=48)
        s.profile('Partial_underlug',catmull([(front+16,bz-13),(rear+3,bz-13),(rear+3,bz-4),(front+13,bz-4)],3),12,mat,bevel=.2)
    else:
        # Rounded full underlug and sides, integral to the one fixed shroud.
        sec=[(10.4*cos(a*pi/180),bz+10.4*sin(a*pi/180)) for a in range(-40,221,5)]
        sec +=[(-7,bz-8),(-7,bz-12)]
        sec +=[(7*cos(a*pi/180),bz-12+7*sin(a*pi/180)) for a in range(180,361,6)]
        sec +=[(7,bz-8)]
        shroud=slide_shell(s,'Continuous_full_underlug_shroud',front,rear,sec,mat,part='fixed')
        barrel_surface=shroud
        for face in shroud.data.polygons:face.use_smooth=abs(face.normal.y)<.9
        if grip=='wood':
            s.profile('Ventilated_rib',[(front+2,top),(rear,top),(rear,top+3),(front+2,top+3)],10,mat,bevel=.18)
            for j,y in enumerate([front+7,front+(rear-front)/3,front+2*(rear-front)/3,rear-5]):s.box('Rib_bridge'+str(j),(0,y,top-1.8),(9,4.2,4.3),mat,bevel=.2)
        else:s.profile('Solid_barrel_rib',[(front+1,bz+8),(rear,bz+8),(rear,top),(front+1,top)],10,mat,bevel=.22)
    visual_muzzle(s,front-.35,bz,9 if grip=='round' else 10.4,4.2,mat,surface=barrel_surface)
    reference_cylinder(s,cf,cr,cz,r,mat,5 if grip=='round' else 6)
    s.profile('Crane_arm',[(cf-3,cz-r+2),(cr,cz-r+2),(cr,cz-r+7),(cf+4,cz-r+7),(cf+4,cz-6),(cf-3,cz-6)],7.5,mat,'crane',x=-6,bevel=.22)
    s.pivot('crane',(-6,cr,cz-r+2),'Y','rotation')
    # Cosmetic sideplate is close-flush and follows the recoil-shield outline.
    plate=[(-18,36),(3,37),(16,30),(20,22),(13,12),(-9,10),(-17,14)]
    s.profile('Flush_sideplate',catmull(plate,3),.35,mat,x=10.30 if grip!='ruger' else 12.55,bevel=.06)
    screws(s,[(-11,30),(14,24),(0,13)],10.55 if grip!='ruger' else 12.85,1.65,mat)
    s.profile('Cylinder_release',catmull([(-13,36),(-1,37),(3,32),(-1,27),(-12,28)],3),2.2,'blued_matte',x=-11.5 if grip!='ruger' else -14,bevel=.18)
    if grip=='round':
        shoe=[(-28,-2),(-24.2,-2.7),(-26,-7.8),(-25.5,-12.8),(-22,-17.1),(-21,-18.6),(-24,-18.8),(-28.2,-15.7),(-30,-11.4),(-30.2,-7)]
        s.profile('Compact_curved_trigger_shoe',catmull(shoe,3),6,mat,'trigger',bevel=.12);s.pivot('trigger',(0,-27,-2),'X','rotation')
    else:trigger(s,-28,-4,mat,7)
    h=[(21,34),(28,35),(31,43),(36,48),(43,51),(43,54),(36,56),(27,48),(24,42)]
    hammer_profile=[(5+(y-21)*.75,28+(z-34)*.75) for y,z in h] if grip=='round' else [(y-16,z-9) for y,z in h]
    s.profile('Exposed_hammer_spur',catmull(hammer_profile,3),6.5,mat,'hammer',bevel=.15);s.pivot('hammer',(0,18,36),'X','rotation')
    if grip in ('ruger','round'):
        s.profile('Integral_front_sight_pedestal',[(front+4,bz+7),(front+24,bz+7),(front+20,top+1),(front+8,top+1)],8,mat,bevel=.18)
    if grip=='round':
        s.profile('Low_fixed_front_blade',[(front+6,top+.5),(front+20,top+.5),(front+17,top+2),(front+8,top+2)],2.4,'blued_matte',bevel=.06)
        for side in (-1,1):s.box('Integral_rear_notch_shoulder_'+str(side),(side*2,-16,top+.35),(1.6,5,1.2),mat,bevel=.08)
    else:sights(s,front+12,-16,top-.5,'fixed',False)
    if grip!='round':s.box('Front_red_inlay',(0,front+14.7,top+3.4),(2.8,.2,1.8),'sight_red',bevel=.05)
    import bmesh
    bm=bmesh.new();bm.from_mesh(ob.data)
    bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>3],quad_method='BEAUTY',ngon_method='BEAUTY')
    bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=1e-7)
    bmesh.ops.dissolve_degenerate(bm,dist=1e-7,edges=list(bm.edges))
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(ob.data);bm.free();ob.data.update()
    record=finish(w,'Item Studio revised exterior silhouette '+label+' fixed iron-sight configuration. Continuous forged frame, scalloped drum, crowned grips and family-specific barrel silhouette. Primary family reference https://assets.contentstack.io/v3/assets/bltb61dcb3c40854cd9/blt4a7d2ae60ea1f425/63b41bb5ce24c111bb1092fe/164224_Spec_050914.pdf ; remaining family proportions are visual approximations, not manufacturer measurements.')



    # Weighted normals inherited before boolean union can oppose small new bevel faces.
    # Repair only those source corner normals; never reverse indices or disable culling.
    corrected=0
    from mathutils import Vector
    for component in w.collection.objects:
        if component.type!='MESH':continue
        mesh=component.data;mesh.calc_loop_triangles()
        normals=[v.vector.copy() for v in mesh.corner_normals]
        for tri in mesh.loop_triangles:
            avg=sum((normals[i] for i in tri.loops),Vector())
            if avg.length and tri.normal.dot(avg.normalized())<-.05:
                for i in tri.loops:normals[i]=tri.normal.copy()
                corrected+=1
        mesh.normals_split_custom_set(normals)
    record['source_boolean_corner_normal_corrections']=corrected
    print('SOURCE_CORNER_NORMAL_CORRECTIONS',corrected,flush=True)
    return record

def install_reference_wood(api):
    # CC0 photo surface; separate checkering normal retained on the actual grip panel.
    import bpy
    from pathlib import Path
    photo=Path(__file__).resolve().parents[3]/'materials/photographic'
    for key in ('walnut','walnut_checkered'):
        material=api.materials[key];bs=material.node_tree.nodes.get('Principled BSDF')
        for link in list(material.node_tree.links):
            if link.to_node==bs and link.to_socket in (bs.inputs['Base Color'],bs.inputs['Roughness']):material.node_tree.links.remove(link)
        color=material.node_tree.nodes.new('ShaderNodeTexImage');color.image=bpy.data.images.load(str(photo/'fine_grained_wood_col_1k.png'),check_existing=True);color.image.pack()
        material.node_tree.links.new(color.outputs['Color'],bs.inputs['Base Color'])
        bs.inputs['Roughness'].default_value=.36;bs.inputs['Coat Weight'].default_value=.12;bs.inputs['Coat Roughness'].default_value=.28
        if key=='walnut':
            for node in material.node_tree.nodes:
                if node.type=='NORMAL_MAP':node.inputs['Strength'].default_value=.12

def build_all(api,only=None):
    install_materials(api)
    install_reference_wood(api)
    ids=('ColtPython','RugerSuperRedhawk','SnubNoseRevolver')
    return [build_revolver(api,i) for i in ids if only is None or i in only]
