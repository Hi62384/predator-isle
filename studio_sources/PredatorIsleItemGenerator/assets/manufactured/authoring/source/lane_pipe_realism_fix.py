"""Replaces rejected toy-like improvised pistol exterior with grounded art-only shell.
Fictional sealed visual prop; contains no functional mechanism or build instructions.
"""
from math import sin,cos,pi
from pathlib import Path
from lane_m1911_realism import S,catmull
from lane_handguns_realism import loft_profile,ring,trigger,screws
from handgun_uv_finish import finish


def material(api):
    import bpy
    import numpy as np
    from PIL import Image
    root=Path(__file__).resolve().parent/'textures_handguns';root.mkdir(exist_ok=True)
    N=1024;y,x=np.mgrid[:N,:N];rng=np.random.default_rng(883)
    field=(np.sin(x*.011)*np.sin(y*.017)+np.sin(x*.039+y*.021)*.45+np.sin(x*.12-y*.06)*.15)
    wear=np.clip((field-.35)*.5,0,.4);noise=rng.normal(0,.007,(N,N))
    rgb=np.stack([.10+noise+wear*.11,.105+noise+wear*.045,.107+noise+wear*.015],2)
    # Albedo authored in display space, subdued oxidized steel rather than orange paint.
    albedo=np.clip(rgb,0,1);rough=np.clip(.48+wear*.5+noise*2,.35,.78)
    ap=root/'improvised_steel_color.png';rp=root/'improvised_steel_roughness.png'
    Image.fromarray((albedo*255).astype('uint8')).save(ap);Image.fromarray((rough*255).astype('uint8')).save(rp)
    m=bpy.data.materials.new('REALISM_improvised_steel');m.use_nodes=True;m.diffuse_color=(.1,.105,.107,1);bs=m.node_tree.nodes.get('Principled BSDF');bs.inputs['Metallic'].default_value=.8;bs.inputs['Roughness'].default_value=.58
    for p,slot in [(ap,'Base Color'),(rp,'Roughness')]:
        node=m.node_tree.nodes.new('ShaderNodeTexImage');node.image=bpy.data.images.load(str(p),check_existing=True);node.image.pack()
        if slot=='Roughness':node.image.colorspace_settings.name='Non-Color'
        m.node_tree.links.new(node.outputs['Color'],bs.inputs[slot])
    api.materials['improvised_steel']=m
    c=bpy.data.materials.new('REALISM_faded_binding');c.use_nodes=True;c.diffuse_color=(.058,.06,.045,1);b=c.node_tree.nodes.get('Principled BSDF');b.inputs['Base Color'].default_value=c.diffuse_color;b.inputs['Roughness'].default_value=.88;b.inputs['Specular IOR Level'].default_value=.12;api.materials['faded_binding']=c


def rough_tube(s):
    n=64;vs=[]
    ys=[-166,-164,-157,-135,-106,-78,-52,-45]
    for j,y in enumerate(ys):
        for i in range(n):
            a=2*pi*i/n;r=10.5+.10*sin(a*7+j*.5)+.07*sin(a*13-j*.7)
            vs.append((r*cos(a),y,35+r*sin(a)))
    fs=[]
    for j in range(len(ys)-1):
        for i in range(n):fs.append((j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i))
    fs.extend([tuple(reversed(range(n))),tuple((len(ys)-1)*n+i for i in range(n))])
    return s.mesh('Weathered_pipe_outer_skin',vs,fs,'improvised_steel',smooth=True)


def build_all(api,only=None):
    if only is not None and 'PipePistol' not in only:return []
    material(api);w=api.weapon('PipePistol','Pipe Pistol','Improvised Pistol');s=S(w)
    rough_tube(s)
    # Shallow capped front recess avoids any functional continuous interior.
    s.tube('Dented_front_lip',(0,-167,35),(0,-164,35),10.7,4.6,'improvised_steel',v=48)
    s.cyl('Capped_front_shadow',(0,-164.2,35),(0,-163.8,35),4.58,'black_oxide',v=32)
    s.cyl('Rear_sleeve_outer',(0,-49,35),(0,22,35),12.5,'improvised_steel',v=56)
    s.cyl('Rear_cap',(0,20.5,35),(0,24.5,35),12.8,'blued_matte',v=48)
    # Narrow irregular scavenged sheet skin beneath sleeve, not a massive science-fiction receiver.
    p=[(-51,32),(15,34),(28,27),(27,15),(17,8),(0,5),(-23,13),(-50,18)]
    loft_profile(s,'Compact_salvaged_skin',p,23,'improvised_steel',bevel=.16)
    s.profile('Offset_repair_sheet',[(-42,28),(8,30),(21,23),(19,15),(-3,11),(-40,18)],1.2,'improvised_steel',x=-12,bevel=.10)
    # Imperfect wood grip follows one slim tang; no decorative cut lines laid on top.
    gp=[(0,12),(19,11),(27,-5),(45,-58),(40,-69),(17,-69),(8,-54),(-1,-25),(-5,-7)]
    loft_profile(s,'Salvaged_wood_grip',gp,25,'walnut',bevel=.32)
    s.profile('Exposed_backstrap',[(18,11),(22,10),(49,-58),(45,-69),(40,-69),(43,-59)],14,'improvised_steel',bevel=.14)
    screws(s,[(9,-4),(31,-55)],12.8,2.1,'improvised_steel')
    screws(s,[(-31,23),(13,22)],12.7,1.8,'improvised_steel')
    ring(s,'Bent_flat_guard',[(-44,13),(-47,-6),(-43,-18),(-32,-24),(-19,-23),(-9,-12),(-6,2),(-12,12)],[(-40,8),(-42,-6),(-39,-14),(-31,-20),(-21,-19),(-14,-10),(-12,1),(-16,8)],7,'improvised_steel')
    trigger(s,-24,10,'improvised_steel',5)
    # External moving hammer is cosmetic silhouette only.
    s.profile('Crude_external_hammer',[(21,29),(27,30),(30,40),(38,46),(37,49),(31,48),(25,42)],5.4,'improvised_steel','hammer',bevel=.22)
    s.pivot('hammer',(0,25,32),'X','rotation')
    s.profile('Fixed_front_sight_tab',[(-156,44),(-149,44),(-150,50),(-153,50)],2.5,'improvised_steel',bevel=.10)
    for side in [-1,1]:s.box('Rear_sight_notch'+str(side),(side*3.7,12,49),(4.6,4.5,4.0),'improvised_steel',bevel=.12)
    # Restrained small weld irregularity. No giant orange bead patterns.
    for i in range(12):
        y=-40+i*4.4
        s.cyl('Small_old_weld_bead'+str(i),(-12.5,y,19),(-12.9,y,19.2),.48,'improvised_steel',v=12)
    return [finish(w,'Fictional improvised visual prop with a compact worn-steel silhouette, slim salvaged wood grip and restrained patina. Sealed decorative meshes only, no functioning mechanism or fabrication detail.')]
