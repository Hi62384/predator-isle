"""Isolated review corrections to frame/underlug/satin finish of revolver batch."""
from math import pi,sin,cos
from lane_handguns_realism import *
from handgun_uv_finish import finish


def prepare_satin(api):
    if 'satin_stainless' in api.materials:return
    m=api.materials['stainless'].copy();m.name='REALISM_satin_stainless';bs=m.node_tree.nodes.get('Principled BSDF')
    for link in list(m.node_tree.links):
        if link.to_node==bs and link.to_socket==bs.inputs['Roughness']:m.node_tree.links.remove(link)
    bs.inputs['Roughness'].default_value=.39;m.roughness=.39
    api.materials['satin_stainless']=m

def build_revolver(api,ident='SmithWesson686'):
    o={
      'SmithWesson686':('Smith & Wesson Model 686',-239,'stainless',20.5,43,58,'rubber'),
      'ColtPython':('Colt Python',-228,'blued_polished',20,43,61,'wood'),
      'RugerSuperRedhawk':('Ruger Super Redhawk',-270,'stainless',23,46,64,'ruger'),
      'SnubNoseRevolver':('Snub-Nose Revolver',-115,'blued',18,39,53,'round')
    }[ident]
    label,front,mat,r,bz,top,grip=o
    prepare_satin(api)
    if mat=='stainless':mat='satin_stainless'
    cz=bz-12;cf=-72 if grip=='ruger' else -68;cr=-22
    w=api.weapon(ident,label,'Revolver');s=S(w)
    # Continuous outer forged frame with actual cylinder window cut out.
    p=[(cf-9,top-2),(-11,top+1),(11,top-1),(22,top-6),(28,44),(35,28),(31,16),(23,6),(21,-4),(15,-10),(7,-7),(-2,-2),(-23,1),(cf-9,cz-r-6)]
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
        sec=[(10.5*cos(a*pi/24),bz+10.5*sin(a*pi/24)) for a in range(25)]
        sec += [(10.5*cos(pi+a*pi/24),bz-10+10.5*sin(pi+a*pi/24)) for a in range(25)]
        shroud=slide_shell(s,'Continuous_full_underlug_shroud',front,rear,sec,mat,part='fixed')
        for face in shroud.data.polygons:face.use_smooth=abs(face.normal.y)<.9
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
    if grip in ('ruger','round'):
        s.profile('Integral_front_sight_pedestal',[(front+4,bz+7),(front+24,bz+7),(front+20,top+1),(front+8,top+1)],8,mat,bevel=.18)
    sights(s,front+12,-4,top+1,'fixed',False)
    if grip!='round':s.box('Front_red_inlay',(0,front+14.7,top+3.4),(2.8,.2,1.8),'sight_red',bevel=.05)
    return finish(w,'Reference-led '+label+' fixed iron-sight configuration. Continuous forged frame, scalloped drum, crowned grips and family-specific barrel silhouette. Primary family reference https://assets.contentstack.io/v3/assets/bltb61dcb3c40854cd9/blt4a7d2ae60ea1f425/63b41bb5ce24c111bb1092fe/164224_Spec_050914.pdf ; remaining family proportions are visual approximations, not manufacturer measurements.')


def build_all(api,only=None):
    install_materials(api)
    ids=('SmithWesson686','ColtPython','RugerSuperRedhawk','SnubNoseRevolver')
    return [build_revolver(api,i) for i in ids if only is None or i in only]
