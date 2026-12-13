"""Predator Isle handgun visual game props. Original procedural exterior meshes only.
No functional interiors, real-world tolerances, ammunition or manufacturing data.
Units in authoring helpers are arbitrary millimetre-like visual units, converted to metres.
Coordinate convention: X right, -Y forward, Z up. Grip-web vicinity at local origin.
Assembler owns bpy execution, mesh joining, actual UV unwrap, material library and QA.
"""
from math import sin, cos, pi, sqrt

PRIORITY = ('PipePistol','ScrapRevolver','Glock17','M1911','BerettaM9','SmithWesson686')
ROSTER = PRIORITY + ('Glock19','DesertEagle','FNFiveSeven','ColtPython','RugerSuperRedhawk','SnubNoseRevolver')

REFERENCES = {
 'Glock17': ['https://us.glock.com/-/media/Global/US/old/US-Site/83-Downloadable-Materials/Instructions-for-use-Relaunch_G17-48_incl-40Gen5-EN_Art-51092-072020.ashx'],
 'Glock19': ['https://us.glock.com/en/owners-resources/downloadable-materials'],
 'M1911': ['https://www.history.navy.mil/our-collections/artifacts/arms-and-ordnance/small-arms/handguns/45-caliber-M1911-pistol.html'],
 'BerettaM9': ['https://www.berettadefense.com/products/92fs-bdt/'],
 'DesertEagle': ['https://shopkahrfirearmsgroup.com/mri-technical-data/', 'https://www.magnumresearch.com/pistol-revolver-rifle-photos/'],
 'FNFiveSeven': ['https://fnamerica.com/products/pistols/fn-five-seven/'],
 'SmithWesson686': ['https://assets.contentstack.io/v3/assets/bltb61dcb3c40854cd9/blt4a7d2ae60ea1f425/63b41bb5ce24c111bb1092fe/164224_Spec_050914.pdf'],
 'ColtPython': ['https://www.colt.com/timeline/'],
 'RugerSuperRedhawk': ['https://ruger.com/products/superRedhawk/models.html'],
 'SnubNoseRevolver': [], 'PipePistol': [], 'ScrapRevolver': []}

# Deliberately only approximate silhouette proportions; never manufacturer precision.
PROPORTIONS = {
 'Glock17':'Full-size polymer service pistol, about 0.20 m long; fixed iron sights, no fitted accessories.',
 'Glock19':'Compact polymer service pistol: shorter slide and grip than Glock17.',
 'M1911':'About 0.216 m service-pistol silhouette, round slide crown, slim angled grip, spur hammer, wood panels.',
 'BerettaM9':'About 0.217 m; open-top slide, exposed barrel, curved backstrap, external hammer; no rail.',
 'DesertEagle':'About 0.273 m; oversized angular fixed barrel shell and short rear slide; fixed iron sights.',
 'FNFiveSeven':'About 0.208 m; high polymer-covered slide and deep polymer grip. Internal hammer not modelled.',
 'SmithWesson686':'Fixed medium-barrel satin stainless visual configuration with full underlug. 6-inch factory sheet used as family styling reference, not dimensional tracing.',
 'ColtPython':'Fixed long-barrel blued visual configuration, ventilated rib and warm target grip. Approximate recognisable family silhouette.',
 'RugerSuperRedhawk':'Fixed long heavy-barrel stainless visual configuration; elongated reinforced frame and rubber grip with wood inserts. Primary page unavailable; no manufacturer-accuracy claim.',
 'SnubNoseRevolver':'Generic compact steel snub-nose with small round-butt wood grip; no specific manufacturer claimed.',
 'PipePistol':'Fictional improvised exterior: asymmetrical scavenged shells, welded sleeve, wood grip, cloth wrapping. Intentionally nonfunctional game prop.',
 'ScrapRevolver':'Fictional improvised exterior: salvage plates, crude drum shell and rough mismatched grip panels. Intentionally nonfunctional game prop.'}


def xyz(p): return tuple(v*.001 for v in p)

class Shape:
    """Small unit/shape layer above the assembler's controlled builder API."""
    def __init__(self,w): self.w=w
    def box(self,n,c,s,mat='steel',bevel=.7,part='fixed'):
        return self.w.box(n,xyz(c),xyz(s),mat=mat,bevel=bevel*.001,part=part)
    def profile(self,n,p,width,mat='steel',x=0,bevel=.7,part='fixed'):
        return self.w.profile(n,[(y*.001,z*.001) for y,z in p],width*.001,x=x*.001,mat=mat,bevel=bevel*.001,part=part)
    def cyl(self,n,a,b,r,mat='steel',v=24,part='fixed'):
        return self.w.cylinder(n,xyz(a),xyz(b),r*.001,mat=mat,vertices=v,part=part)
    def tube(self,n,a,b,r,inner,mat='steel',v=32,part='fixed'):
        return self.w.tube(n,xyz(a),xyz(b),r*.001,inner*.001,mat=mat,vertices=v,part=part)
    def line(self,n,pts,r,mat='steel',part='fixed'):
        return self.w.line(n,[xyz(p) for p in pts],r*.001,mat=mat,part=part)
    def sphere(self,n,c,s,mat='steel',part='fixed'):
        return self.w.sphere(n,xyz(c),xyz(s),mat=mat,part=part)
    def mesh(self,n,verts,faces,mat='steel',part='fixed',bevel=0):
        return self.w.mesh(n,[xyz(v) for v in verts],faces,mat=mat,part=part,bevel=bevel*.001)
    def pivot(self,part,p,axis='X',motion='rotation'):
        self.w.pivot(part,xyz(p),axis=axis,motion=motion)


def rounded(points,steps=3,amount=.2):
    """Corner-cut subdivision creates an intentional curved 2D side profile."""
    ps=list(points)
    for _ in range(steps):
        ps=[q for i,p in enumerate(ps) for q in (
          (p[0]*(1-amount)+ps[(i+1)%len(ps)][0]*amount,p[1]*(1-amount)+ps[(i+1)%len(ps)][1]*amount),
          (p[0]*amount+ps[(i+1)%len(ps)][0]*(1-amount),p[1]*amount+ps[(i+1)%len(ps)][1]*(1-amount)))]
    return ps


def guard(s,n,outer,inner,width,mat='steel',part='fixed',smooth=2):
    """Closed hollow ring, not a solid triggerguard silhouette or overlapping rods."""
    out=rounded(outer,smooth); inn=rounded(inner,smooth)
    assert len(out)==len(inn)
    N=len(out); vs=[]
    for x,loop in ((-width/2,out),(width/2,out),(-width/2,inn),(width/2,inn)):
        vs += [(x,y,z) for y,z in loop]
    fs=[]
    for i in range(N):
        j=(i+1)%N
        fs += [(i,j,N+j,N+i),(2*N+i,3*N+i,3*N+j,2*N+j),
               (i,2*N+i,2*N+j,j),(N+i,N+j,3*N+j,3*N+i)]
    return s.mesh(n,vs,fs,mat,part,bevel=.35)


def extrude_section(s,n,y1,y2,xz,mat='steel',part='fixed',bevel=.5):
    """Swept engineered cross-section, allowing round crowns and chamfered slide shoulders."""
    vs=[(x,y,z) for y in (y1,y2) for x,z in xz]; N=len(xz)
    fs=[tuple(reversed(range(N))),tuple(range(N,2*N))]
    fs += [(i,(i+1)%N,(i+1)%N+N,i+N) for i in range(N)]
    return s.mesh(n,vs,fs,mat,part,bevel)


def screws(s,positions,width,mat='steel_dark',r=2.2):
    for i,(y,z) in enumerate(positions):
        for side in (-1,1):
            x=side*width
            s.cyl('Recessed_fastener_%d_%d'%(i,side),(x-side*.4,y,z),(x+side*.5,y,z),r,mat,20)
            s.box('Fastener_slot_%d_%d'%(i,side),(x+side*.65,y,z),(.35,r*1.25,.5),'steel_light',bevel=.1)


def grip_texture(s,poly,x,mat='rubber',spacing=4.4,depth=.35):
    """Sparse moulded stipple blocks clipped to a side-panel silhouette, deterministic."""
    def inside(y,z):
        hit=False
        for i,(a,b) in enumerate(poly):
            c,d=poly[(i+1)%len(poly)]
            if (b>z)!=(d>z) and y<(c-a)*(z-b)/(d-b)+a: hit=not hit
        return hit
    lo_y=min(p[0] for p in poly); hi_y=max(p[0] for p in poly)
    lo_z=min(p[1] for p in poly); hi_z=max(p[1] for p in poly)
    row=0; z=lo_z+3
    while z<hi_z-2:
        y=lo_y+3+(row%2)*spacing*.5; col=0
        while y<hi_y-2:
            if all(inside(y+dy,z+dz) for dy,dz in [(-1,-1),(1,-1),(1,1),(-1,1)]):
                for side in (-1,1):
                    s.box('Grip_stipple_%d_%d_%d'%(row,col,side),(side*x,y,z),(depth*.6,1.05,1.05),mat,bevel=0)
            y+=spacing; col+=1
        z+=spacing; row+=1


def sights(s,front,rear,z,part='slide',red=False,rear_part=None,rear_z=None):
    s.profile('Front_sight_ramp',[(front-5,z),(front+5,z),(front+3,z+4),(front-3,z+5)],3.8,'steel_dark',bevel=.3,part=part)
    s.box('Front_sight_dot',(0,front+3.1,z+3),(1.55,.3,1.55),'sight_red' if red else 'sight_white',bevel=.1,part=part)
    # Real gap between the two rear blades; not a painted notch.
    part=rear_part or part
    z=z if rear_z is None else rear_z
    s.profile('Rear_sight_base',[(rear-5,z),(rear+5,z),(rear+4,z+3),(rear-4,z+3)],20,'steel_dark',bevel=.3,part=part)
    for side in (-1,1):
        s.box('Rear_sight_blade_%d'%side,(side*6.2,rear,z+4.1),(6.8,6,3.2),'steel_dark',bevel=.35,part=part)
        s.box('Rear_sight_dot_%d'%side,(side*6.2,rear+3.1,z+4.2),(1.6,.3,1.6),'sight_white',bevel=.1,part=part)


def serrations(s,start,end,zlow,zhigh,halfx,part='slide',slant=0,count=9,mat='steel_dark'):
    for i in range(count):
        y=start+(end-start)*i/max(1,count-1)
        for side in (-1,1):
            s.profile('Slide_serration_%d_%d'%(i,side),[(y,zlow),(y+1.2,zlow),(y+1.2+slant,zhigh),(y+slant,zhigh)],.55,mat,x=side*halfx,bevel=.12,part=part)


def muzzle(s,front,z,r,inner,mat='steel',part='fixed'):
    # Shallow dark recess only, intentionally no complete functional barrel interior.
    s.tube('Muzzle_crown',(0,front,z),(0,front+5,z),r,inner,mat,40,part)
    s.cyl('Muzzle_recess_dark',(0,front+4.4,z),(0,front+4.8,z),inner*.99,'steel_dark',32,part)


def semiauto_trigger(s,y=-20,z=13,style='curved',width=7):
    if style=='1911':
        p=[(y-2,z),(y+6,z-2),(y+8,z-16),(y+4,z-22),(y-1,z-21),(y+1,z-12)]
    else:
        p=[(y,z),(y+4,z),(y+7,z-11),(y+6,z-19),(y+1,z-24),(y-3,z-23),(y+1,z-18),(y+2,z-12)]
    s.profile('Trigger_shoe',rounded(p,1),width,'steel_dark',bevel=.35,part='trigger')
    if style=='glock':
        s.profile('Trigger_safety_blade',[(y-.7,z-3),(y-1,z-18),(y-2,z-21),(y-.3,z-21),(y+2,z-11),(y+1,z-4)],1.5,'polymer',bevel=.2,part='trigger')
    s.pivot('trigger',(0,y+2,z-1),'X')


def external_hammer(s,y,z,style='spur',mat='steel'):
    if style=='ring':
        guard(s,'Hammer_ring',[(y-5,z),(y+7,z),(y+11,z+10),(y+2,z+17),(y-6,z+13)],[(y-1,z+5),(y+5,z+5),(y+6,z+10),(y+2,z+12),(y-2,z+10)],8,mat,part='hammer',smooth=1)
    else:
        s.profile('External_hammer',rounded([(y-5,z-6),(y+5,z-4),(y+9,z+9),(y+17,z+12),(y+17,z+17),(y+6,z+16),(y-2,z+8)],1),8,mat,bevel=.5,part='hammer')
        for i in range(4):
            s.box('Hammer_thumb_serration_%d'%i,(0,y+9+i*2,z+16.5),(8,1,1),'steel_dark',bevel=.15,part='hammer')
    s.pivot('hammer',(0,y,z),'X')


def note(w,ident,extra=''):
    return w.finish(notes=PROPORTIONS[ident]+' '+extra+' Visual exterior only; no functional interiors. References: '+'; '.join(REFERENCES[ident]))


def build_glock(api,compact=False):
    ident='Glock19' if compact else 'Glock17'; w=api.weapon(ident,'Glock 19' if compact else 'Glock 17','Pistol'); s=Shape(w)
    front=-136 if compact else -150; heel=-61 if compact else -73
    # Rounded polymer lower silhouette with angled backstrap and real finger clearance.
    frame=[(front+5,33),(34,33),(42,27),(36,19),(34,8),(57,heel+5),(53,heel),(13,heel-1),(5,heel+9),(-3,-34),(-8,-7),(-11,10),(-59,12),(front+8,21)]
    s.profile('Moulded_polymer_frame',rounded(frame,1),27,'polymer',bevel=1.2)
    gp=[(7,4),(25,8),(30,1),(46,heel+9),(17,heel+7),(8,-45),(1,-12)]
    for side in (-1,1):
        s.profile('Grip_texture_panel_%d'%side,rounded(gp,1),1.2,'rubber',x=side*13.8,bevel=.5)
    grip_texture(s,gp,14.5,spacing=4.3)
    # Moulded frontstrap grooves; softened swells give finger contours rather than a box grip.
    for j,z in enumerate([-17,-35,-51]):
        if z>heel+5:
            y=-2+(-z-17)*.22
            s.profile('Frontstrap_finger_swell_%d'%j,rounded([(y-4,z+6),(y+1,z+7),(y+6,z-5),(y-1,z-5)],2),25,'polymer',bevel=.6)
    guard(s,'Squared_triggerguard',[(-65,15),(-63,-24),(-53,-33),(-12,-35),(-4,-20),(-8,13)],[(-58,8),(-57,-20),(-49,-26),(-17,-27),(-11,-18),(-14,7)],12,'polymer',smooth=1)
    for i in range(5): s.box('Guard_finger_rib_%d'%i,(0,-63.5,-4-i*3),(12,1.3,1),'rubber',bevel=.2)
    # Purpose-shaped bevel shoulders. Three connected shell sections leave a real top/right port opening.
    section=[(-12.8,35),(12.8,35),(12.8,57),(9.5,62),(-9.5,62),(-12.8,57)]
    extrude_section(s,'Slide_front_shell',front, -34,section,'steel_dark','slide',.7)
    extrude_section(s,'Slide_rear_shell',-7,36,section,'steel_dark','slide',.7)
    s.box('Slide_port_left_wall',(-10.8,-20.5,48),(4,27,26),'steel_dark',.55,'slide')
    s.box('Slide_port_lower_bridge',(0,-20.5,42),(24,27,14),'steel_dark',.5,'slide')
    s.profile('Visible_chamber_hood',[(-33,50),(-7,50),(-7,59),(-31,59)],19,'steel_light',x=-.4,bevel=.7)
    s.box('Extractor_visual',(12.8,-7,52),(1.6,13,5),'steel',.3,'slide')
    serrations(s,9,31,39,58,13.05,count=8)
    s.profile('Slide_backplate',[(35,38),(37,40),(37,57),(35,60)],18,'polymer',bevel=.5,part='slide')
    muzzle(s,front-1,49,7,4.3,'steel')
    s.cyl('Recoil_plug_visual',(0,front-.5,39.2),(0,front+.5,39.2),3.5,'steel_dark',24)
    sights(s,front+12,22,62)
    # Release pins, slide stop and takedown tabs are shallow exterior cues.
    screws(s,[(-15,24),(14,19)],14.2,r=1.8)
    s.profile('Slide_stop_lever',[(-8,29),(10,29),(12,25),(4,23),(-7,25)],1.9,'steel',x=-14.2,bevel=.35)
    for side in (-1,1): s.box('Takedown_tab_%d'%side,(side*14,-29,27),(1.8,9,4),'steel_dark',.3)
    s.box('Magazine_release',(-14.2,-3,2),(2,9,6),'polymer',.4)
    semiauto_trigger(s,style='glock')
    # Separate magazine is a solid visual envelope; inserted body is not an operating internal mechanism.
    s.profile('Magazine_body',[(8,-1),(26,2),(47,heel+5),(17,heel+4)],20,'steel_dark',bevel=.6,part='magazine')
    s.profile('Magazine_floorplate',[(9,heel+4),(52,heel+4),(54,heel-2),(12,heel-3)],31,'polymer',bevel=.8,part='magazine')
    s.pivot('slide',(0,0,48),'Y','translation'); s.pivot('magazine',(0,25,heel+3),'Z','translation')
    return note(w,ident,'Raised geometry provides low-contrast moulded grip texture and rear slide serrations; ejection port is an actual exterior shell opening.')


def build_1911(api):
    ident='M1911'; w=api.weapon(ident,'M1911','Pistol'); s=Shape(w)
    # Forged frame and integral dustcover: carefully curved junction into thin, raked grip.
    lower=[(-156,29),(-51,29),(-32,32),(30,32),(39,26),(50,27),(55,22),(44,17),(29,18),(24,9),(47,-67),(43,-72),(12,-72),(4,-63),(-9,-20),(-13,7),(-57,12),(-156,15)]
    s.profile('Forged_frame',rounded(lower,1),24,'blued',bevel=.7)
    # Round crown profile as on a conventional Government slide, not rectangular Glock geometry.
    crown=[(-13,33),(13,33),(13,48)]
    crown += [(13*cos(t),48+14*sin(t)) for t in [i*pi/12 for i in range(1,12)]]
    crown += [(-13,48)]
    extrude_section(s,'Rounded_slide_front',-159,-35,crown,'blued','slide',.45)
    extrude_section(s,'Rounded_slide_rear',-8,34,crown,'blued','slide',.45)
    s.box('Slide_port_lower_bridge',(0,-21,42),(25,28,14),'blued',.35,'slide')
    s.box('Slide_port_left_cheek',(-11,-21,47),(4,28,20),'blued',.5,'slide')
    s.profile('Visible_chamber_hood',[(-34,50),(-9,50),(-9,59),(-34,59)],18,'steel_light',bevel=.8)
    serrations(s,13,31,36,55,13.25,count=11,mat='steel_dark')
    # Side slab seams and polished flats break up broad surfaces without fictitious branding.
    for side in (-1,1):
        s.profile('Slide_long_flat_%d'%side,[(-151,38),(-42,38),(-42,49),(-151,49)],.3,'blued',x=side*13.05,bevel=.4,part='slide')
    muzzle(s,-160,48,8.5,5.2,'stainless')
    s.tube('Barrel_bushing',(0,-160.2,48),(0,-157.8,48),11.6,8.4,'blued',40,'slide')
    s.cyl('Recoil_plug_visual',(0,-160.3,34),(0,-158,34),5.2,'steel',32)
    for i in range(5): s.box('Plug_knurl_%d'%i,(-3+i*1.5,-160.5,34),(.5,.2,6),'steel_dark',.05)
    gp=[(-1,9),(22,11),(38,-58),(34,-63),(13,-63),(7,-53),(-6,-9)]
    for side in (-1,1):
        s.profile('Walnut_grip_panel_%d'%side,rounded(gp,2),4.5,'wood',x=side*13.2,bevel=1)
        # Borders and discrete diamond checkering texture, following the panel envelope.
        s.profile('Grip_inset_%d'%side,rounded([(3,0),(18,2),(32,-54),(29,-57),(16,-57),(10,-43),(-2,-10)],1),.5,'wood_dark',x=side*15.6,bevel=.35)
    grip_texture(s,[(4,-3),(17,-1),(30,-51),(27,-54),(16,-53),(10,-39),(0,-11)],16,'wood',spacing=4.8,depth=.3)
    screws(s,[(9,1),(25,-52)],16,r=2.6)
    guard(s,'Rounded_triggerguard',[(-59,15),(-61,-13),(-50,-29),(-20,-32),(-7,-19),(-10,13)],[(-52,8),(-54,-11),(-45,-23),(-22,-24),(-14,-16),(-16,7)],11,'blued',smooth=2)
    semiauto_trigger(s,y=-25,z=10,style='1911',width=9)
    external_hammer(s,35,43,'spur','steel')
    s.profile('Grip_safety_backstrap',[(27,17),(31,14),(32,2),(36,-18),(44,-49),(46,-62),(43,-65),(39,-48),(31,-17),(27,1)],14,'blued',bevel=.7)
    s.profile('Thumb_safety',[ (20,24),(35,25),(38,21),(34,18),(20,18)],2.8,'blued',x=-14.8,bevel=.6)
    s.profile('Slide_stop_lever',[(-26,29),(9,29),(12,25),(5,23),(-25,24)],2.5,'steel',x=-14.2,bevel=.45)
    screws(s,[(-26,26),(18,19)],14.2,r=1.8)
    s.cyl('Magazine_button',(-15,-8,3),(-16,-8,3),3.4,'steel_dark',24)
    sights(s,-148,23,62)
    s.profile('Magazine_body',[(6,-6),(22,-3),(39,-68),(14,-69)],17,'steel',bevel=.5,part='magazine')
    s.profile('Magazine_floorplate',[(10,-69),(45,-69),(44,-73),(10,-73)],26,'blued',bevel=.4,part='magazine')
    s.pivot('slide',(0,0,48),'Y','translation'); s.pivot('magazine',(0,26,-69),'Z','translation')
    return note(w,ident,'Fixed Government-style configuration. Real exterior ejection opening, cylindrical crown, wood panel checkering and iron-sight notch.')


def build_beretta(api):
    ident='BerettaM9'; w=api.weapon(ident,'Beretta M9','Pistol'); s=Shape(w)
    # Wide alloy frame, pronounced curved grip, curved triggerguard front.
    fp=[(-155,32),(32,33),(40,29),(41,24),(51,26),(55,22),(43,17),(32,16),(28,5),(41,-58),(36,-69),(26,-73),(7,-73),(-3,-65),(-11,-37),(-14,-12),(-12,9),(-64,10),(-153,20)]
    s.profile('Alloy_frame',rounded(fp,2),28,'blued',bevel=.8)
    grip=[(-4,12),(23,15),(27,7),(35,-56),(30,-64),(11,-65),(3,-57),(-6,-27),(-9,-7)]
    for side in (-1,1):
        s.profile('Grip_panel_%d'%side,rounded(grip,2),4.7,'polymer',x=side*14.2,bevel=1)
        s.profile('Grip_checkering_inset_%d'%side,rounded([(-1,5),(20,9),(24,0),(30,-52),(26,-58),(13,-59),(7,-51),(-2,-25),(-5,-7)],1),.5,'rubber',x=side*16.7,bevel=.4)
    grip_texture(s,[(-1,3),(19,7),(23,-2),(28,-51),(24,-56),(14,-56),(8,-49),(-1,-24),(-4,-7)],17.1,spacing=4)
    screws(s,[(9,2),(20,-53)],17.25,r=2.8)
    guard(s,'Hooked_triggerguard',[(-65,14),(-69,-10),(-59,-27),(-34,-33),(-13,-28),(-7,13)],[(-58,7),(-61,-9),(-55,-21),(-34,-26),(-19,-22),(-15,7)],12,'blued',smooth=2)
    s.profile('Guard_front_hook',[(-66,10),(-72,7),(-72,0),(-68,-8),(-64,-4),(-65,3)],12,'blued',bevel=.6)
    # Open-top slide: two real separated rail cheeks, not an ejection-port decal.
    crown=[(-14.2,34),(14.2,34),(14.2,50),(11.2,60),(7,63),(-7,63),(-11.2,60),(-14.2,50)]
    extrude_section(s,'Slide_rear_block',-35,32,crown,'steel_dark','slide',.7)
    for side in (-1,1):
        s.profile('Open_slide_side_%d'%side,[(-158,34),(-35,34),(-35,52),(-48,46),(-138,44),(-145,56),(-157,56)],4.2,'steel_dark',x=side*12.2,bevel=.7,part='slide')
    s.box('Slide_front_bridge',(0,-151,54),(24,14,6),'steel_dark',.6,'slide')
    s.box('Slide_lower_bridge',(0,-146,35),(25,20,4),'steel_dark',.5,'slide')
    # The barrel is visible through the large continuous top opening; front section is hollow-looking only.
    s.cyl('Exposed_barrel_exterior',(0,-166,49),(0,-31,49),7.3,'steel',40)
    muzzle(s,-168,49,7.5,4.2,'steel_light')
    s.profile('Visible_chamber_hood',[(-48,47),(-32,47),(-32,58),(-47,58)],17,'steel',bevel=.7)
    serrations(s,11,28,38,56,14.4,count=8,mat='steel')
    # Ambidextrous decocker paddles on slide, below the rear sight.
    for side in (-1,1):
        s.cyl('Safety_pivot_%d'%side,(side*14,18,52),(side*16,18,52),4,'steel_dark',24,'slide')
        s.profile('Safety_paddle_%d'%side,[(11,54),(25,53),(29,48),(26,46),(14,48)],3,'steel',x=side*16,bevel=.7,part='slide')
    s.profile('Slide_stop', [(-29,28),(8,28),(13,24),(7,21),(-28,23)],2.4,'steel',x=-15.7,bevel=.5)
    s.cyl('Takedown_pivot',(-15,-44,24),(-17,-44,24),4.7,'steel_dark',24)
    s.profile('Takedown_lever',[(-46,24),(-39,24),(-36,15),(-42,14)],2.5,'steel',x=-16.5,bevel=.6)
    s.cyl('Magazine_release',(-16,-9,3),(-18,-9,3),3.7,'steel_dark',24)
    screws(s,[(23,23),(-32,25)],15.2,r=1.7)
    semiauto_trigger(s,y=-23,z=12,width=8)
    external_hammer(s,34,43,'ring','steel_dark')
    sights(s,-151,20,63)
    # Front blade is physically lowered to sit on the Beretta's forward bridge.
    s.profile('Forward_sight_support',[(-155,56),(-146,56),(-146,63),(-155,63)],4,'steel_dark',bevel=.4,part='slide')
    s.profile('Magazine_body',[(0,-5),(24,-2),(32,-69),(8,-70)],21,'steel',bevel=.5,part='magazine')
    s.profile('Magazine_floorplate',[(3,-69),(36,-69),(37,-74),(5,-75)],31,'polymer',bevel=.7,part='magazine')
    s.pivot('slide',(0,0,48),'Y','translation'); s.pivot('magazine',(0,19,-69),'Z','translation')
    return note(w,ident,'No optics or accessory mount. Distinct open slide, exposed barrel, curved polymer grip panels and ambidextrous decocker silhouettes.')


def fluted_cylinder(s,yfront,yrear,z,r,n=6,mat='stainless',part='cylinder',rough=False):
    seg=96; ringdata=[(yfront,0),(yfront+1.4,0),(yfront+4,1.8),(yrear-6,2.4),(yrear-2,0),(yrear,0)]
    vs=[]
    for j,(y,depth) in enumerate(ringdata):
        for i in range(seg):
            a=2*pi*i/seg
            flute=max(0,cos(n*a))**2
            rr=r-depth*flute
            if rough: rr+=.2*sin(a*17+j)
            vs.append((rr*cos(a),y,z+rr*sin(a)))
    fs=[]
    for j in range(len(ringdata)-1):
        for i in range(seg):
            ni=(i+1)%seg
            fs.append((j*seg+i,j*seg+ni,(j+1)*seg+ni,(j+1)*seg+i))
    fs += [tuple(reversed(range(seg))),tuple((len(ringdata)-1)*seg+i for i in range(seg))]
    s.mesh('Fluted_drum_shell',vs,fs,mat,part,bevel=.15)
    # Shallow dark circles capped immediately behind their face; entirely visual recesses.
    for i in range(n):
        a=2*pi*i/n+pi/2; x=cos(a)*r*.63; zz=z+sin(a)*r*.63
        s.tube('Drum_face_recess_%d'%i,(x,yfront-.15,zz),(x,yfront+.8,zz),4.4,3.4,'steel_dark',20,part)
        s.cyl('Drum_recess_shadow_%d'%i,(x,yfront+.4,zz),(x,yfront+.8,zz),3.5,'steel_dark',20,part)
    # Back collar and shallow central boss avoid a blank geometrical cylinder.
    s.cyl('Drum_rear_collar',(0,yrear-.3,z),(0,yrear+1.5,z),r*.83,mat,48,part)
    s.cyl('Drum_axis_boss',(0,yfront-.8,z),(0,yfront+.6,z),3.2,'steel',24,part)
    for i in range(n):
        a=2*pi*i/n+pi/n; x=(r+.12)*cos(a); zz=z+(r+.12)*sin(a)
        # Small stop notches represented as recessed-looking dark exterior patches.
        s.line('Drum_index_mark_%d'%i,[(x,yrear-9,zz),(x,yrear-5,zz)],.55,'steel_dark',part)
    s.pivot(part,(0,(yfront+yrear)/2,z),'Y')


def revolver_grip(s,style='rubber',big=False):
    if style=='round':
        gp=[(12,9),(31,9),(39,-6),(50,-48),(46,-59),(32,-64),(18,-60),(10,-47),(6,-26),(6,-8)]
        thick=30
    elif style=='target':
        gp=[(11,11),(31,14),(40,3),(52,-43),(60,-58),(55,-74),(13,-75),(5,-66),(7,-43),(3,-19),(4,-3)]
        thick=32
    else:
        gp=[(12,12),(34,13),(43,3),(57,-44),(55,-70),(48,-77),(12,-77),(6,-69),(6,-54),(1,-42),(3,-33),(0,-23),(4,-13),(5,-2)]
        thick=33 if big else 31
    material='wood' if style in ('round','target') else 'rubber'
    s.profile('Shaped_grip_core',rounded(gp,2),thick,material,bevel=1.2)
    inset=[(14,3),(29,5),(35,-4),(46,-43),(47,-62),(40,-67),(19,-66),(13,-55),(11,-34),(8,-18),(9,-5)]
    if style=='round': inset=[(14,0),(28,1),(33,-8),(42,-43),(40,-50),(30,-55),(20,-51),(15,-40),(12,-22),(11,-7)]
    for side in (-1,1):
        s.profile('Grip_panel_inset_%d'%side,rounded(inset,2),1.7,'wood_dark' if material=='wood' else 'polymer',x=side*(thick/2+.2),bevel=.6)
    grip_texture(s,inset,thick/2+1.2,material,spacing=4.6,depth=.3)
    screws(s,[(25,-28)],thick/2+1.5,r=2.8)
    return gp


def build_revolver(api,ident='SmithWesson686'):
    opts={
      'SmithWesson686':dict(display='Smith & Wesson 686',front=-183,barrel_rear=-74,metal='stainless',grip='rubber',r=20.5,cfront=-69,crear=-22,barrelz=43,top=58),
      'ColtPython':dict(display='Colt Python',front=-220,barrel_rear=-72,metal='blued',grip='target',r=20,cfront=-68,crear=-22,barrelz=43,top=62),
      'RugerSuperRedhawk':dict(display='Ruger Super Redhawk',front=-270,barrel_rear=-101,metal='stainless',grip='rubber',r=23,cfront=-75,crear=-22,barrelz=46,top=65),
      'SnubNoseRevolver':dict(display='Snub-Nose Revolver',front=-120,barrel_rear=-69,metal='steel',grip='round',r=18,cfront=-64,crear=-23,barrelz=39,top=54),
    }[ident]
    o=opts; w=api.weapon(ident,o['display'],'Revolver'); s=Shape(w)
    mat=o['metal']; z=o['barrelz']; top=o['top']; front=o['front']; rear=o['barrel_rear']; cfront=o['cfront']; crear=o['crear']; r=o['r']; cz=z-12
    # The frame is built around an actual cylinder window, not a full solid body behind a drum.
    s.profile('Frame_recoil_shield',rounded([(crear-2,top-5),(14,top-6),(32,44),(37,27),(31,15),(21,3),(2,-5),(crear-1,3)],2),25,mat,bevel=.8)
    s.profile('Frame_topstrap',[(cfront-8,top-7),(19,top-7),(20,top+1),(cfront-8,top+1)],25,mat,bevel=.6)
    s.profile('Frame_window_front',[(cfront-10,cz-r-4),(cfront-3,cz-r-4),(cfront-3,top-4),(cfront-10,top-4)],24,mat,bevel=.7)
    s.profile('Frame_bottom_bridge',rounded([(cfront-7,cz-r-7),(crear+16,cz-r-7),(crear+20,cz-r+1),(cfront-7,cz-r+1)],1),24,mat,bevel=.7)
    # Grip tang is enclosed inside the shaped exterior grip, no internal mechanisms modelled.
    s.profile('Frame_grip_tang',rounded([(11,17),(32,17),(43,1),(51,-52),(45,-69),(20,-69),(9,-48),(4,-15)],1),22,mat,bevel=.7)
    revolver_grip(s,o['grip'],ident=='RugerSuperRedhawk')
    # Profiled forged barrel shroud plus muzzle ring. Underlug proportions distinguish families.
    if ident=='ColtPython':
        s.profile('Full_barrel_underlug',[(front+2,z-17),(rear,z-17),(rear,z+8),(front+2,z+8)],20,mat,bevel=1.1)
        s.cyl('Barrel_outer_crown',(0,front,z),(0,rear,z),10.1,mat,40)
        s.profile('Ventilated_rib_top',[(front+4,top-1),(rear+8,top-1),(rear+8,top+3),(front+4,top+3)],11,mat,bevel=.5)
        for j,y in enumerate([front+9,front+49,front+88,front+125,rear+7]):
            s.box('Rib_bridge_%d'%j,(0,y,top-4),(11,6,7),mat,.5)
        # Visual vent spaces remain truly open between rib bridges.
    elif ident=='RugerSuperRedhawk':
        s.cyl('Long_heavy_barrel',(0,front,z),(0,rear+6,z),11.7,mat,48)
        s.profile('Reinforced_barrel_frame',rounded([(rear-17,z-18),(cfront+9,z-18),(cfront+11,top),(rear-17,top)],1),30,mat,bevel=1.2)
        s.profile('Ejector_shroud',[(rear-27,z-20),(cfront-5,z-20),(cfront-5,z-8),(rear-27,z-8)],16,mat,bevel=.8)
        s.profile('Front_sight_pedestal',[(front+4,z+8),(front+24,z+8),(front+20,top),(front+6,top)],12,mat,bevel=.6)
        # Rubber grip with decorative wood side medallion, recognisable Super Redhawk cue.
        for side in (-1,1):
            s.profile('Grip_wood_insert_%d'%side,rounded([(17,-12),(29,-9),(40,-44),(37,-56),(22,-56),(15,-41),(11,-23)],2),1.6,'wood',x=side*17.5,bevel=.7)
        screws(s,[(26,-31)],18.5,r=2.5)
    elif ident=='SnubNoseRevolver':
        s.cyl('Short_round_barrel',(0,front,z),(0,rear,z),9,mat,36)
        s.profile('Partial_underlug',rounded([(front+18,z-15),(rear,z-15),(rear,z-4),(front+14,z-5)],1),14,mat,bevel=.8)
        s.profile('Barrel_top_flat',[(front+2,z+7),(rear,z+7),(rear,z+10),(front+2,z+10)],8,mat,bevel=.5)
    else:
        s.profile('Full_underlug',[(front+2,z-20),(rear,z-20),(rear,z-4),(front+2,z-4)],19,mat,bevel=1.5)
        s.cyl('Barrel_outer',(0,front,z),(0,rear,z),10.5,mat,44)
        s.profile('Solid_barrel_rib',[(front+2,z+9),(rear,z+9),(rear,top),(front+2,top)],11,mat,bevel=.6)
    muzzle(s,front-1,z,10.5 if ident!='SnubNoseRevolver' else 9,4.4,mat)
    fluted_cylinder(s,cfront,crear,cz,r,5 if ident=='SnubNoseRevolver' else 6,mat)
    # Separate crane and clear visual pivot; this is a closed pose with no live mechanisms.
    s.profile('Cylinder_crane',rounded([(cfront-5,cz-r+2),(crear-2,cz-r+2),(crear,cz-r+8),(cfront+3,cz-r+9),(cfront+3,cz-5),(cfront-5,cz-5)],1),9,mat,x=-6,bevel=.6,part='crane')
    s.cyl('Crane_hinge_visual',(-7,cfront-3,cz-r-2),(-7,crear-3,cz-r-2),3.5,mat,24,'crane')
    s.pivot('crane',(-7,crear,cz-r-2),'Y')
    # Frame sideplate perimeter overlay creates a fine physical seam, not extra detachable parts.
    sideplate=rounded([(-18,38),(11,40),(27,30),(27,17),(13,5),(-15,7)],2)
    s.profile('Sideplate',sideplate,.8,mat,x=13,bevel=.35)
    screws(s,[(-11,34),(19,25),(4,9)],13.7,r=2)
    s.profile('Cylinder_release',rounded([(-12,37),(1,38),(5,33),(2,27),(-11,27)],1),2.8,'steel_dark',x=-14,bevel=.6)
    for j in range(5): s.box('Release_checkering_%d'%j,(-15.6,-8+j*2,32),(.3,.6,5),'steel',.1)
    guard(s,'Oval_triggerguard',[(-48,7),(-52,-13),(-43,-28),(-18,-32),(-1,-20),(0,8)],[(-40,1),(-44,-12),(-38,-22),(-20,-25),(-8,-16),(-7,1)],11,mat,smooth=2)
    semiauto_trigger(s,y=-20,z=10,width=8)
    external_hammer(s,23,40,'spur',mat)
    if ident=='SnubNoseRevolver':
        s.profile('Integral_front_blade',[(front+4,z+9),(front+17,z+9),(front+16,z+16),(front+9,z+16)],3.2,'steel_dark',bevel=.3)
        for side in (-1,1): s.box('Integral_rear_notch_%d'%side,(side*4.3,3,top+1),(4.6,16,3),mat,.4)
    else:
        sights(s,front+14,-3,top+1,'fixed',red=True)
        s.box('Adjustable_rear_sight_base',(0,-5,top),(19,25,3),'steel_dark',.45)
        s.cyl('Sight_adjustment_screw',(-10,-5,top+2),(-11,-5,top+2),2.2,'steel',20)
    return note(w,ident,'Separate cylinder, crane, external hammer and trigger; actual open guard and cylinder-frame spaces; capped shallow drum-face recesses only.')


def weld_seam(s,name,points,mat='rust'):
    # Irregular low-amplitude exterior beads: visual storytelling, not fabrication guidance.
    s.line(name+'_continuous',points,1.1,mat)
    for i,p in enumerate(points):
        s.sphere(name+'_bead_%d'%i,p,(1.8,1.3,1.2),'steel_dark' if i%3 else mat)


def build_pipe(api):
    ident='PipePistol'; w=api.weapon(ident,'Pipe Pistol','Improvised Pistol'); s=Shape(w)
    # A fictional rough scavenged visual shell, intentionally no operating interior.
    receiver=[(-67,26),(-54,57),(15,59),(34,44),(35,23),(24,10),(9,-8),(-17,-12),(-31,12),(-66,12)]
    s.profile('Scavenged_receiver_shell',receiver,31,'steel_dark',bevel=1.1)
    s.profile('Offset_salvage_sideplate',[(-59,22),(-50,49),(12,50),(27,40),(26,24),(10,14),(-14,3),(-26,17)],2.5,'rust',x=-17,bevel=.6)
    s.profile('Mismatched_repair_plate',[(-48,25),(-36,47),(10,46),(22,35),(13,18),(-25,12)],1.8,'steel',x=17,bevel=.5)
    # Thick front sleeve has a dark shallow recess, not a manufacturable continuous barrel.
    s.cyl('Irregular_pipe_exterior',(0,-178,43),(0,-54,43),11.5,'steel',36)
    muzzle(s,-182,43,13.2,5.4,'steel_dark')
    s.tube('Salvage_front_collar',(0,-180,43),(0,-165,43),15.2,11.5,'rust',32)
    s.tube('Salvage_rear_collar',(0,-76,43),(0,-57,43),15.8,11.4,'steel_dark',32)
    # Fixed cloth wrapping over the old pipe in a diagonally winding band.
    for j in range(4):
        pts=[]
        for i in range(17):
            a=2*pi*i/16
            pts.append((12.2*cos(a),-132+j*8+a*1.1,43+12.2*sin(a)))
        s.line('Barrel_cloth_wrap_%d'%j,pts,1.9,'cloth')
    s.profile('Uneven_lower_spine',[(-100,26),(-30,18),(2,13),(24,-57),(18,-68),(-2,-63),(-15,-25),(-37,5),(-100,19)],15,'steel_dark',bevel=.7)
    leftgrip=[(-3,7),(20,4),(35,-58),(28,-71),(1,-67),(-10,-36),(-13,-8)]
    rightgrip=[(-2,7),(22,1),(37,-57),(27,-69),(2,-66),(-8,-38),(-12,-9)]
    s.profile('Left_salvaged_wood_grip',rounded(leftgrip,1),6,'wood_dark',x=-12,bevel=1.2)
    s.profile('Right_salvaged_wood_grip',rounded(rightgrip,1),7,'wood',x=12,bevel=1.2)
    # Thin geometry grain cuts and unequal fasteners make the improvised piece read differently.
    for side in (-1,1):
        for j in range(8):
            s.line('Wood_grain_%d_%d'%(side,j),[(side*15.6,3+j*2,-8),(side*15.6,10+j*2,-31),(side*15.6,17+j*2,-55)],.2,'wood_dark')
    screws(s,[(3,-8),(18,-52)],16,r=3.4)
    screws(s,[(-43,36),(14,32)],19.1,r=3.1)
    guard(s,'Bent_strip_triggerguard',[(-55,12),(-58,-11),(-45,-30),(-16,-31),(-5,-13),(-10,10)],[(-48,7),(-50,-10),(-41,-24),(-20,-25),(-13,-12),(-17,4)],9,'steel',smooth=1)
    semiauto_trigger(s,y=-25,z=11,width=6)
    external_hammer(s,29,42,'spur','steel_dark')
    # Flat improvised iron sights deliberately unrefined but aligned to the exterior silhouette.
    s.profile('Front_sight_tab',[(-172,56),(-163,56),(-163,67),(-168,67)],3,'steel_dark',bevel=.3)
    for side in (-1,1): s.box('Rear_notched_sight_%d'%side,(side*4.4,11,64),(5.5,5,10),'steel_dark',.6)
    weld_seam(s,'Receiver_front_weld',[(-16,-59,25),(-16,-57,31),(-16,-55,37),(-16,-53,43),(-16,-51,48)])
    weld_seam(s,'Right_patch_weld',[(18.2,-46,26),(18.2,-42,30),(18.2,-38,34),(18.2,-34,38)])
    for j,(y,z) in enumerate([(-23,36),(-7,26),(11,38)]):
        s.line('Right_plate_scuff_%d'%j,[(18.1,y-4,z),(18.1,y+1,z+1),(18.1,y+5,z+2)],.25,'steel_light')
    weld_seam(s,'Spine_weld',[(0,-68,23),(0,-62,22),(0,-56,21),(0,-50,20),(0,-44,19)])
    s.profile('Patch_strap',[(-21,-20),(-15,-20),(-2,-56),(-7,-58)],34,'cloth',bevel=.5)
    # Cosmetic dents are inset-look dark slivers, never structural damage cavities.
    for j,(y,z) in enumerate([(-28,34),(-7,44),(13,20)]):
        s.profile('Scuffed_plate_patch_%d'%j,[(y-4,z),(y+6,z+2),(y+5,z+3),(y-2,z+1)],.2,'steel',x=-18.4,bevel=.1)
    return note(w,ident,'Approximate 0.22 m long. Separate external hammer and trigger; no slide or detachable magazine in this fixed fictional configuration.')


def build_scrap(api):
    ident='ScrapRevolver'; w=api.weapon(ident,'Scrap Revolver','Improvised Revolver'); s=Shape(w)
    # Deliberately incompatible salvage-style exterior shells; aesthetic only.
    s.profile('Rear_salvage_frame',[(-17,57),(20,56),(36,43),(35,18),(18,3),(-16,5)],29,'steel_dark',bevel=.9)
    s.profile('Top_salvage_strap',[(-81,53),(-16,54),(-16,60),(-81,61)],26,'steel',bevel=.6)
    s.profile('Lower_salvage_bridge',[(-78,2),(-12,1),(7,-4),(8,9),(-77,11)],25,'rust',bevel=.7)
    s.profile('Forward_frame_block',[(-82,3),(-73,3),(-73,55),(-82,55)],25,'steel_dark',bevel=.8)
    # Short heavy sleeve and off-centre shallow face marks make this unlike the polished revolvers.
    s.cyl('Salvage_barrel_exterior',(0,-164,44),(0,-79,44),12.4,'steel_dark',32)
    muzzle(s,-168,44,14.2,5.4,'rust')
    s.tube('Barrel_front_band',(0,-161,44),(0,-150,44),15.1,12,'steel',24)
    s.profile('Barrel_lower_plate',[(-158,25),(-81,25),(-81,35),(-154,35)],18,'rust',bevel=.8)
    for side in (-1,1): s.profile('Barrel_side_flat_%d'%side,[(-148,39),(-91,39),(-91,48),(-148,48)],.8,'steel',x=side*12.2,bevel=.4)
    fluted_cylinder(s,-71,-22,31,21.8,5,'steel',rough=True)
    s.tube('Drum_rear_salvage_band',(0,-29,31),(0,-23,31),22.4,20,'rust',48,'cylinder')
    s.profile('Crude_crane',[( -75,5),(-26,5),(-23,13),(-67,13),(-67,24),(-75,24)],8,'steel',x=-7,bevel=.7,part='crane')
    s.pivot('crane',(-7,-23,7),'Y')
    s.profile('Grip_strap',[(9,15),(29,16),(44,-48),(37,-71),(10,-72),(2,-46),(-3,-9)],22,'steel_dark',bevel=.8)
    for side in (-1,1):
        gp=[(10,3),(28,3),(40,-49),(34,-66),(11,-64),(4,-42),(1,-11)]
        s.profile('Salvaged_grip_%d'%side,rounded(gp,1),5.8,'wood_dark' if side<0 else 'wood',x=side*12,bevel=1)
        for j in range(5):
            s.line('Grain_cut_%d_%d'%(side,j),[(side*15.2,8+j*3,-10),(side*15.2,14+j*3,-31),(side*15.2,20+j*3,-56)],.2,'wood_dark')
    for j in range(3):
        s.profile('Grip_cloth_band_%d'%j,[(3+j*2,-29-j*8),(35+j*2,-25-j*8),(37+j*2,-32-j*8),(5+j*2,-36-j*8)],33,'cloth',bevel=.5)
    guard(s,'Welded_triggerguard',[(-49,8),(-53,-12),(-41,-30),(-17,-31),(-3,-18),(-2,8)],[(-42,1),(-45,-11),(-36,-23),(-20,-24),(-10,-14),(-9,1)],10,'rust',smooth=1)
    semiauto_trigger(s,y=-20,z=11,width=7)
    external_hammer(s,24,43,'spur','steel_dark')
    s.profile('Crude_front_blade',[(-158,57),(-145,57),(-145,67),(-150,68)],4,'steel',bevel=.4)
    for side in (-1,1): s.box('Rear_sight_prong_%d'%side,(side*5,5,63),(6,9,7),'steel_dark',.5)
    s.profile('Salvaged_sideplate',[(-11,44),(12,48),(29,35),(25,19),(8,9),(-9,13)],2,'rust',x=-15.3,bevel=.6)
    screws(s,[(-5,35),(20,25)],17,r=3.2)
    screws(s,[(19,-7),(25,-57)],15.4,r=3)
    s.profile('Release_tab',[(-13,42),(-2,42),(2,34),(-11,31)],3,'steel',x=-17,bevel=.6)
    weld_seam(s,'Frame_top_weld',[(-14,-75,58),(-14,-67,58),(-14,-59,58),(-14,-51,58)])
    weld_seam(s,'Barrel_lug_weld',[(10,-140,31),(10,-132,31),(10,-124,31),(10,-116,31),(10,-108,31)])
    return note(w,ident,'Approximate 0.21 m long. Separate visual drum, crane, hammer and trigger; five capped face marks are decorative, not functional chambers.')


def build_all(api, only=None):
    constructors={
        'PipePistol': lambda: build_pipe(api),
        'ScrapRevolver': lambda: build_scrap(api),
        'Glock17': lambda: build_glock(api,False),
        'M1911': lambda: build_1911(api),
        'BerettaM9': lambda: build_beretta(api),
        'SmithWesson686': lambda: build_revolver(api,'SmithWesson686'),
        'Glock19': lambda: build_glock(api,True),
        'DesertEagle': lambda: build_desert_eagle(api),
        'FNFiveSeven': lambda: build_fiveseven(api),
        'ColtPython': lambda: build_revolver(api,'ColtPython'),
        'RugerSuperRedhawk': lambda: build_revolver(api,'RugerSuperRedhawk'),
        'SnubNoseRevolver': lambda: build_revolver(api,'SnubNoseRevolver'),
    }
    return [constructors[i]() for i in ROSTER if i in constructors and (only is None or i in only)]


def build_fiveseven(api):
    ident='FNFiveSeven'; w=api.weapon(ident,'FN Five-seveN','Pistol'); s=Shape(w)
    fp=[(-153,33),(35,33),(43,28),(49,24),(42,18),(31,16),(31,2),(44,-62),(39,-77),(4,-77),(-3,-68),(-10,-20),(-12,6),(-60,6),(-75,14),(-145,18),(-154,23)]
    s.profile('Moulded_high_frame',rounded(fp,2),29,'polymer',bevel=1.1)
    gp=[(-1,6),(24,8),(27,-2),(38,-61),(33,-70),(10,-70),(4,-61),(-3,-20),(-5,-5)]
    for side in (-1,1):
        s.profile('Moulded_side_panel_%d'%side,rounded(gp,2),1.8,'rubber',x=side*14.8,bevel=.8)
        # Distinct raised panel perimeter and characteristic large grip medallion, no logos.
        s.cyl('Plain_grip_medallion_%d'%side,(side*15.8,12,-18),(side*16.2,12,-18),6.5,'polymer',32)
    grip_texture(s,gp,16,spacing=4.3)
    # Tall polymer-covered slide with rounded/chamfered upper shoulder.
    section=[(-14.3,34),(14.3,34),(15,48),(13,58),(9,64),(-9,64),(-13,58),(-15,48)]
    extrude_section(s,'Polymer_slide_front',-158,-36,section,'polymer','slide',.8)
    extrude_section(s,'Polymer_slide_rear',-9,36,section,'polymer','slide',.8)
    s.box('Slide_port_bottom',(0,-22.5,42),(28,27,14),'polymer',.6,'slide')
    s.box('Slide_port_left',(-12.2,-22.5,49),(5,27,25),'polymer',.6,'slide')
    s.profile('Visible_chamber_hood',[(-35,50),(-10,50),(-10,60),(-35,60)],19,'steel_light',bevel=.6)
    # Front and back fluting are a recognisable Five-seveN feature.
    serrations(s,6,30,39,59,14.7,count=9,slant=3,mat='steel_dark')
    serrations(s,-145,-118,39,59,14.7,count=7,slant=3,mat='steel_dark')
    for side in (-1,1):
        s.profile('Slide_lower_moulded_seam_%d'%side,[(-113,35),(-39,35),(-39,38),(-113,38)],.3,'steel_dark',x=side*14.45,bevel=.1,part='slide')
    muzzle(s,-159,49,7.3,3.4,'steel')
    s.cyl('Lower_front_plug_visual',(0,-158.6,39),(0,-156,39),4,'steel_dark',24)
    guard(s,'Large_square_triggerguard',[(-65,10),(-67,-20),(-56,-35),(-20,-37),(-7,-24),(-8,9)],[(-57,3),(-59,-18),(-52,-27),(-23,-29),(-15,-21),(-16,3)],13,'polymer',smooth=1)
    for j in range(6): s.box('Guard_front_serration_%d'%j,(0,-66,-3-j*3),(13,1.2,1),'rubber',.15)
    semiauto_trigger(s,y=-24,z=10,width=8)
    # Light controls differentiate the polymer-covered slide from black-metal service pistols.
    for side in (-1,1):
        s.profile('Ambidextrous_safety_%d'%side,[(-42,21),(-22,21),(-19,17),(-25,13),(-42,15)],2.5,'steel_light',x=side*15.4,bevel=.7)
    s.profile('Slide_stop',[(0,28),(22,28),(25,24),(5,22)],2.1,'steel_dark',x=-15.5,bevel=.6)
    s.box('Takedown_control',(-15.5,-68,25),(2,12,8),'steel_light',.8)
    s.profile('Magazine_release',[(-7,6),(0,6),(3,-2),(-4,-5),(-8,-1)],2,'steel_light',x=-15.7,bevel=.6)
    screws(s,[(13,23)],15.4,r=1.6)
    # Fixed moulded dustcover slots, not modular accessories.
    for j in range(3): s.box('Integral_dustcover_slot_%d'%j,(0,-126+j*15,18),(22,3,1.2),'steel_dark',.2)
    sights(s,-146,24,64)
    s.box('Rear_sight_adjustable_housing',(0,22,65),(22,15,3),'steel_dark',.6,'slide')
    s.profile('Magazine_body',[(2,-4),(25,-3),(35,-71),(9,-74)],23,'polymer',bevel=.6,part='magazine')
    s.profile('Magazine_baseplate',[(1,-73),(41,-72),(42,-78),(5,-80)],33,'polymer',bevel=1,part='magazine')
    s.pivot('slide',(0,0,49),'Y','translation'); s.pivot('magazine',(0,20,-73),'Z','translation')
    return note(w,ident,'Full-size original-family silhouette, all black fixed configuration. Tall sculpted polymer slide, light external controls and long textured grip; no external hammer.')


def build_desert_eagle(api):
    ident='DesertEagle'; w=api.weapon(ident,'Desert Eagle','Pistol'); s=Shape(w)
    # Massive angular silhouette with a fixed front barrel shell and separate short rear slide.
    fp=[(-214,38),(-64,38),(-52,43),(30,43),(39,36),(48,32),(45,26),(30,22),(28,9),(54,-65),(49,-79),(7,-80),(-5,-69),(-15,-26),(-17,2),(-67,6),(-81,18),(-214,25)]
    s.profile('Heavy_frame',rounded(fp,1),34,'steel',bevel=1.1)
    fixedsection=[(-16,44),(16,44),(16,62),(11,78),(7,82),(-7,82),(-11,78),(-16,62)]
    extrude_section(s,'Fixed_polygonal_barrel_shell',-221,-69,fixedsection,'steel_light','fixed',.85)
    # Narrow raised dorsal flat belongs to the one fixed shell, no accessory rail set.
    s.profile('Fixed_barrel_dorsal_flat',[(-211,81),(-78,81),(-78,84),(-211,84)],9,'steel',bevel=.5)
    for side in (-1,1):
        s.profile('Barrel_side_flat_%d'%side,[(-207,50),(-84,50),(-83,60),(-208,60)],.4,'steel',x=side*16.1,bevel=.45)
    rearsection=[(-17,41),(17,41),(17,62),(13,75),(8,81),(-8,81),(-13,75),(-17,62)]
    extrude_section(s,'Short_slide_rear',-36,34,rearsection,'steel','slide',.8)
    # Angular ejection opening between front block and rear slide, with a large bright exterior hood.
    for side in (-1,1):
        s.profile('Slide_forward_rail_%d'%side,[(-77,41),(-35,41),(-35,62),(-49,59),(-77,57)],5,'steel',x=side*14.5,bevel=.7,part='slide')
    s.box('Slide_lower_port_bridge',(0,-54,49.5),(29,40,13),'steel',.5,'slide')
    s.profile('Visible_large_chamber_hood',[(-67,55),(-37,55),(-37,76),(-65,76)],23,'steel_dark',bevel=.9)
    serrations(s,5,29,45,70,17.2,count=10,slant=5,mat='steel_dark')
    muzzle(s,-222,63,10.2,6.6,'steel')
    # Front face trim gives the octagonal shroud a visible chamfered muzzle boundary.
    s.tube('Muzzle_trim_ring',(0,-222.1,63),(0,-220.6,63),11.4,10.1,'steel_light',40)
    s.cyl('Underbarrel_face_recess',(0,-215,34),(0,-213,34),4.4,'steel_dark',24)
    gp=[(-3,17),(23,20),(29,11),(47,-62),(41,-71),(10,-71),(2,-62),(-9,-24),(-10,-4)]
    for side in (-1,1):
        s.profile('Wraparound_grip_panel_%d'%side,rounded(gp,2),4,'rubber',x=side*17.1,bevel=1.3)
        s.profile('Grip_panel_border_%d'%side,rounded([(1,9),(19,12),(23,6),(41,-59),(36,-64),(14,-65),(8,-57),(-3,-23),(-5,-5)],1),.6,'polymer',x=side*19.2,bevel=.5)
    grip_texture(s,[(3,6),(18,9),(21,3),(38,-56),(34,-61),(16,-62),(10,-55),(-1,-22),(-3,-5)],19.7,spacing=4.7)
    screws(s,[(14,-7),(28,-54)],20,r=2.7)
    # Heavy square/oval guard with a large true opening.
    guard(s,'Oversize_triggerguard',[(-74,14),(-75,-19),(-60,-39),(-24,-41),(-9,-26),(-12,15)],[(-64,5),(-65,-16),(-56,-30),(-28,-32),(-19,-22),(-21,5)],16,'steel',smooth=1)
    semiauto_trigger(s,y=-30,z=17,width=11)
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
    return note(w,ident,'Fixed 6-inch-class visual silhouette. Short rear slide separated from fixed polygonal barrel shell; oversized grip and guard; no optional components.')
