"""Isolated Benelli exterior furniture contour refinement; no mechanism design."""
import math
from item_studio_shotguns import _barrel, _finish, _guard, _loft, _recessed_receiver, _screw, _trigger
from item_studio_integrity_caps import _API

def build_benelli(api):
    w=api.weapon('BenelliM4','Benelli M4','Shotgun')
    # Fixed factory-style shoulder stock and steep pistol grip, no optional optic/accessories.
    _loft(w,'fixed_tactical_buttstock',[(.078,.021,.046,.024),(.119,.022,.031,.031),
        (.170,.024,.024,.035),(.230,.026,.013,.045),(.310,.027,-.002,.059),(.402,.027,-.015,.069)],
        'polymer',sides=40,steps=4,exponent=4.0)
    _loft(w,'rubber_shoulder_pad',[(.400,.027,-.015,.069),(.412,.029,-.015,.070),(.422,.027,-.015,.068)],'rubber',sides=40,steps=2,exponent=3.5)
    w.profile('pistol_grip_profile',[(.051,.033),(.087,.026),(.112,-.053),(.105,-.101),(.079,-.110),(.062,-.096),(.054,-.048),(.036,-.002)],.036,
              mat='polymer',bevel=.0035)
    for s in (-1,1):
        w.profile('rubber_grip_inset',[(.060,-.005),(.080,-.007),(.101,-.060),(.097,-.092),(.080,-.097),(.068,-.075)],.0018,x=s*.018,
                  mat='rubber',bevel=.003)
    outline=[(-.148,.013),(-.150,.059),(-.145,.076),(-.134,.084),(.043,.084),(.065,.077),(.078,.062),(.084,.037),(.062,.007),(-.126,.007),(-.141,.009)]
    opening=[(-.122,.036),(-.122,.057),(-.120,.067),(-.113,.071),(-.033,.071),(-.023,.065),(-.018,.057),(-.019,.040),(-.026,.033),(-.112,.033),(-.119,.034)]
    _recessed_receiver(w,'long_anodized_receiver_with_port',outline,opening,.044,mat='steel_dark',depth=.0065,bevel=.0018)
    w.profile('ejection_recess_dark_back',opening,.0003,x=.0158,mat='rubber',bevel=0)
    bolt=_loft(w,'curved_recessed_bolt_carrier',[(-.115,.0020,.051,.012),(-.111,.0033,.052,.014),(-.036,.0033,.052,.014),(-.026,.0020,.051,.011)],'steel',part='bolt',sides=28,steps=2,exponent=2.2)
    for v in bolt.data.vertices:v.co.x+=.0165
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
    fs=[]
    for i in range(101):
        t=i/100;y=-.391+t*.236
        end_taper=max(0,min(1,t/.055,(1-t)/.065))
        groove=(.5+.5*math.cos(t*math.tau*24))**10*.00035*end_taper
        fs.append((y,.021+.003*end_taper-groove,.033,.021+.002*end_taper-groove))
    _loft(w,'continuous_moulded_groove_forearm',fs,'polymer',sides=40,steps=1,exponent=4.0)
    for s in (-1,1):
        w.line('forearm_split_seam',[(s*.0237,-.374,.033),(s*.024,-.281,.033),(s*.0237,-.167,.033)],.0008,mat='rubber')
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
    return _finish(w,notes='Approximate overall length 1.04 m. Fixed black pistol-grip stock, broad split polymer forearm, tubular magazine, factory empty receiver rail and protected ghost-ring iron sights. Separate visual bolt/charging handle, trigger and loading gate. Approximate original exterior game-art geometry, no functional internals or optional attachments.')


def build_all(api,only=None):
    assert only is None or set(only)=={'BenelliM4'}
    return [build_benelli(_API(api))]
