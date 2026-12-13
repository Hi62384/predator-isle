"""Grounded fictional scrap revolver exterior, visual prop only."""
from lane_m1911_realism import S,cut_profile,catmull
from lane_handguns_realism import loft_profile,ring,trigger,screws,cylinder_shell,muzzle
from handgun_uv_finish import finish
from lane_pipe_realism_fix import material


def build_all(api,only=None):
    if only is not None and 'ScrapRevolver' not in only:return []
    material(api);w=api.weapon('ScrapRevolver','Scrap Revolver','Improvised Revolver');s=S(w);mat='improvised_steel'
    frame=[(-75,55),(-12,55),(12,53),(26,43),(30,28),(23,13),(13,4),(-5,2),(-74,4)]
    ob=loft_profile(s,'Worn_salvaged_frame_skin',frame,24,mat,bevel=.18)
    cut_profile(s,ob,'Decorative_drum_window',[(-68,9),(-20,9),(-20,51),(-68,51)],-17,17)
    for p in ob.data.polygons:
        if abs(p.normal.x)>.999:p.use_smooth=False
    # A capped exterior sleeve with uneven plating, no functioning chambers/barrel.
    s.cyl('Worn_front_sleeve',(0,-148,42),(0,-72,42),10.8,mat,v=48)
    muzzle(s,-149,42,10.9,4.4,mat)
    s.profile('Short_repair_underplate',[(-118,28),(-73,28),(-73,32),(-119,32)],13,mat,bevel=.16)
    cylinder_shell(s,-66,-22,30,20,mat,5,True)
    s.profile('Crane_visual', [(-70,9),(-23,9),(-23,14),(-63,14),(-63,26),(-70,26)],6,mat,'crane',x=-5,bevel=.16)
    s.pivot('crane',(-5,-23,10),'Y','rotation')
    gp=[(8,10),(26,10),(31,-4),(43,-48),(40,-63),(20,-66),(11,-56),(6,-36),(0,-13)]
    loft_profile(s,'Worn_wood_grip',gp,27,'walnut',bevel=.35)
    s.profile('Offset_patch_sheet',[(-13,42),(7,45),(22,33),(21,20),(9,10),(-9,12)],.9,mat,x=-12.5,bevel=.10)
    screws(s,[(-5,32),(14,24)],13.3,1.8,mat);screws(s,[(17,-9),(28,-53)],13.7,2.2,mat)
    ring(s,'Thin_bent_guard',[(-45,6),(-48,-9),(-42,-22),(-28,-26),(-14,-22),(-6,-11),(-4,2),(-9,7)],[(-40,1),(-42,-9),(-38,-17),(-28,-21),(-17,-17),(-12,-9),(-10,0),(-14,2)],7,mat)
    trigger(s,-22,7,mat,5.5)
    s.profile('External_hammer',[(20,34),(26,36),(29,45),(37,49),(36,52),(30,51),(24,44)],5.5,mat,'hammer',bevel=.18);s.pivot('hammer',(0,24,37),'X','rotation')
    s.profile('Fixed_front_tab',[(-139,51),(-132,51),(-134,58),(-136,58)],2.6,mat,bevel=.1)
    for side in [-1,1]:s.box('Rear_notch'+str(side),(side*3.7,2,58),(4.5,5,3.5),mat,bevel=.12)
    for j in range(8):s.cyl('Irregular_seam_bead'+str(j),(-12.8,-10+j*3,14),(-13.1,-10+j*3,14.2),.4,mat,v=12)
    return [finish(w,'Fictional scrap revolver art: restrained oxidized steel, irregular offset exterior patch and worn wood. Separate decorative drum/crane/hammer/trigger; no functional interiors or construction specification.')]
