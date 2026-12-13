"""Predator Isle shotguns — exterior-only, original game-art geometry.
Metres; -Y forward; X right; Z up. No internal mechanisms or manufacturing data.
Public manufacturer references describe silhouette/finish only; see REFERENCES.
"""
import math

REFERENCES = {
    'Remington870': 'https://www.remarms.com/firearm-history/model-870-history',
    'Mossberg500': 'https://resources.mossberg.com/hubfs/press_releases/Mossberg-Adds-New-500-Pump-Action-Shotgun-Models-PR-1-22-19.pdf',
    'DoubleBarrelShotgun': 'https://stoegerindustries.com/shotguns/coach-gun-shotguns',
    'BenelliM4': 'https://www.benelliusa.com/shotguns/m4-tactical-semi-auto-shotguns',
}


def _loft(w, name, stations, mat='steel', part='fixed', sides=32, exponent=2.5, steps=2):
    """Rounded exterior sections: (y, half-width, z-center, half-height).
    Section subdivisions support curved silhouette, not mechanical precision.
    """
    sections=[]
    for a,b in zip(stations,stations[1:]):
        for j in range(steps):
            t=j/steps
            sections.append(tuple(a[k]*(1-t)+b[k]*t for k in range(4)))
    sections.append(stations[-1])
    vertices=[]
    for y,rx,zc,rz in sections:
        for j in range(sides):
            th=2*math.pi*j/sides
            c,s=math.cos(th),math.sin(th)
            vertices.append((rx*math.copysign(abs(c)**(2/exponent),c),y,
                             zc+rz*math.copysign(abs(s)**(2/exponent),s)))
    faces=[tuple(reversed(range(sides)))]
    for i in range(len(sections)-1):
        for j in range(sides):
            k=i*sides+j; n=i*sides+(j+1)%sides
            faces.append((k,n,n+sides,k+sides))
    faces.append(tuple(range((len(sections)-1)*sides,len(sections)*sides)))
    return w.mesh(name,vertices,faces,mat=mat,part=part,smooth=True)


def _screw(w, name, x, y, z, radius=.0033, mat='steel_light', part='fixed'):
    # Visible exterior screw-head and a recessed-looking dark slot.
    side=1 if x>0 else -1
    w.cylinder(name,(x-side*.0007,y,z),(x+side*.0008,y,z),radius,mat=mat,vertices=24,part=part)
    w.box(name+'_slot',(x+side*.00092,y,z),(.0003,radius*1.25,.0007),mat='steel_dark',bevel=.0001,part=part)


def _guard(w, y=.025, z=-.016, width=.017, mat='blued', part='fixed'):
    yz=[(y-.043,z+.014),(y-.045,z-.011),(y-.038,z-.027),(y-.026,z-.034),
        (y+.008,z-.035),(y+.026,z-.028),(y+.035,z-.012),(y+.033,z+.014)]
    # The closed oval is a real empty trigger opening, not a solid black insert.
    points=[(0,yy,zz) for yy,zz in yz]
    w.line('trigger_guard_oval',points,.0036,mat=mat,part=part,closed=True)
    for yy in (y-.041,y+.032):
        w.box('guard_mount',(0,yy,z+.013),(width,.013,.009),mat=mat,bevel=.002,part=part)


def _trigger(w,name='trigger',y=.025,z=-.005,x=0):
    pts=[(x,y,z),(x,y-.002,z-.010),(x,y-.008,z-.022),(x,y-.014,z-.027)]
    w.line(name,pts,.0024,mat='steel_light',part=name)
    w.pivot(name,(x,y,z),axis='X',motion='rotation')


def _stock(w,mat='wood',variant='field',start=.07,end=.435):
    # Rounded cross sections progressively grow from the palm-sized wrist into a cheek comb.
    if variant=='synthetic':
        st=[(start,.018,.044,.027),(.103,.019,.022,.035),(.137,.018,-.001,.036),
            (.172,.020,-.012,.042),(.209,.022,-.008,.048),(.267,.024,-.014,.055),
            (.345,.026,-.022,.062),(end-.013,.027,-.031,.068),(end,.026,-.031,.068)]
    else:
        st=[(start,.018,.044,.028),(.105,.018,.025,.032),(.140,.017,.000,.034),
            (.174,.019,-.013,.043),(.208,.022,-.009,.052),(.267,.024,-.015,.058),
            (.345,.026,-.022,.063),(end-.012,.027,-.030,.069),(end,.026,-.031,.068)]
    _loft(w,'rounded_wrist_and_combed_buttstock',st,mat,sides=40,steps=3)
    _loft(w,'butt_spacer',[(end-.003,.026,-.031,.068),(end+.002,.0268,-.031,.069)],'steel_dark',sides=40,steps=1)
    _loft(w,'rounded_recoil_pad',[(end+.002,.0268,-.031,.069),(end+.011,.0275,-.031,.070),
                                (end+.020,.026,-.031,.068)],'rubber',sides=40,steps=2)
    # Subtle rear pad grooves and two visible pad fasteners.
    for j in range(8):
        z=-.083+j*.015
        w.line('recoil_pad_grip_%02d'%j,[(-.020,end+.018,z),(0,end+.020,z+.001),(.020,end+.018,z)],.00075,mat='steel_dark')
    for z in (-.073,.012):
        w.cylinder('pad_fastener',(0,end+.020,z),(0,end+.021,z),.003,mat='steel_dark',vertices=20)
    w.cylinder('rear_sling_stud',(0,.355,-.085),(0,.355,-.094),.003,mat='steel',vertices=20)
    w.line('rear_sling_loop',[(-.008,.355,-.094),(-.008,.355,-.104),(.008,.355,-.104),(.008,.355,-.094)],.0015,mat='steel',closed=True)
    # Profiled grip panels emphasize wrist ergonomics, rather than a box grip.
    for sign in (-1,1):
        w.profile('wrist_checkering_panel',[(.109,.018),(.137,.008),(.167,-.015),(.158,-.041),(.132,-.027),(.111,-.003)],
                  .001,x=sign*.0175,mat='wood_dark' if mat=='wood' else 'rubber',bevel=.001)
        for j in range(11):
            y=.115+j*.0036
            z=.010-j*.0038
            w.line('grip_checkering_A',[(sign*.0183,y,z),(sign*.0188,y+.014,z-.016)],.00035,
                   mat=mat)
            w.line('grip_checkering_B',[(sign*.0184,y,z-.010),(sign*.0189,y+.014,z+.002)],.00035,
                   mat=mat)


def _pump_foreend(w,kind='870'):
    if kind=='870':
        stations=[(-.355,.022,.017,.022),(-.345,.027,.017,.026),(-.325,.029,.017,.027),
                  (-.285,.030,.017,.027),(-.225,.030,.017,.027),(-.175,.027,.017,.025),(-.161,.022,.019,.022)]
        _loft(w,'walnut_pump_foreend',stations,'wood',part='pump',sides=40,steps=3)
        for s in (-1,1):
            w.profile('pump_inset_checkering', [(-.328,.025),(-.303,.036),(-.200,.032),(-.178,.018),(-.202,.000),(-.307,-.001)],
                      .0012,x=s*.029,mat='wood_dark',bevel=.001,part='pump')
            for i in range(21):
                y=-.310+i*.005
                w.line('pump_crosshatch_A',[(s*.0298,y,.001),(s*.0305,y+.018,.026)],.00038,mat='wood',part='pump')
                w.line('pump_crosshatch_B',[(s*.0298,y,.027),(s*.0305,y+.018,.002)],.00038,mat='wood',part='pump')
    else:
        stations=[(-.363,.022,.017,.020),(-.352,.027,.017,.025),(-.334,.028,.017,.027),
                  (-.205,.028,.017,.027),(-.187,.026,.017,.025),(-.180,.022,.017,.021)]
        _loft(w,'ribbed_polymer_pump_core',stations,'rubber',part='pump',sides=40,steps=2)
        for i in range(12):
            y=-.340+i*.012
            _loft(w,'moulded_pump_rib_%02d'%i,[(y-.0025,.0278,.017,.026),(y-.001,.030,.017,.028),
                                               (y+.003,.030,.017,.028),(y+.0045,.0278,.017,.026)],
                  'polymer',part='pump',sides=32,steps=1)
        for s in (-1,1):
            w.line('pump_side_mould_seam',[(s*.028,-.350,.017),(s*.030,-.265,.017),(s*.028,-.185,.017)],.00065,mat='polymer',part='pump')
    for s in (-1,1):
        w.box('external_action_bar',(s*.015,-.142,.023),(.005,.100,.007),mat='steel_dark',bevel=.001,part='pump')
    w.pivot('pump',(0,-.260,.017),axis='Y',motion='translation')



def _recessed_receiver(w, name, outline, opening, width, mat='steel_dark', depth=.006, bevel=.002):
    """Closed external shell with a shallow cosmetic ejection recess, no internal geometry.
    Matching boundary loops avoid a raised-plaque port and retain clean manifold topology.
    """
    assert len(outline)==len(opening)
    n=len(outline); half=width/2
    vertices=[(-half,y,z) for y,z in outline]+[(half,y,z) for y,z in outline]
    vertices += [(half,y,z) for y,z in opening]+[(half-depth,y,z) for y,z in opening]
    faces=[tuple(reversed(range(n)))]
    for i in range(n):
        j=(i+1)%n
        faces += [(i,j,n+j,n+i),(n+i,n+j,2*n+j,2*n+i),
                  (2*n+i,2*n+j,3*n+j,3*n+i)]
    faces.append(tuple(range(3*n,4*n)))
    return w.mesh(name,vertices,faces,mat=mat,bevel=bevel,smooth=True)


def _pump_receiver(w,kind='870'):
    if kind=='870':
        outline=[(-.128,.015),(-.128,.061),(-.124,.074),(-.115,.080),(.044,.080),(.063,.074),(.076,.058),(.079,.025),(.073,.008),(-.107,.008),(-.121,.011)]
        mat='blued'; width=.041
    else:
        outline=[(-.129,.013),(-.129,.062),(-.124,.076),(-.112,.083),(.036,.083),(.061,.076),(.080,.056),(.085,.025),(.078,.005),(-.105,.005),(-.122,.008)]
        mat='steel_dark'; width=.043
    opening=[(-.108,.035),(-.108,.057),(-.105,.065),(-.100,.069),(-.028,.069),(-.021,.064),(-.017,.057),(-.018,.039),(-.025,.033),(-.100,.033),(-.106,.034)]
    _recessed_receiver(w,'rounded_receiver_with_recessed_port',outline,opening,width,mat=mat,depth=.006,bevel=.0017)
    w.profile('ejection_port_dark_back',opening,.0003,x=width/2-.0058,mat='rubber',bevel=0)
    w.profile('recessed_visible_bolt',[(-.100,.039),(-.100,.062),(-.033,.063),(-.024,.056),(-.028,.037)],
              .0012,x=width/2-.0048,mat='steel_light',bevel=.0007,part='bolt')
    w.line('bolt_side_crease',[(width/2-.0041,-.096,.049),(width/2-.0041,-.030,.049)],.00035,mat='steel_dark',part='bolt')
    w.pivot('bolt',(0,-.050,.048),axis='Y',motion='translation')
    w.box('bottom_loading_port',(0,-.053,.004),(.026,.082,.002),mat='rubber',bevel=.005)
    w.profile('loading_gate_external_flap',[(-.088,.002),(-.018,.002),(-.019,-.004),(-.078,-.007)],.020,mat='steel_light',bevel=.001,part='loading_gate')
    w.pivot('loading_gate',(0,-.016,.000),axis='X',motion='rotation')
    _guard(w,y=.028,z=-.010,mat=mat)
    _trigger(w,y=.024,z=.001)
    for s in (-1,1):
        for y,z in ((.049,.024),(-.003,.017)):
            _screw(w,'receiver_pin',s*(width/2+.0003),y,z,.0028,'steel')
    if kind=='870':
        w.cylinder('crossbolt_safety',(-.014,.057,-.006),(.016,.057,-.006),.0037,mat='steel',vertices=24)
        w.cylinder('safety_red_surface_cue',(.016,.057,-.006),(.0167,.057,-.006),.0022,mat='sight_red',vertices=20)
        w.profile('action_release_tab',[(.046,.002),(.045,-.013),(.031,-.016),(.027,-.010)],.004,x=-.015,mat='steel',bevel=.001)
    else:
        w.box('top_tang_safety_base',(0,.054,.080),(.017,.030,.003),mat='steel',bevel=.002)
        w.box('top_tang_safety_slider',(0,.057,.084),(.012,.017,.006),mat='polymer',bevel=.0015)
        for i in range(4):
            w.box('safety_thumb_serration',(0,.052+i*.003,.087),(.011,.0008,.001),mat='steel_light',bevel=.0002)
        w.sphere('safety_red_dot',(0,.040,.083),(.0018,.0018,.0005),mat='sight_red')
        w.profile('rear_action_release',[(.063,.007),(.065,-.010),(.052,-.017),(.041,-.013),(.044,-.006)],.004,x=-.018,mat='steel',bevel=.001)


def _barrel(w,front,back=-.120,z=.064,r=.0126,mat='blued',part='fixed',rib=False,bead=True):
    w.tube('hollow_barrel',(0,back,z),(0,front,z),r,.0092,mat=mat,vertices=48,part=part)
    w.cylinder('barrel_breech_shoulder',(0,back+.008,z),(0,back-.060,z),r*1.12,mat=mat,vertices=48,part=part,radius2=r)
    w.tube('visible_muzzle_rim',(0,front+.004,z),(0,front-.001,z),r*1.015,.0092,mat='steel_light' if mat=='rust' else mat,vertices=48,part=part)
    if rib:
        w.box('ventilated_top_rib',(0,(front+back)/2,z+r+.006),(.007,abs(front-back),.003),mat=mat,bevel=.0006,part=part)
        n=max(4,int(abs(front-back)/.065))
        for i in range(n):
            y=back-.020-i*(abs(front-back)-.04)/(n-1)
            w.box('rib_bridge',(0,y,z+r+.002),(.006,.018,.008),mat=mat,bevel=.0007,part=part)
        bead_z=z+r+.010
    elif bead:
        w.box('front_bead_pedestal',(0,front+.021,z+r+.001),(.008,.012,.004),mat=mat,bevel=.001,part=part)
        bead_z=z+r+.004
    if bead:
        w.sphere('front_bead_iron_sight',(0,front+.020,bead_z),(.0022,.0022,.0022),mat='brass',part=part)


def _pump_gun(api,kind):
    is870=kind=='870'
    w=api.weapon('Remington870' if is870 else 'Mossberg500','Remington 870' if is870 else 'Mossberg 500','Shotgun')
    _stock(w,'wood' if is870 else 'polymer','field' if is870 else 'synthetic')
    _pump_receiver(w,kind)
    _pump_foreend(w,kind)
    front=-.812 if is870 else -.592
    _barrel(w,front,rib=is870,mat='blued' if is870 else 'steel_dark')
    w.cylinder('magazine_tube',(0,-.120,.024),(0,-.465,.024),.011,mat='blued' if is870 else 'steel_dark',vertices=40)
    w.cylinder('magazine_end_cap',(0,-.463,.024),(0,-.477,.024),.014,mat='steel_dark',vertices=40)
    for i in range(12):
        a=i*math.tau/12
        w.line('magazine_cap_knurl',[(.0143*math.cos(a),-.464,.024+.0143*math.sin(a)),(.0143*math.cos(a),-.476,.024+.0143*math.sin(a))],.00045,mat='steel')
    w.profile('barrel_retaining_lug',[(-.470,.054),(-.466,.040),(-.466,.024),(-.448,.024),(-.449,.053)],.016,mat='steel_dark',bevel=.001)
    w.cylinder('front_sling_stud',(0,-.473,.012),(0,-.473,.002),.0028,mat='steel',vertices=20)
    notes=('Walnut field-style furniture, full-length ventilated rib and brass bead; separate pump, visual bolt, loading gate and trigger.' if is870 else
           'Black synthetic fixed stock and ribbed fore-end; compact plain barrel, bead sight and characteristic top tang safety; separate pump, visual bolt, loading gate and trigger.')
    return w.finish(notes=notes+(' Overall length approximately 1.27 m.' if is870 else ' Overall length approximately 1.05 m.')+' Exterior-only game prop; original approximate silhouette, not a mechanically complete model.')


def _double(api,short=False):
    aid='SawedOffDoubleBarrel' if short else 'DoubleBarrelShotgun'
    w=api.weapon(aid,'Sawed-off Double Barrel' if short else 'Double-barrel Shotgun','Shotgun')
    if short:
        _loft(w,'curved_birds_head_wood_grip',[(.015,.020,.028,.026),(.046,.021,.016,.030),(.075,.020,-.003,.033),
                                             (.105,.023,-.029,.034),(.134,.025,-.051,.031),(.154,.022,-.052,.025),(.161,.015,-.046,.017)],
              'wood_dark',sides=40,steps=3)
        _loft(w,'worn_grip_end_cap',[(.152,.022,-.053,.027),(.159,.020,-.051,.025),(.164,.013,-.046,.017)],'steel_dark',sides=32,steps=2)
    else:
        # A distinct English-style wrist with the classic sloping cheek comb.
        _loft(w,'english_walnut_stock',[(.020,.021,.034,.025),(.064,.019,.025,.025),(.102,.017,.004,.028),
                                      (.143,.018,-.010,.031),(.183,.022,-.012,.046),(.242,.025,-.017,.054),
                                      (.331,.027,-.025,.064),(.396,.026,-.033,.068)],'wood',sides=40,steps=3)
        _loft(w,'dark_butt_plate',[(.393,.026,-.033,.068),(.403,.0265,-.033,.069),(.409,.025,-.033,.067)],'rubber',sides=40,steps=2)
        for j in range(7):
            z=-.083+j*.017
            w.line('butt_plate_grip',[(-.021,.408,z),(.021,.408,z)],.0008,mat='steel_dark')
    w.profile('rounded_break_action_body',[(-.096,.011),(-.103,.044),(-.091,.064),(-.022,.067),(.020,.056),(.037,.029),(.029,.007),(-.048,-.003)],.049,
              mat='steel_dark',bevel=.004)
    # Decorative exterior lock plates, hinge circles and screws distinguish the side-by-side action.
    for s in (-1,1):
        w.profile('scalloped_lock_plate',[(-.083,.018),(-.086,.044),(-.066,.055),(-.014,.052),(.017,.036),(.019,.017),(-.035,.008)],.0015,
                  x=s*.025,mat='steel',bevel=.001)
        _screw(w,'hinge_circle',s*.026,-.083,.018,.007,'steel_light')
        for y,z in ((-.041,.030),(.004,.030)):
            _screw(w,'lock_plate_pin',s*.0263,y,z,.0025,'steel_light')
        # Engraved-looking restrained arcs are external decorative, not mechanism diagrams.
        for j in range(3):
            pts=[]
            for k in range(12):
                a=k*math.pi/11
                pts.append((s*.0262,-.049+j*.009+.014*math.cos(a),.033+.011*math.sin(a)))
            w.line('lock_plate_scroll',pts,.00038,mat='steel_light')
    front=-.345 if short else -.685
    for s in (-1,1):
        x=s*.0125
        w.tube('left_barrel' if s<0 else 'right_barrel',(x,-.097,.054),(x,front,.054),.0126,.0094,mat='blued',vertices=48,part='barrel_assembly')
        w.cylinder('breech_outer_shoulder',(x,-.090,.054),(x,-.160,.054),.0143,mat='blued',vertices=40,part='barrel_assembly',radius2=.0126)
        w.tube('muzzle_ring',(x,front+.004,.054),(x,front-.001,.054),.0127,.0094,mat='steel_light' if short else 'blued',vertices=48,part='barrel_assembly')
    w.profile('barrel_rear_monobloc',[(-.100,.020),(-.100,.069),(-.157,.069),(-.165,.021)],.048,mat='blued',bevel=.002,part='barrel_assembly')
    w.box('solid_sighting_rib',(0,(front-.100)/2,.064),(.008,abs(front+.100),.007),mat='blued',bevel=.001,part='barrel_assembly')
    w.line('rib_sightline',[(0,-.107,.068),(0,front+.016,.068)],.0005,mat='steel',part='barrel_assembly')
    w.sphere('brass_front_bead',(0,front+.018,.069),(.002,.002,.002),mat='brass',part='barrel_assembly')
    fend=-.277 if short else -.329
    _loft(w,'splinter_walnut_forearm',[(fend,.013,.025,.014),(fend+.018,.023,.025,.019),
                                      (-.210,.025,.024,.020),(-.154,.026,.021,.018),(-.115,.023,.021,.015)],
          'wood_dark' if short else 'wood',part='barrel_assembly',sides=40,steps=3)
    w.profile('forearm_iron_tip',[(fend-.002,.018),(fend+.010,.040),(fend+.022,.039),(fend+.011,.009)],.023,mat='steel_dark',bevel=.002,part='barrel_assembly')
    w.box('forearm_release_escutcheon',(0,-.190,.002),(.013,.036,.003),mat='steel',bevel=.004,part='barrel_assembly')
    w.line('forearm_release_tab',[(0,-.180,.001),(0,-.194,-.002),(0,-.201,.000)],.0014,mat='steel_light',part='barrel_assembly')
    w.pivot('barrel_assembly',(0,-.083,.018),axis='X',motion='rotation')
    # Short thumb lever on top of the tang; no oversized bolt-like handle.
    w.cylinder('top_lever_spindle',(0,-.001,.055),(0,-.001,.075),.004,mat='steel',vertices=24,part='top_lever')
    w.line('top_lever_arm',[(0,-.001,.073),(-.007,.011,.075),(-.016,.032,.073)],.0033,mat='steel',part='top_lever')
    w.sphere('top_lever_thumb_pad',(-.016,.035,.073),(.007,.011,.0028),mat='steel_dark',part='top_lever')
    w.pivot('top_lever',(0,-.001,.065),axis='Z',motion='rotation')
    w.box('tang_safety',(0,.043,.055),(.010,.015,.004),mat='steel_dark',bevel=.002)
    for j in range(4):
        w.box('tang_safety_ridge',(0,.038+j*.003,.0575),(.010,.001,.001),mat='steel',bevel=.0002)
    _guard(w,y=-.007,z=-.008,mat='blued')
    _trigger(w,'trigger_front',y=-.017,z=.001,x=.004)
    _trigger(w,'trigger_rear',y=.004,z=.001,x=-.004)
    # Smooth worn wrist finish: no freestanding checkering wires around tapered wood.
    return w.finish(notes=('Compact fictional game variant of a traditional side-by-side with shaped birds-head grip and exposed twin muzzle rims. ' if short else
                           'Traditional walnut side-by-side with rounded English wrist, splinter forearm, double triggers and top lever. ')+
                          ('Approximate overall length 0.51 m. ' if short else 'Approximate overall length 1.10 m. ')+
                          'Single joined barrel/forearm assembly pivots at exterior hinge; no internals. Fixed brass bead; no optional attachments.')


def _scrap(api):
    w=api.weapon('ScrapShotgun','Scrap Shotgun','Shotgun')
    # Intentionally asymmetric, visibly scavenged fictional prop — not a buildable design.
    _loft(w,'rough_shaped_reclaimed_stock',[(.035,.022,.026,.025),(.074,.021,.007,.030),(.106,.020,-.016,.034),
                                          (.151,.022,-.028,.041),(.206,.026,-.021,.054),(.275,.028,-.026,.064),(.332,.026,-.035,.066)],
          'wood_dark',sides=28,steps=2)
    w.profile('splintered_left_stock_patch',[(.155,.009),(.204,.029),(.315,.022),(.328,-.074),(.278,-.087),(.215,-.060),(.170,-.055)],.003,x=-.027,
              mat='wood',bevel=.0015)
    _loft(w,'rubber_salvage_buttpad',[(.330,.027,-.035,.066),(.341,.028,-.035,.066),(.347,.026,-.035,.063)],'rubber',sides=28,steps=2)
    w.profile('asymmetric_welded_receiver',[(-.105,.005),(-.108,.052),(-.080,.067),(.004,.062),(.041,.035),(.038,.002),(-.028,-.009)],.048,mat='rust',bevel=.0028)
    for s in (-1,1):
        w.profile('salvaged_receiver_side_plate',[(-.088,.008),(-.093,.050),(-.063,.057),(.020,.037),(.025,.008),(-.016,-.002)],.003,x=s*.025,
                  mat='steel_dark',bevel=.001)
        for y,z in ((-.070,.039),(.008,.018),(-.056,.011)):
            _screw(w,'mismatched_fastener',s*.027,y,z,.004 if y<0 else .003,'steel_light')
    _barrel(w,-.570,back=-.096,z=.050,r=.014,mat='rust',part='barrel_assembly')
    w.tube('scavenged_barrel_outer_sleeve',(0,-.108,.050),(0,-.218,.050),.020,.0142,mat='steel_dark',vertices=36,part='barrel_assembly')
    w.tube('irregular_mid_sleeve',(0,-.335,.050),(0,-.393,.050),.017,.0141,mat='steel',vertices=32,part='barrel_assembly')
    # Nonfunctional metal patch surfaces; visibly handmade weld trails are appearance only.
    for yy,rr in ((-.115,.0208),(-.208,.0205),(-.340,.0178),(-.388,.0177)):
        pts=[]
        for i in range(28):
            a=i*math.tau/28
            wobble=.0007*math.sin(i*2.1)
            pts.append(((rr+wobble)*math.cos(a),yy+.0013*math.sin(i*1.6),.050+(rr+wobble)*math.sin(a)))
        w.line('uneven_visible_weld_bead',pts,.00125,mat='steel_light',part='barrel_assembly',closed=True)
    _loft(w,'rough_wood_forearm', [(-.327,.018,.020,.016),(-.310,.023,.018,.019),(-.219,.025,.019,.020),(-.172,.021,.021,.017)],
          'wood_dark',part='barrel_assembly',sides=28,steps=2)
    for y in (-.292,-.229):
        _loft(w,'forearm_repair_band',[(y-.006,.025,.024,.024),(y+.006,.025,.024,.024)],'steel',part='barrel_assembly',sides=28,steps=1)
        w.box('band_overlap_tab',(.025,y,.022),(.003,.018,.014),mat='rust',bevel=.001,part='barrel_assembly')
        _screw(w,'band_rivet',.027,y,.023,.003,'steel_light',part='barrel_assembly')
    w.pivot('barrel_assembly',(0,-.084,.015),axis='X',motion='rotation')
    for s in (-1,1):
        w.cylinder('visible_hinge_pin',(s*.024,-.084,.015),(s*.029,-.084,.015),.007,mat='steel_light',vertices=24)
    # A visible external hammer silhouette, with no underlying mechanism.
    w.profile('external_hammer',[(-.006,.052),(.010,.047),(.027,.065),(.027,.090),(.018,.096),(.012,.081),(-.002,.074)],.010,
              mat='steel',bevel=.001,part='hammer')
    w.box('hammer_thumb_tab',(0,.022,.091),(.020,.014,.005),mat='steel_dark',bevel=.002,part='hammer')
    w.pivot('hammer',(0,.007,.056),axis='X',motion='rotation')
    w.profile('break_latch_visual_tab',[(-.025,.042),(-.013,.044),(.006,.066),(-.001,.072),(-.013,.060)],.006,x=.029,mat='steel_light',bevel=.001,part='latch')
    w.pivot('latch',(.029,-.020,.043),axis='X',motion='rotation')
    _guard(w,y=.002,z=-.017,mat='steel')
    _trigger(w,y=.001,z=-.005)
    # Cloth-bound wrist and isolated scuffs give rough survival art without detailed assembly.
    for j in range(7):
        y=.104+j*.008
        _loft(w,'frayed_wrist_binding',[(y-.003,.0225,-.014,.037),(y+.003,.0225,-.014,.037)],'cloth',sides=28,steps=1)
    for s in (-1,1):
        for j in range(8):
            y=.191+j*.014
            z=-.018-.019*math.sin(j*.9)
            w.line('wood_wear_scratch',[(s*.028,y,z),(s*.029,y+.021,z+.003)],.0005,mat='wood')
    w.profile('rear_fixed_iron_notch',[(-.079,.064),(-.079,.082),(-.066,.080),(-.064,.066)],.006,x=-.008,mat='steel_dark',bevel=.001)
    w.profile('rear_fixed_iron_notch',[(-.079,.064),(-.079,.082),(-.066,.080),(-.064,.066)],.006,x=.008,mat='steel_dark',bevel=.001)
    return w.finish(notes='Approximate overall length 0.92 m. Fictional rough survival prop: irregular weld appearance, mismatched plates, reclaimed wood, cloth wrist binding, external visual hammer and break-action barrel pivot. Deliberately nonfunctional exterior-only geometry; no construction or manufacturing blueprint.')


def _benelli(api):
    w=api.weapon('BenelliM4','Benelli M4','Shotgun')
    # Fixed factory-style shoulder stock and steep pistol grip, no optional optic/accessories.
    _loft(w,'fixed_tactical_buttstock',[(.078,.021,.047,.023),(.111,.022,.035,.028),(.157,.024,.027,.034),
                                       (.230,.026,.014,.047),(.321,.028,-.006,.063),(.402,.027,-.022,.071)],
          'polymer',sides=40,steps=3)
    _loft(w,'rubber_shoulder_pad',[(.400,.027,-.022,.071),(.412,.029,-.022,.072),(.422,.027,-.022,.070)],'rubber',sides=40,steps=2)
    w.profile('pistol_grip_profile',[(.051,.033),(.087,.026),(.112,-.053),(.105,-.101),(.079,-.110),(.062,-.096),(.054,-.048),(.036,-.002)],.036,
              mat='polymer',bevel=.007)
    for s in (-1,1):
        w.profile('rubber_grip_inset',[(.060,-.005),(.080,-.007),(.101,-.060),(.097,-.092),(.080,-.097),(.068,-.075)],.0018,x=s*.018,
                  mat='rubber',bevel=.003)
        for j in range(9):
            z=-.020-j*.0075; y=.067+j*.0026
            w.line('grip_horizontal_texture',[(s*.0193,y,z),(s*.0193,y+.020,z-.003)],.00065,mat='polymer')
    outline=[(-.148,.013),(-.150,.059),(-.145,.076),(-.134,.084),(.043,.084),(.065,.077),(.078,.062),(.084,.037),(.062,.007),(-.126,.007),(-.141,.009)]
    opening=[(-.122,.036),(-.122,.057),(-.120,.067),(-.113,.071),(-.033,.071),(-.023,.065),(-.018,.057),(-.019,.040),(-.026,.033),(-.112,.033),(-.119,.034)]
    _recessed_receiver(w,'long_anodized_receiver_with_port',outline,opening,.044,mat='steel_dark',depth=.0065,bevel=.0018)
    w.profile('ejection_recess_dark_back',opening,.0003,x=.0158,mat='rubber',bevel=0)
    w.profile('recessed_visual_bolt_carrier',[(-.114,.039),(-.114,.064),(-.035,.065),(-.025,.056),(-.029,.037)],.0016,x=.017,mat='steel_light',bevel=.0007,part='bolt')
    w.cylinder('charging_handle_stem',(.021,-.057,.047),(.044,-.057,.047),.0038,mat='steel',vertices=24,part='bolt')
    w.cylinder('charging_handle_grip',(.040,-.057,.047),(.053,-.057,.047),.006,mat='steel_dark',vertices=32,part='bolt')
    for j in range(4):
        x=.042+j*.0026
        w.tube('charging_handle_grip_ring',(x,-.057,.047),(x+.0008,-.057,.047),.0064,.0049,mat='steel',vertices=24,part='bolt')
    w.pivot('bolt',(0,-.058,.050),axis='Y',motion='translation')
    w.cylinder('bolt_release_button',(.022,-.105,.020),(.028,-.105,.020),.0058,mat='steel',vertices=28)
    _guard(w,y=.017,z=-.011,mat='polymer')
    _trigger(w,y=.012,z=.000)
    w.box('under_receiver_loading_recess',(0,-.067,.006),(.027,.095,.002),mat='rubber',bevel=.005)
    w.box('loading_gate',(0,-.066,.003),(.020,.074,.002),mat='steel_light',bevel=.003,part='loading_gate')
    w.pivot('loading_gate',(0,-.025,.003),axis='X',motion='rotation')
    w.cylinder('crossbolt_safety',(-.016,.046,-.004),(.019,.046,-.004),.004,mat='steel',vertices=24)
    w.cylinder('safety_red_surface_mark',(.019,.046,-.004),(.0197,.046,-.004),.0024,mat='sight_red',vertices=20)
    for s in (-1,1):
        for y,z in ((.051,.024),(-.003,.016)):
            _screw(w,'receiver_pin',s*.0225,y,z,.003,'steel')
    # Wide split polymer forearm: fixed on a semiauto rather than a pump part.
    _loft(w,'split_polymer_forearm', [(-.391,.021,.027,.025),(-.375,.027,.027,.031),(-.341,.029,.027,.033),
                                   (-.242,.029,.027,.033),(-.175,.025,.030,.032),(-.155,.022,.032,.030)],
          'polymer',sides=40,steps=3)
    for s in (-1,1):
        w.line('forearm_split_seam',[(s*.027,-.374,.029),(s*.0296,-.281,.029),(s*.025,-.167,.031)],.0008,mat='rubber')
        for j in range(10):
            y=-.365+j*.018
            w.profile('forearm_moulded_grip_ridge',[(y,.012),(y-.005,.018),(y-.003,.044),(y+.003,.048),(y+.004,.020)],.0023,
                      x=s*.0285,mat='rubber',bevel=.0008)
    _barrel(w,-.614,back=-.145,z=.070,r=.0127,mat='steel_dark',bead=False)
    # Replace bead visual emphasis with the M4's fixed front post and protective ears.
    w.cylinder('magazine_tube',(0,-.150,.022),(0,-.568,.022),.011,mat='steel_dark',vertices=40)
    w.cylinder('magazine_cap',(0,-.566,.022),(0,-.582,.022),.014,mat='steel',vertices=40)
    w.profile('front_barrel_mount',[(-.582,.069),(-.582,.017),(-.564,.013),(-.551,.070)],.020,mat='steel_dark',bevel=.002)
    w.box('front_sight_ramp',(0,-.574,.087),(.018,.041,.012),mat='steel_dark',bevel=.002)
    w.profile('front_sight_post',[(-.583,.091),(-.578,.108),(-.572,.108),(-.568,.091)],.003,mat='steel',bevel=.0005)
    for s in (-1,1):
        w.profile('front_sight_protective_ear',[(-.590,.088),(-.585,.108),(-.573,.116),(-.562,.108),(-.557,.088)],.003,
                  x=s*.010,mat='steel_dark',bevel=.001)
    w.sphere('front_post_white_dot',(0,-.571,.106),(.001,.0006,.0015),mat='sight_white')
    # Factory receiver rail is integral fixed configuration; empty, with no optical attachments.
    w.box('factory_sight_rail_base',(0,-.037,.090),(.021,.128,.006),mat='steel_dark',bevel=.001)
    for i in range(11):
        y=-.095+i*.0105
        w.profile('factory_rail_cross_slot_tooth',[(y-.003,.091),(y-.003,.097),(y+.003,.097),(y+.003,.091)],.026,mat='steel_dark',bevel=.0005)
    w.box('ghost_ring_sight_base',(0,.054,.089),(.027,.034,.009),mat='steel_dark',bevel=.002)
    w.tube('rear_ghost_ring',(0,.056,.107),(0,.060,.107),.0075,.0047,mat='steel',vertices=40)
    for s in (-1,1):
        w.profile('ghost_ring_protective_wing',[(.040,.089),(.044,.111),(.055,.119),(.069,.108),(.071,.089)],.003,x=s*.014,mat='steel_dark',bevel=.001)
    w.cylinder('ghost_ring_adjustment',(-.018,.056,.098),(.018,.056,.098),.003,mat='steel',vertices=24)
    w.line('stock_sling_slot',[(-.022,.340,-.050),(-.022,.365,-.052)],.003,mat='rubber')
    for i in range(8):
        z=-.079+i*.016
        w.line('butt_pad_groove',[(-.022,.420,z),(.022,.420,z)],.0008,mat='steel_dark')
    return w.finish(notes='Approximate overall length 1.04 m. Fixed black pistol-grip stock, broad split polymer forearm, tubular magazine, factory empty receiver rail and protected ghost-ring iron sights. Separate visual bolt/charging handle, trigger and loading gate. Approximate original exterior game-art geometry, no functional internals or optional attachments.')


def build_all(api, only=None):
    # Priority assets first; optional filter allows isolated, guarded QA builds.
    makers=[('ScrapShotgun',lambda: _scrap(api)),('DoubleBarrelShotgun',lambda: _double(api)),
            ('Remington870',lambda: _pump_gun(api,'870')),('Mossberg500',lambda: _pump_gun(api,'500')),
            ('SawedOffDoubleBarrel',lambda: _double(api,True)),('BenelliM4',lambda: _benelli(api))]
    allowed=set(only) if only is not None else None
    return [make() for aid,make in makers if allowed is None or aid in allowed]
