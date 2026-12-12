"""Isolated fixed Desert Eagle exterior contour candidate. No functional internals."""
from lane_handguns import *
from item_studio_m1911_integrity import CleanStudyWeapon
class DesertSurfaceWeapon(CleanStudyWeapon):
    def finish(self,notes=''):
        record=super().finish(notes)
        for obj in self.collection.objects:
            if obj.type!='MESH':continue
            normals=[n.vector.copy() for n in obj.data.corner_normals]
            for face in obj.data.polygons:
                if max(abs(face.normal.x),abs(face.normal.y),abs(face.normal.z))>.995:
                    for loop in face.loop_indices:normals[loop]=face.normal.copy()
            obj.data.normals_split_custom_set(normals)
            uv=obj.data.uv_layers.active
            for face in obj.data.polygons:
                if 'stipple' not in obj.data.materials[face.material_index].name.lower():continue
                for li in face.loop_indices:
                    v=obj.matrix_world@obj.data.vertices[obj.data.loops[li].vertex_index].co
                    uv.data[li].uv=(-v.y/.05,v.z/.05)
        return record

def build_desert_eagle(api):
    ident='DesertEagle'; w=api.weapon(ident,'Desert Eagle','Pistol'); s=Shape(w)
    # Massive angular silhouette with a fixed front barrel shell and separate short rear slide.
    fp=[(-214,44.2),(-64,44.2),(-52,43),(30,43),(39,36),(48,32),(45,26),(30,22),(28,9),(54,-65),(49,-79),(7,-80),(-5,-69),(-15,-26),(-17,2),(-67,6),(-81,29),(-130,35),(-214,36.5)]
    s.profile('Heavy_frame',rounded(fp,2),32,'blued_matte',bevel=.45)
    fixedsection=[(-16,44),(16,44),(16,62),(11,78),(7,82),(-7,82),(-11,78),(-16,62)]
    extrude_section(s,'Fixed_polygonal_barrel_shell',-221,-69,fixedsection,'blued_matte','fixed',.35)
    # Narrow raised dorsal flat belongs to the one fixed shell, no accessory rail set.
    s.profile('Fixed_barrel_dorsal_flat',[(-211,81),(-78,81),(-78,84),(-211,84)],9,'steel',bevel=.5)
    for side in (-1,1):
        s.profile('Barrel_side_flat_%d'%side,[(-207,50),(-84,50),(-83,60),(-208,60)],.4,'blued_matte',x=side*16.1,bevel=.15)
    rearsection=[(-17,41),(17,41),(17,62),(13,75),(8,81),(-8,81),(-13,75),(-17,62)]
    extrude_section(s,'Short_slide_rear',-36,34,rearsection,'blued_matte','slide',.35)
    # Angular ejection opening between front block and rear slide, with a large bright exterior hood.
    for side in (-1,1):
        s.profile('Slide_forward_rail_%d'%side,[(-214,44),(-35,44),(-35,61),(-49,59),(-77,57),(-214,57)],3,'blued_matte',x=side*15.5,bevel=.25,part='slide')
    s.box('Slide_lower_port_bridge',(0,-54,49.5),(29,40,13),'steel',.5,'slide')
    s.profile('Visible_large_chamber_hood',[(-67,55),(-37,55),(-37,76),(-65,76)],23,'steel_dark',bevel=.9)
    serrations(s,5,29,45,70,17.2,count=10,slant=5,mat='steel_dark')
    from item_studio_revolver_reference import visual_muzzle
    from lane_m1911_realism import S
    shroud=next(o for o in w.collection.objects if 'Fixed_polygonal_barrel_shell' in o.name)
    visual_muzzle(S(w),-221.6,63,10.2,6.6,'blued_matte',surface=shroud)
    # Front face trim gives the octagonal shroud a visible chamfered muzzle boundary.
    s.tube('Muzzle_trim_ring',(0,-222.1,63),(0,-220.6,63),11.4,10.1,'blued_matte',40)
    gp=[(-3,17),(23,20),(29,11),(47,-62),(41,-71),(10,-71),(2,-62),(-9,-24),(-10,-4)]
    for side in (-1,1):
        s.profile('Wraparound_grip_panel_%d'%side,rounded(gp,2),4,'rubber',x=side*17.1,bevel=1.3)
        s.profile('Grip_panel_border_%d'%side,rounded([(1,9),(19,12),(23,6),(41,-59),(36,-64),(14,-65),(8,-57),(-3,-23),(-5,-5)],1),.6,'polymer',x=side*19.2,bevel=.5)
    # Fine grip surface belongs to the moulded panel, not hundreds of raised cubes.
    for side in (-1,1):
        s.profile('Inset_stipple_skin_'+str(side),rounded([(1,9),(19,12),(23,6),(41,-59),(36,-64),(14,-65),(8,-57),(-3,-23),(-5,-5)],2),.25,'grip_stipple',x=side*19.45,bevel=.05)
    screws(s,[(14,-7),(28,-54)],20,r=2.7)
    # Heavy square/oval guard with a large true opening.
    guard(s,'Oversize_triggerguard',[(-74,14),(-75,-19),(-60,-39),(-24,-41),(-9,-26),(-12,15)],[(-64,5),(-65,-16),(-56,-30),(-28,-32),(-19,-22),(-21,5)],16,'steel',smooth=1)
    for obj in w.collection.objects:
        if obj.type=='MESH' and 'Oversize_triggerguard' in obj.name:
            for v in obj.data.vertices:
                v.co.y=-.040+(v.co.y+.040)*.85
                if v.co.z<0:v.co.z*=.65
    semiauto_trigger(s,y=-30,z=14,width=9)
    external_hammer(s,35,59,'ring','steel_dark')
    s.profile('Slide_stop_lever',[(-31,36),(7,37),(13,32),(9,27),(-30,30)],3.3,'steel_dark',x=-18.5,bevel=.6)
    s.cyl('Takedown_pivot',(18,-63,31),(20,-63,31),5.2,'steel_dark',28)
    s.profile('Takedown_lever',[(-66,33),(-58,34),(-52,25),(-57,21),(-64,25)],3,'steel',x=19.5,bevel=.6)
    for side in (-1,1):
        s.profile('Slide_safety_%d'%side,[(16,70),(31,71),(34,66),(24,61),(16,64)],3,'steel_dark',x=side*18.5,bevel=.6,part='slide')
    s.cyl('Magazine_button',(-19,-7,8),(-21,-7,8),4,'steel_dark',28)
    sights(s,-205,24,84,'fixed',rear_part='slide',rear_z=81)
    s.profile('Magazine_body',[(3,-3),(27,1),(45,-74),(10,-76)],24,'steel_dark',bevel=.7,part='magazine')
    s.profile('Magazine_floorplate',[(2,-75),(51,-74),(52,-81),(7,-83)],36,'polymer',bevel=.9,part='magazine')
    s.pivot('slide',(0,0,61),'Y','translation'); s.pivot('magazine',(0,26,-75),'Z','translation')
    for obj in w.collection.objects:
        if obj.type!='MESH':continue
        for face in obj.data.polygons:
            if abs(face.normal.x)>.995:face.use_smooth=False
    return note(w,ident,'Fixed 6-inch-class visual silhouette. Short rear slide separated from fixed polygonal barrel shell; oversized grip and guard; no optional components.')

def build_all(api,only=None):
    if only is not None and 'DesertEagle' not in only:return []
    from item_studio_glock_reference import install_materials
    install_materials(api)
    cavity=api.materials['black_oxide'].copy();cavity.name='DesertEagle_matte_visual_cavity';bs=cavity.node_tree.nodes.get('Principled BSDF')
    for link in list(cavity.node_tree.links):
        if link.to_node==bs:cavity.node_tree.links.remove(link)
    bs.inputs['Base Color'].default_value=(.003,.003,.003,1);bs.inputs['Metallic'].default_value=0;bs.inputs['Roughness'].default_value=.95;api.materials['cavity_shadow']=cavity
    api.weapon=lambda ident,label,category:DesertSurfaceWeapon(api,ident,label,category)
    return [build_desert_eagle(api)]
