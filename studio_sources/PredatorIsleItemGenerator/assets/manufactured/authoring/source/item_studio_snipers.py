"""Predator Isle sniper rifle external realism revisions.
Exterior game-art meshes only; no functional internal construction.
World convention: metres, right +X, forward -Y, up +Z.
The assembly lead executes build_all(api), owns UV / export / validation.
"""
import math
import bpy
from mathutils import Vector

TAU = math.tau

# Geometry helpers deliberately describe curved silhouettes, not stock cube kits.
def _signed_pow(v, p):
    return math.copysign(abs(v)**p, v)

def _interp_sections(sections, subdivisions=4):
    """Bounded C1 external furniture curves; no faceted station transitions."""
    def tangent(i,k):
        if i==0:return sections[1][k]-sections[0][k]
        if i==len(sections)-1:return sections[-1][k]-sections[-2][k]
        a=sections[i][k]-sections[i-1][k];b=sections[i+1][k]-sections[i][k]
        return 0 if a*b<=0 else 2*a*b/(a+b)
    out=[]
    for i,(a,b) in enumerate(zip(sections,sections[1:])):
        for j in range(subdivisions):
            t=j/subdivisions;v=[a[0]*(1-t)+b[0]*t]
            for k in range(1,len(a)):
                q=(2*t**3-3*t*t+1)*a[k]+(t**3-2*t*t+t)*tangent(i,k)+(-2*t**3+3*t*t)*b[k]+(t**3-t*t)*tangent(i+1,k)
                v.append(max(min(a[k],b[k]),min(max(a[k],b[k]),q)))
            out.append(tuple(v))
    return out+[tuple(sections[-1])]

def _rounded_contour(points,fraction=.18,steps=4):
    out=[]
    for i,p in enumerate(points):
        a=points[i-1];b=points[(i+1)%len(points)]
        q=tuple(p[k]+(a[k]-p[k])*fraction for k in range(2));r=tuple(p[k]+(b[k]-p[k])*fraction for k in range(2))
        for j in range(steps+1):
            t=j/steps;out.append(tuple((1-t)**2*q[k]+2*(1-t)*t*p[k]+t*t*r[k]for k in range(2)))
    return out

def _loft(sections, sides=24, subdivisions=3, exponent=.45):
    # section = (y, half width, bottom z, top z); softened superellipse section.
    ss=_interp_sections(sections,subdivisions)
    vs=[]; fs=[]
    for y,w,b,t in ss:
        mid=(b+t)/2; h=(t-b)/2
        for k in range(sides):
            ang=TAU*k/sides
            vs.append((w*_signed_pow(math.cos(ang),exponent),y,mid+h*_signed_pow(math.sin(ang),exponent)))
    for j in range(len(ss)-1):
        for k in range(sides):
            n=(k+1)%sides; a=j*sides+k; b=j*sides+n
            fs.append((a,b,b+sides,a+sides))
    fs.extend([tuple(reversed(range(sides))),tuple((len(ss)-1)*sides+k for k in range(sides))])
    return vs,fs

def _lathe_y(profile, z=0.055, x=0, sides=40, cap=True):
    # profile points (y, exterior radius); includes nonfunctional muzzle visual wells.
    vs=[]; fs=[]
    for y,r in profile:
        for k in range(sides):
            a=TAU*k/sides
            vs.append((x+r*math.cos(a),y,z+r*math.sin(a)))
    for j in range(len(profile)-1):
        for k in range(sides):
            n=(k+1)%sides
            fs.append((j*sides+k,j*sides+n,(j+1)*sides+n,(j+1)*sides+k))
    if cap:
        fs.extend([tuple(reversed(range(sides))),tuple((len(profile)-1)*sides+k for k in range(sides))])
    return vs,fs

def _prism(poly, width, x=0):
    # polygon in (y,z), extruded through X; edges are softened by the mesh helper.
    n=len(poly); vs=[(x+sx*width/2,y,z) for sx in [-1,1] for y,z in poly]
    fs=[tuple(reversed(range(n))),tuple(range(n,2*n))]
    fs.extend((i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n))
    return vs,fs

def _catmull(points, closed=False, steps=4):
    ps=[Vector(p) for p in points]; out=[]; n=len(ps)
    for i in range(n if closed else n-1):
        p0=ps[(i-1)%n] if closed or i>0 else ps[0]
        p1=ps[i]; p2=ps[(i+1)%n]
        p3=ps[(i+2)%n] if closed or i+2<n else ps[-1]
        for j in range(steps):
            t=j/steps
            out.append((2*p1+(-p0+p2)*t+(2*p0-5*p1+4*p2-p3)*t*t+(-p0+3*p1-3*p2+p3)*t*t*t)*.5)
    if not closed: out.append(ps[-1])
    return out

def _sweep(points, width=.008, depth=.003, sides=8, closed=False, steps=4):
    ps=_catmull(points,closed,steps); vs=[]; fs=[]; n=len(ps)
    for j,p in enumerate(ps):
        v=(ps[(j+1)%n]-ps[(j-1)%n]) if closed else (ps[min(j+1,n-1)]-ps[max(j-1,0)])
        v.normalize(); side=Vector((1,0,0)); normal=v.cross(side).normalized()
        if abs(v.x)>.95: side=Vector((0,1,0)); normal=v.cross(side).normalized()
        side=normal.cross(v).normalized()
        for k in range(sides):
            a=TAU*k/sides
            q=p+side*(width*.5*math.cos(a))+normal*(depth*.5*math.sin(a))
            vs.append(tuple(q))
    for j in range(n if closed else n-1):
        for k in range(sides):
            a=j*sides+k; b=j*sides+(k+1)%sides
            c=((j+1)%n)*sides+(k+1)%sides; d=((j+1)%n)*sides+k
            fs.append((a,b,c,d))
    if not closed: fs.extend([tuple(reversed(range(sides))),tuple((n-1)*sides+k for k in range(sides))])
    return vs,fs

def _ellipsoid(center, radii, rings=12, sides=24):
    # Single welded pole vertices + proper triangle fans: no tiny/degenerate cap rings.
    vs=[(center[0],center[1],center[2]-radii[2])];fs=[]
    for j in range(1,rings):
        p=-math.pi/2+math.pi*j/rings
        for k in range(sides):
            a=TAU*k/sides
            vs.append((center[0]+radii[0]*math.cos(p)*math.cos(a),center[1]+radii[1]*math.cos(p)*math.sin(a),center[2]+radii[2]*math.sin(p)))
    top=len(vs);vs.append((center[0],center[1],center[2]+radii[2]))
    for k in range(sides):
        fs.append((0,1+(k+1)%sides,1+k))
    for j in range(rings-2):
        a=1+j*sides;b=a+sides
        for k in range(sides):
            n=(k+1)%sides;fs.append((a+k,a+n,b+n,b+k))
    last=1+(rings-2)*sides
    for k in range(sides):fs.append((last+k,last+(k+1)%sides,top))
    return vs,fs

def _transform(geo, translate=(0,0,0), scale=(1,1,1)):
    vs,fs=geo
    return [(x*scale[0]+translate[0],y*scale[1]+translate[1],z*scale[2]+translate[2]) for x,y,z in vs],fs

def _ring_y(y,z,outer,inner,width=.006,x=0,sides=32):
    return _lathe_y([(y+width/2,outer),(y-width/2,outer),(y-width/2,inner),(y+width/2,inner),(y+width/2,outer)],z,x,sides,False)

# Public build implementation is appended below once shared API is established.

def _add(w,name,geo,mat='steel',part='fixed',bevel=0,smooth=True):
    return w.mesh(name,geo[0],geo[1],mat=mat,part=part,bevel=bevel,smooth=smooth)

def _stock(w,name,sections,mat='wood',part='fixed',sides=28,exponent=.45):
    return _add(w,name,_loft(sections,sides,4,exponent),mat,part)

def _metal(w,name,poly,width,mat='blued',part='fixed',x=0,bevel=.0007):
    return _add(w,name,_prism(poly,width,x),mat,part,bevel)

def _sweep_add(w,name,pts,width=.008,depth=.004,mat='blued',part='fixed',closed=False,steps=5):
    return _add(w,name,_sweep(pts,width,depth,8,closed,steps),mat,part)

def _front_prism(poly,depth,y):
    n=len(poly); vs=[(x,y+dy*depth/2,z) for dy in [-1,1] for x,z in poly]
    fs=[tuple(reversed(range(n))),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
    return vs,fs

def _screw(w,name,x,y,z,r=.003,mat='steel_light',part='fixed'):
    sign=1 if x>=0 else -1
    w.cylinder(name+' head',(x-sign*.0004,y,z),(x+sign*.0008,y,z),r,mat,16,part)
    w.box(name+' slot',(x+sign*.00085,y,z),(.0003,r*1.35,.00055),'steel_dark',.00012,part)

def _barrel(w,yback,yfront,rback=.014,rfront=.0095,z=.055,mat='blued',part='fixed',name='Tapered barrel',octagonal=False):
    # Only a shallow dark muzzle well is represented; no rifling/chamber/internal mechanism.
    d=yback-yfront
    profile=[(yback,rback*.96),(yback-.003,rback),(yback-d*.09,rback),(yback-d*.15,rback*.9),(yfront+.016,rfront),(yfront+.002,rfront),(yfront,rfront*.94),(yfront,rfront*.56),(yfront+.008,rfront*.56)]
    obj=_add(w,name,_lathe_y(profile,z,sides=8 if octagonal else 40),mat,part)
    _add(w,name+' shadow well',_lathe_y([(yfront+.008,rfront*.56),(yfront+.009,rfront*.56)],z,sides=32),'steel_dark',part)
    return obj

def _buttpad(w,y,bot,top,width,mat='rubber',name='Shaped butt plate',part='fixed'):
    _stock(w,name,[(y-.006,width*.98,bot+.002,top-.002),(y,width,bot,top),(y+.006,width*.98,bot+.002,top-.002)],mat,part,24,.68)
    # Three understated molded horizontal lines visible on the butt end.
    if mat=='rubber':
        for i in range(1,5):
            z=bot+(top-bot)*i/5
            _sweep_add(w,'Butt pad rib '+str(i),[(-width*.72,y+.006,z),(0,y+.007,z),(width*.72,y+.006,z)],.0011,.0008,'polymer',part,steps=2)

def _irons(w,rear_y,front_y,base=.055,style='open',part='fixed'):
    _metal(w,'Fixed rear sight ramp',[(rear_y+.022,base+.011),(rear_y-.020,base+.011),(rear_y-.014,base+.019),(rear_y+.012,base+.021)],.018,'blued',part)
    if style=='aperture':
        # Aperture set in an upright bracket with true central opening.
        _metal(w,'Rear aperture upright',[(rear_y+.003,base+.018),(rear_y-.003,base+.018),(rear_y-.003,base+.040),(rear_y+.003,base+.040)],.018,'blued',part)
        _add(w,'Rear aperture ring',_ring_y(rear_y,base+.044,.008,.0034,.004), 'blued',part)
    else:
        z=base+.024
        # A genuine V-notch / semi-buckhorn silhouette across X, extruded in Y.
        poly=[(-.013,z-.007),(-.013,z+.009),(-.008,z+.008),(-.006,z+.002),(-.003,z+.001),(0,z-.003),(.003,z+.001),(.006,z+.002),(.008,z+.008),(.013,z+.009),(.013,z-.007)]
        _add(w,'Notched rear sight',_front_prism(poly,.004,rear_y-.008),'blued',part,.00035)
    _metal(w,'Fixed front sight ramp',[(front_y+.022,base+.007),(front_y-.014,base+.007),(front_y-.010,base+.020),(front_y+.008,base+.021)],.012,'blued',part)
    _metal(w,'Front blade',[(front_y+.004,base+.019),(front_y-.005,base+.019),(front_y-.005,base+.033),(front_y+.002,base+.034)],.0032,'steel_dark',part,.0002)
    if style in ('aperture','protected'):
        for x in [-.010,.010]:
            _metal(w,'Front sight protective ear',[(front_y+.008,base+.017),(front_y-.010,base+.017),(front_y-.010,base+.041),(front_y-.004,base+.043),(front_y+.008,base+.034)],.0023,'blued',part,x=x,bevel=.0004)
    else:
        _add(w,'Front sight bead',_ellipsoid((0,front_y-.004,base+.033),(.002,.0018,.002),6,12),'brass',part)

def _trigger(w,y=.037,z=-.020,part='Trigger',mat='steel_light'):
    _sweep_add(w,'Curved trigger shoe',[(0,y,z),(0,y-.005,z-.009),(0,y-.004,z-.021),(0,y+.002,z-.029),(0,y+.006,z-.029)],.0058,.0035,mat,part)
    w.pivot(part,(0,y,z),'X','rotation')

def _guard(w,y=.025,z=-.020,length=.075,depth=.046,part='fixed',mat='blued'):
    pts=[(0,y+length*.48,z),(0,y+length*.58,z-depth*.35),(0,y+length*.43,z-depth*.88),(0,y,z-depth),(0,y-length*.48,z-depth*.84),(0,y-length*.58,z-depth*.33),(0,y-length*.44,z)]
    _sweep_add(w,'Rounded trigger guard',pts,.010,.004,mat,part,False,5)


def _bolt(w,y=.035,z=.058,receiver_end=-.105,part='Bolt',bent=True,steel='steel_light'):
    _add(w,'Visible bolt sleeve',_lathe_y([(y+.014,.012),(y+.008,.013),(receiver_end,.013),(receiver_end-.008,.012)],z,sides=32),steel,part)
    _add(w,'Bolt shroud',_lathe_y([(y+.040,.010),(y+.035,.014),(y+.012,.014),(y+.009,.012)],z,sides=28),'blued',part)
    pts=[(.012,y+.008,z),(.027,y+.008,z-.001),(.040,y+.013,z-.016),(.046,y+.019,z-.029)] if bent else [(.012,y,z),(.030,y,z),(.049,y,z-.003)]
    _sweep_add(w,'Forged bolt handle',pts,.009,.009,'steel',part,steps=4)
    _add(w,'Bolt handle pear knob',_ellipsoid(pts[-1],(.012,.010,.012),10,20),'blued',part)
    w.pivot(part,(0,y,z),'Y','translation')


def _receiver(w,back=.060,front=-.130,z=.055,width=.025,mat='blued',port=True):
    # A shaped steel action body and recessed right-side port; external visuals only.
    _stock(w,'Rounded receiver shell',[(back,width*.75,z-.016,z+.013),(back-.012,width,z-.022,z+.018),(front+.012,width,z-.022,z+.018),(front,width*.92,z-.019,z+.017)],mat,sides=24,exponent=.48)
    if port:
        # Dark inset and metal lip are laid into the right side, not a full functional opening.
        p=[(back-.024,z+.009),(front+.025,z+.009),(front+.020,z-.008),(back-.018,z-.009)]
        _metal(w,'Ejection port recessed shadow',p,.0012,'steel_dark',x=width+.0005,bevel=.0006)
        for zz in [z+.010,z-.010]:
            _sweep_add(w,'Ejection port edge',[(width+.001,back-.025,zz),(width+.001,front+.026,zz)],.0017,.0017,'steel_light',steps=2)
        _metal(w,'Inset visible bolt glint',[(back-.028,z+.004),(front+.033,z+.004),(front+.033,z-.005),(back-.028,z-.005)],.0010,'steel_light',x=width+.0013,bevel=.0003)


def _sling_stud(w,name,y,z):
    w.cylinder(name+' stud',(0,y,z+.004),(0,y,z-.003),.0025,'steel_dark',12)
    _sweep_add(w,name+' loop',[(-.009,y,z-.005),(-.010,y,z-.013),(0,y,z-.015),(.010,y,z-.013),(.009,y,z-.005)],.002,.002,'steel_dark',closed=False,steps=3)


def build_survival(api):
    w=api.weapon('SingleShotSurvivalRifle','Handmade Single-shot Survival Rifle','Historical & Hunting Rifles')
    # Narrow rough-hewn stock with a worn sloping comb, not a military production silhouette.
    _stock(w,'Hand shaped salvage stock',[(.405,.025,-.119,.008),(.392,.028,-.120,.011),(.315,.025,-.096,.013),(.242,.021,-.071,.010),(.193,.017,-.052,.011),(.143,.016,-.044,.016),(.089,.021,-.040,.030),(.036,.022,-.033,.035),(-.030,.020,-.029,.029),(-.082,.018,-.022,.021)],'wood_dark',sides=24,exponent=.56)
    _buttpad(w,.405,-.119,.008,.025,'steel_dark')
    _stock(w,'Short uneven foregrip',[(-.065,.018,-.027,.025),(-.102,.023,-.035,.029),(-.166,.025,-.035,.031),(-.231,.022,-.029,.028),(-.255,.018,-.019,.022)],'wood',sides=24)
    _receiver(w,.077,-.136,.049,.023,'steel',True)
    _barrel(w,-.126,-.535,.016,.009,.049,'steel_dark')
    _add(w,'Salvaged breech collar',_lathe_y([(-.125,.018),(-.148,.018),(-.151,.015)],.049,sides=32),'steel')
    for y in [-.113,-.224]:
        _stock(w,'Hand bent retaining strap',[(y+.006,.025,-.035,.034),(y-.006,.025,-.035,.034)],'steel_dark',sides=20)
        _screw(w,'Strap fastening',.026,y,-.006,.0038,'steel')
    # Irregular external weld accents are aesthetic only.
    for j in range(7):
        a=TAU*j/7
        _add(w,'Breech collar exterior weld '+str(j),_ellipsoid((.018*math.cos(a),-.144,.049+.018*math.sin(a)),(.002,.0033,.002),6,10),'rust')
    _bolt(w,.040,.050,-.112,'Bolt',False,'steel')
    _guard(w,.055,-.035,.070,.041,mat='steel_dark');_trigger(w,.052,-.034,mat='steel')
    _irons(w,-.103,-.502,.049,'open')
    for y,z in [(.342,-.055),(.108,-.007),(-.050,-.004)]:_screw(w,'Mismatched stock fastener',.023,y,z,.0041,'steel')
    # Stock patches/strapping are part of the fixed handmade visual, never modular options.
    _metal(w,'Stock repair plate',[(.306,-.048),(.245,-.027),(.232,-.054),(.299,-.080)],.0015,'steel_dark',x=.024,bevel=.0012)
    for y,z in [(.291,-.058),(.249,-.046)]:_screw(w,'Patch rivet',.025,y,z,.0028,'rust')
    return w.finish(notes='Approx 0.95 m overall. Fictional rough handmade single-shot silhouette: salvaged steel, shaped wood, repaired stock, fixed open irons. Exterior visual prop, not a viable construction design. Bolt and trigger are separate visual animation meshes.')


def build_musket(api):
    w=api.weapon('Musket','Long Land Flintlock Musket','Historical & Hunting Rifles')
    _stock(w,'Long walnut musket stock',[(.465,.027,-.155,-.005),(.448,.030,-.153,.003),(.362,.028,-.114,.021),(.280,.023,-.078,.034),(.201,.018,-.045,.039),(.123,.019,-.033,.042),(.040,.026,-.035,.044),(-.100,.026,-.028,.044),(-.250,.023,-.021,.041),(-.460,.020,-.015,.038),(-.690,.018,-.009,.035),(-.904,.015,-.004,.031),(-.984,.012,.005,.030)],'wood',sides=28,exponent=.72)
    _barrel(w,.040,-1.016,.020,.0135,.053,'steel',name='Long round musket barrel')
    _buttpad(w,.464,-.153,-.003,.029,'brass',name='Brass musket buttplate')
    # Musket brass triggerguard has elongated tangs and wide rounded bow.
    _guard(w,.057,-.033,.095,.053,mat='brass');_trigger(w,.058,-.034,'Trigger','steel')
    _metal(w,'Long trigger guard rear tang',[(.197,-.054),(.078,-.031),(.060,-.037),(.188,-.061)],.013,'brass',bevel=.001)
    _metal(w,'Lock plate',[(.125,.042),(.105,.056),(-.060,.056),(-.101,.038),(-.079,.010),(.074,.002),(.119,.014)],.005,'steel',x=.026,bevel=.002)
    # Flintlock cock is a separate exterior hammer silhouette with a distinct jaw and flint.
    _metal(w,'Flint cock swan neck',[(.045,.029),(.068,.035),(.072,.052),(.056,.076),(.060,.097),(.042,.113),(.023,.105),(.034,.088),(.038,.070),(.024,.054),(.026,.037)],.009,'steel','Hammer',x=.035,bevel=.0012)
    _metal(w,'Cock upper jaw',[(.025,.108),(-.001,.111),(-.005,.104),(.029,.099)],.014,'steel','Hammer',x=.036)
    _metal(w,'Visible flint',[(.009,.108),(-.014,.105),(-.015,.096),(.011,.095)],.016,'steel_dark','Hammer',x=.036,bevel=.0004)
    _screw(w,'Cock jaw screw',.044,.016,.112,.003,'steel','Hammer')
    w.pivot('Hammer',(.034,.047,.040),'X','rotation')
    _metal(w,'Closed frizzen external face',[(-.044,.050),(-.057,.046),(-.070,.074),(-.062,.101),(-.052,.101),(-.053,.072)],.014,'steel',x=.031,bevel=.0014)
    _add(w,'Pan exterior contour',_ellipsoid((.036,-.047,.049),(.016,.022,.009),8,16),'steel')
    _sweep_add(w,'Frizzen spring visible edge',[(.033,-.088,.031),(.036,-.066,.025),(.037,-.047,.032),(.034,-.050,.044)],.005,.004,'steel',steps=5)
    for y,z in [(.089,.027),(-.072,.029)]:_screw(w,'Lock screw',.030,y,z,.004,'steel')
    _metal(w,'Opposite side plate',[(.105,.035),(.085,.046),(-.068,.043),(-.079,.029),(-.046,.024),(.070,.021)],.003,'brass',x=-.027,bevel=.0014)
    # External ramrod visual and brass thimbles under the full-length forestock.
    _add(w,'Ramrod exterior',_lathe_y([(-.166,.0027),(-.900,.0027),(-.963,.0044),(-.986,.0044)],-.013,sides=20),'steel')
    for i,y in enumerate([-.263,-.492,-.741,-.912]):
        _add(w,'Brass ramrod thimble '+str(i),_lathe_y([(y+.015,.006),(y-.015,.006)],-.012,sides=24),'brass')
    _metal(w,'Front sight lug',[(-.956,.066),(-.976,.066),(-.976,.076),(-.958,.076)],.005,'steel',bevel=.0005)
    _metal(w,'Plain rear barrel tang',[(.102,.057),(.029,.070),(.018,.066),(.097,.051)],.011,'steel')
    for y in [-.308,-.589,-.858]:_screw(w,'Forestock retaining pin',.019,y,.014,.0024,'brass')
    _sling_stud(w,'Front sling swivel',-.395,-.022)
    return w.finish(notes='Approx 1.49 m overall. Brown Bess / Long Land Pattern-inspired exterior, using National Army Museum NAM.1974-03-130-1 as historical visual reference. Long full wood stock, brass furniture, ramrod, external flintlock. No bayonet, optic or suppressor. Simplified art geometry, not an exact replica or functioning mechanism.')


def build_hunting_bolt(api):
    w=api.weapon('BoltActionHuntingRifle','Walnut Bolt-action Hunting Rifle','Historical & Hunting Rifles')
    _stock(w,'Sculpted sporter walnut stock',[(.438,.029,-.130,.019),(.425,.032,-.129,.025),(.346,.029,-.106,.034),(.270,.024,-.080,.035),(.222,.019,-.052,.024),(.191,.018,-.060,.022),(.174,.022,-.078,.019),(.140,.025,-.079,.025),(.113,.025,-.053,.032),(.072,.026,-.032,.041),(-.044,.027,-.035,.038),(-.131,.027,-.036,.034),(-.208,.026,-.031,.031),(-.296,.023,-.020,.028),(-.350,.018,-.008,.023),(-.362,.012,.002,.019)],'wood',sides=32,exponent=.72)
    _buttpad(w,.438,-.130,.020,.030)
    _receiver(w,.078,-.159,.055,.026,'blued',True)
    _barrel(w,-.137,-.654,.0165,.009,.055,'blued')
    _bolt(w,.045,.061,-.134,'Bolt',True)
    _guard(w,.065,-.036,.081,.050);_trigger(w,.063,-.035)
    _metal(w,'Flush magazine floorplate',[(.015,-.037),(-.110,-.037),(-.116,-.043),(.012,-.043)],.036,'blued',bevel=.0012)
    _irons(w,-.179,-.617,.055,'open')
    _sling_stud(w,'Rear sling stud',.353,-.108);_sling_stud(w,'Forearm sling stud',-.283,-.021)
    _metal(w,'Safety thumb tab',[(.095,.063),(.073,.067),(.069,.071),(.094,.071)],.007,'steel',x=.019,bevel=.001)
    for x in [-.024,.024]:
        # Fine shallow inset checkering fields; shared wood texture supplies grain.
        _metal(w,'Grip checkering field',[(.209,-.043),(.187,-.064),(.152,-.066),(.142,-.041),(.177,-.021)],.0008,'wood_dark',x=x,bevel=.002)
        _metal(w,'Forearm checkering field',[(-.163,-.014),(-.273,-.007),(-.299,.009),(-.183,.016)],.0008,'wood_dark',x=x,bevel=.002)
    for y,z in [(.080,-.030),(-.118,-.034)]:_screw(w,'Action screw',.026,y,z,.003,'blued')
    return w.finish(notes='Approx 1.10 m overall. Generic classic walnut sporter bolt rifle, fixed open iron sights and internal-magazine floorplate. Original art silhouette rather than a specific make. Shaped comb, pistol wrist, tapered forearm and barrel; separate visible bolt and trigger.')


def build_lee_enfield(api):
    w=api.weapon('LeeEnfield','Lee-Enfield No.4-style Rifle','Historical & Hunting Rifles')
    _stock(w,'Lee Enfield rear buttstock',[(.425,.029,-.135,.009),(.412,.031,-.134,.015),(.326,.027,-.099,.022),(.242,.022,-.064,.025),(.199,.018,-.039,.025),(.163,.019,-.037,.029),(.138,.023,-.041,.035),(.112,.025,-.037,.035)],'wood_dark',sides=28)
    _buttpad(w,.425,-.134,.012,.029,'brass')
    _stock(w,'Full length lower forestock',[(.113,.025,-.037,.037),(.059,.028,-.036,.043),(-.055,.028,-.038,.040),(-.165,.027,-.029,.041),(-.313,.023,-.020,.039),(-.478,.021,-.012,.036),(-.570,.019,-.005,.033),(-.602,.017,.004,.030)],'wood',sides=28)
    _receiver(w,.107,-.136,.059,.026,'blued',True)
    _barrel(w,-.112,-.706,.016,.0105,.059,'blued')
    _stock(w,'Rear upper handguard',[(-.150,.022,.040,.076),(-.196,.023,.040,.075),(-.320,.021,.038,.073),(-.359,.020,.037,.070)],'wood_dark',sides=24,exponent=.8)
    _stock(w,'Front upper handguard',[(-.371,.020,.036,.070),(-.474,.019,.034,.068),(-.563,.017,.033,.065),(-.600,.016,.031,.060)],'wood_dark',sides=24,exponent=.8)
    for y in [-.351,-.594]:
        _stock(w,'Forestock steel band',[(y+.006,.022,-.010,.073),(y-.006,.022,-.010,.073)],'blued',sides=24,exponent=.75)
        _screw(w,'Band screw',.023,y,.003,.0032,'steel')
    _bolt(w,.072,.063,-.113,'Bolt',True)
    _metal(w,'Charger bridge left',[(.042,.068),(.022,.068),(.022,.089),(.042,.089)],.006,'blued',x=-.022)
    _metal(w,'Charger bridge right',[(.042,.068),(.022,.068),(.022,.089),(.042,.089)],.006,'blued',x=.022)
    w.box('Charger bridge crown',(0,.032,.089),(.049,.021,.006),'blued',.001)
    _metal(w,'Ten round magazine exterior',[(.011,-.027),(-.091,-.027),(-.091,-.103),(-.073,-.116),(-.014,-.115),(.004,-.097)],.038,'blued','Magazine',bevel=.003)
    _metal(w,'Magazine base seam',[(-.091,-.102),(-.073,-.116),(-.014,-.115),(.004,-.098),(.004,-.105),(-.014,-.122),(-.075,-.122),(-.097,-.107)],.041,'steel_dark','Magazine',bevel=.001)
    w.pivot('Magazine',(0,-.042,-.031),'Z','translation')
    for x in [-.0196,.0196]:
        for y in [-.024,-.068]:
            _metal(w,'Magazine pressed flute',[(y+.003,-.047),(y-.002,-.046),(y-.003,-.100),(y+.003,-.100)],.0008,'steel_dark','Magazine',x=x,bevel=.0007)
    _guard(w,.067,-.035,.073,.046);_trigger(w,.064,-.034)
    _irons(w,.091,-.666,.059,'aperture')
    _metal(w,'No4 rear sight folded leaf',[(.099,.080),(.072,.080),(.046,.087),(.096,.088)],.018,'blued',bevel=.0005)
    _metal(w,'Left safety catch',[(.127,.047),(.103,.060),(.092,.054),(.107,.039),(.127,.036)],.004,'blued',x=-.028,bevel=.001)
    for y,z in [(.134,.013),(-.128,.018)]:_screw(w,'Stock bedding screw',.026,y,z,.004,'steel')
    _sling_stud(w,'Butt sling swivel',.332,-.100);_sling_stud(w,'Middle band sling swivel',-.351,-.017)
    return w.finish(notes='Approx 1.14 m overall. No.4 Mk I-style external configuration based on National Army Museum NAM.1982-04-759-4: full wood handguards, protruding muzzle, rear aperture, detachable box magazine. Fixed iron-only configuration; no bayonet or scope. Bolt, trigger and magazine are separate visual animation meshes.')


def build_winchester(api):
    w=api.weapon('WinchesterLeverActionRifle','Winchester Model 94-style Lever Rifle','Historical & Hunting Rifles')
    _stock(w,'Straight grip walnut buttstock',[(.388,.026,-.112,.023),(.376,.029,-.113,.029),(.330,.028,-.100,.031),(.296,.026,-.085,.029),(.243,.022,-.061,.019),(.205,.019,-.043,.013),(.163,.017,-.029,.018),(.123,.017,-.025,.024),(.088,.020,-.024,.032),(.060,.023,-.022,.038)],'wood',sides=32)
    _buttpad(w,.388,-.113,.025,.027,'polymer')
    out=[(.058,.059),(-.091,.059),(-.111,.044),(-.111,-.010),(-.096,-.023),(.047,-.023),(.066,-.007),(.066,.041)]
    hole=[(-.016,.035),(-.073,.035),(-.083,.029),(-.082,.018),(-.074,.013),(-.018,.013),(-.011,.019),(-.011,.029)]
    receiver=_add(w,'Contoured receiver with recessed loading gate',_recessed_prism(out,hole,.042,.0035),'blued',bevel=.0012)
    receiver.data.materials.append(w.api.materials['steel_dark'])
    for face in receiver.data.polygons:
        if abs(face.center.x-.0175)<.00025 and face.normal.x>.5:
            face.material_index=1
    _barrel(w,-.108,-.576,.015,.010,.056,'blued')
    _add(w,'Full length tubular magazine',_lathe_y([(-.116,.011),(-.551,.011),(-.561,.0105),(-.563,.0085)],.027,sides=32),'blued')
    _stock(w,'Rifle style walnut forearm',[(-.112,.025,-.013,.049),(-.145,.028,-.021,.051),(-.211,.026,-.021,.049),(-.288,.024,-.018,.047),(-.335,.022,-.010,.045)],'wood',sides=28)
    _stock(w,'Blued forearm cap',[(-.334,.024,-.011,.047),(-.346,.024,-.011,.047)],'blued',sides=24)
    _add(w,'Magazine barrel retaining collar',_lathe_y([(-.521,.013),(-.531,.013)],.027,sides=24),'blued')
    _metal(w,'Top bolt exterior',[(.054,.057),(-.087,.057),(-.090,.063),(.049,.063)],.023,'steel','Bolt',bevel=.0004)
    w.pivot('Bolt',(0,.055,.063),'Y','translation')
    # Distinct true open loop: separate moving lever with contoured finger bow.
    _sweep_add(w,'Operating lever loop',[(0,-.047,-.025),(0,-.055,-.051),(0,-.028,-.076),(0,.021,-.083),(0,.083,-.076),(0,.104,-.054),(0,.087,-.030),(0,.063,-.026)],.011,.006,'blued','Lever',closed=False,steps=5)
    _metal(w,'Lever hinge neck',[(-.053,-.022),(-.045,-.022),(-.026,-.039),(-.033,-.044),(-.054,-.034)],.011,'blued','Lever',bevel=.0008)
    w.pivot('Lever',(0,-.050,-.022),'X','rotation')
    _trigger(w,.043,-.024)
    _metal(w,'Exposed hammer',[(.060,.031),(.072,.032),(.077,.049),(.095,.056),(.096,.062),(.088,.064),(.072,.055),(.061,.046)],.008,'steel','Hammer',bevel=.0007)
    w.pivot('Hammer',(0,.078,.034),'X','rotation')
    for i in range(4):
        _sweep_add(w,'Hammer spur serration '+str(i),[(-.004,.093-i*.0015,.063),(.004,.093-i*.0015,.063)],.0008,.0006,'steel_dark','Hammer',steps=1)
    _metal(w,'Steel loading gate inset',[(-.019,.031),(-.071,.031),(-.078,.027),(-.076,.019),(-.021,.017),(-.016,.022)],.0006,'steel','fixed',x=.0181,bevel=.0005)
    for side in [-1,1]:
        for y,z,r in [(.045,.020,.0031),(-.041,-.009,.0040),(-.094,.043,.0025),(.057,.043,.0025)]:_screw(w,'Receiver screw',side*.022,y,z,r,'steel')
    _irons(w,-.188,-.546,.056,'open')
    _metal(w,'Top tang',[(.135,.024),(.064,.039),(.057,.035),(.129,.021)],.014,'blued',bevel=.0006)
    _metal(w,'Top tang safety',[(.111,.029),(.092,.032),(.089,.036),(.107,.033)],.007,'steel',bevel=.0007)
    return w.finish(notes='Approx 0.97 m overall. Winchester Model 94 Short Rifle-inspired exterior: compact round barrel, straight walnut grip, black forearm cap, full-length magazine tube and semi-buckhorn/bead irons. Primary visual reference: winchesterguns.com/products/rifles/model-94/model-94-short-rifle.html. No optional hammer extension or optic. Lever, bolt, hammer and trigger have visual pivots.')

PRIORITY_BUILDERS = [
    ('SingleShotSurvivalRifle',build_survival),
    ('Musket',build_musket),
    ('BoltActionHuntingRifle',build_hunting_bolt),
    ('LeeEnfield',build_lee_enfield),
    ('WinchesterLeverActionRifle',build_winchester),
]


def _annulus_profile(outer,inner,width):
    """Closed extruded rim with a genuine silhouette hole; matched contour lengths."""
    assert len(outer)==len(inner)
    n=len(outer);vs=[];fs=[]
    for xx in [-width/2,width/2]:
        vs.extend((xx,y,z) for y,z in outer)
        vs.extend((xx,y,z) for y,z in inner)
    for i in range(n):
        j=(i+1)%n
        fs.extend([(i,j,n+j,n+i),(2*n+i,3*n+i,3*n+j,2*n+j),(i,2*n+i,2*n+j,j),(n+i,n+j,3*n+j,3*n+i)])
    return vs,fs


def build_blunderbuss(api):
    w=api.weapon('Blunderbuss','Flintlock Blunderbuss','Historical & Hunting Rifles')
    _stock(w,'Swept blunderbuss walnut stock',[(.375,.030,-.139,-.006),(.360,.033,-.138,.002),(.289,.028,-.108,.013),(.214,.023,-.068,.031),(.156,.019,-.037,.034),(.092,.021,-.030,.037),(.020,.027,-.032,.040),(-.081,.028,-.025,.042),(-.155,.027,-.022,.041),(-.232,.022,-.007,.039),(-.265,.017,.009,.036)],'wood_dark',sides=28)
    _buttpad(w,.376,-.138,-.003,.031,'brass')
    # A pronounced historic trumpet mouth, smoothly flared rather than a cone primitive.
    profile=[(.029,.025),(-.018,.025),(-.080,.023),(-.145,.022),(-.210,.024),(-.266,.029),(-.310,.038),(-.346,.049),(-.359,.053),(-.365,.053),(-.369,.050),(-.369,.043),(-.361,.040),(-.346,.038),(-.331,.036)]
    _add(w,'Trumpet flared brass barrel',_lathe_y(profile,.062,sides=48),'brass')
    _add(w,'Trumpet mouth shadow',_lathe_y([(-.331,.036),(-.327,.036)],.062,sides=40),'steel_dark')
    for y,r in [(-.018,.026),(-.096,.024),(-.262,.030)]:
        _add(w,'Barrel decorative turned ring',_lathe_y([(y+.002,r),(y-.002,r)],.062,sides=40),'brass')
    _guard(w,.048,-.031,.086,.051,mat='brass');_trigger(w,.050,-.032,'Trigger','steel')
    _metal(w,'Flintlock side plate',[(.125,.039),(.110,.053),(-.060,.054),(-.087,.035),(-.060,.008),(.080,.004),(.121,.016)],.005,'steel',x=.029,bevel=.0016)
    _metal(w,'Flint cock',[(.043,.026),(.062,.030),(.070,.049),(.050,.072),(.050,.096),(.031,.108),(.017,.098),(.027,.080),(.034,.062),(.024,.046)],.009,'steel','Hammer',x=.037,bevel=.0011)
    _metal(w,'Cock jaws',[(.035,.106),(-.002,.106),(-.005,.098),(.035,.094)],.014,'steel','Hammer',x=.036)
    _metal(w,'Flint face',[(.010,.103),(-.016,.101),(-.017,.091),(.009,.092)],.015,'steel_dark','Hammer',x=.036)
    w.pivot('Hammer',(.036,.044,.035),'X','rotation')
    _metal(w,'Frizzen face',[(-.045,.049),(-.056,.047),(-.070,.076),(-.061,.103),(-.053,.102),(-.054,.073)],.014,'steel',x=.036,bevel=.0011)
    _sweep_add(w,'Curved external lock spring',[(.036,-.078,.027),(.038,-.051,.024),(.039,-.041,.040)],.005,.004,'steel',steps=5)
    _add(w,'Pan shell',_ellipsoid((.037,-.041,.049),(.016,.019,.008),8,16),'steel')
    _add(w,'Short external ramrod',_lathe_y([(-.062,.003),(-.230,.003),(-.280,.005)],-.023,sides=20),'wood')
    for y in [-.100,-.227]:_add(w,'Brass ramrod keeper',_lathe_y([(y+.012,.006),(y-.012,.006)],-.022,sides=24),'brass')
    for y,z in [(.094,.029),(-.061,.029)]:_screw(w,'Lock screw',.032,y,z,.004,'steel')
    _metal(w,'Opposite brass furniture',[(.111,.031),(.092,.045),(-.051,.040),(-.071,.029),(-.040,.020),(.085,.018)],.003,'brass',x=-.029,bevel=.0012)
    _metal(w,'Fixed simple rear notch',[(-.017,.087),(-.032,.087),(-.032,.095),(-.017,.095)],.010,'steel',bevel=.0003)
    _metal(w,'Fixed front bead base',[(-.321,.104),(-.335,.108),(-.337,.115),(-.324,.113)],.004,'brass',bevel=.0004)
    return w.finish(notes='Generic European-style flintlock blunderbuss exterior; approx .75 m overall. Historic short flaring-mouth form, dark walnut, brass trumpet and furniture. Small fixed game-art iron alignment cues. No bayonet, optic, suppressor or alternate parts. Hammer and trigger visual pivots; no working internal lock.')


def build_break_action(api):
    w=api.weapon('SingleShotBreakActionRifle','Single-shot Break-action Rifle','Historical & Hunting Rifles')
    _stock(w,'Break action shaped walnut butt',[(.409,.029,-.132,.009),(.395,.031,-.132,.016),(.313,.027,-.104,.026),(.234,.022,-.074,.028),(.190,.019,-.052,.024),(.167,.021,-.068,.022),(.137,.023,-.070,.025),(.109,.021,-.043,.033),(.071,.023,-.032,.039)],'wood',sides=28)
    _buttpad(w,.409,-.133,.011,.029)
    _metal(w,'Sculpted break action receiver',[(.080,.062),(-.070,.062),(-.095,.040),(-.090,-.015),(-.067,-.034),(.044,-.035),(.081,-.010)],.044,'steel',bevel=.0024)
    # Closed break-barrel set is separately joined and pivots about the exterior hinge.
    _barrel(w,-.036,-.628,.019,.011,.059,'blued','BreakBarrel')
    _stock(w,'Slender walnut forearm',[(-.087,.021,-.022,.038),(-.129,.025,-.029,.040),(-.213,.024,-.029,.038),(-.282,.020,-.019,.032),(-.313,.013,-.003,.024)],'wood','BreakBarrel',sides=28)
    _metal(w,'Barrel hinge exterior lug',[(-.044,.034),(-.098,.028),(-.109,-.008),(-.085,-.027),(-.047,-.023)],.034,'blued','BreakBarrel',bevel=.002)
    for x in [-.023,.023]:_screw(w,'Exterior hinge cap',x,-.070,-.005,.007,'steel_light')
    w.pivot('BreakBarrel',(0,-.070,-.005),'X','rotation')
    _metal(w,'Closed breech visual seam',[(-.037,.062),(-.039,.063),(-.040,.039),(-.037,.037)],.046,'steel_dark',bevel=.0002)
    _metal(w,'External hammer spur',[(.060,.043),(.077,.044),(.086,.065),(.105,.075),(.104,.084),(.091,.085),(.075,.073),(.060,.064)],.011,'blued','Hammer',bevel=.001)
    w.pivot('Hammer',(0,.069,.049),'X','rotation')
    _metal(w,'Top opening lever',[(.071,.069),(.045,.073),(.039,.081),(.071,.079),(.096,.087),(.104,.082)],.010,'blued','OpeningLever',bevel=.001)
    w.pivot('OpeningLever',(0,.051,.073),'Z','rotation')
    _guard(w,.041,-.034,.078,.049);_trigger(w,.039,-.034)
    _irons(w,-.152,-.593,.059,'open','BreakBarrel')
    _sling_stud(w,'Rear sling stud',.326,-.107)
    for y,z in [(.036,.018),(-.039,-.022)]:_screw(w,'Receiver pin',.023,y,z,.0032,'steel_dark')
    _metal(w,'Forearm latch outline',[(-.196,-.026),(-.230,-.023),(-.239,-.016),(-.200,-.019)],.018,'blued','BreakBarrel',bevel=.001)
    return w.finish(notes='Original classic sporting single-shot break-action exterior, approx 1.05 m overall. Fixed walnut furniture and open irons. Separate closed break-barrel/forearm mesh with hinge pivot plus hammer, opening lever and trigger visual meshes. No internal firing components, optic, suppressor or accessory set.')


def build_svd(api):
    w=api.weapon('DragunovSVD','Dragunov SVD — fixed iron-only game variant','Historical & Hunting Rifles')
    # Open skeleton walnut stock: actual negative silhouette, not a dark decal hole.
    outer=[(.071,.055),(.210,.048),(.391,.039),(.416,.023),(.418,-.117),(.400,-.134),(.255,-.124),(.211,-.104),(.169,-.122),(.119,-.120),(.096,-.100),(.043,-.022)]
    inner=[(.127,.008),(.216,.009),(.352,-.003),(.370,-.019),(.369,-.084),(.351,-.097),(.255,-.091),(.224,-.072),(.190,-.048),(.157,-.036),(.135,-.031),(.111,-.011)]
    skeleton=_metal(w,'Skeleton walnut stock with open cutout',_rounded_contour(outer),.038,'wood_dark',bevel=.0025)
    from lane_military_realism import cut_visual_recess
    cut_visual_recess(w,skeleton,'Exterior stock negative silhouette',_rounded_contour(inner),-.030,.030)
    _stock(w,'Sculpted stock comb',[(.391,.025,.009,.043),(.341,.026,.016,.050),(.264,.024,.020,.052),(.208,.020,.023,.049),(.133,.018,.017,.044)],'wood',sides=24)
    _stock(w,'Rounded thumbhole grip swell',[(.171,.020,-.110,-.067),(.146,.026,-.124,-.047),(.115,.026,-.115,-.025),(.092,.023,-.084,.007),(.074,.022,-.040,.036)],'wood_dark',sides=24)
    _buttpad(w,.419,-.118,.028,.024,'rubber')
    receiver = _metal(w,'SVD milled receiver',[(.079,.075),(-.216,.075),(-.238,.057),(-.230,-.024),(-.158,-.030),(.062,-.026),(.081,-.005)],.048,'blued',bevel=.0018)
    cover = _stock(w,'Rounded receiver dust cover',[(.071,.023,.056,.087),(.045,.025,.056,.092),(-.187,.025,.056,.090),(-.218,.023,.056,.081)],'steel_dark',sides=24,exponent=.67)
    from lane_military_realism import cut_visual_recess, _rounded_rectangle
    # Deliberate bounded cosmetic recesses keep the real exterior lip instead of a decal plaque.
    cut_visual_recess(w,receiver,'SVD exterior port recess',_rounded_rectangle(-.160,-.031,.049,.078,.003),.016,.034)
    cut_visual_recess(w,cover,'SVD cover exterior port recess',_rounded_rectangle(-.160,-.031,.049,.078,.003),.016,.034)
    _barrel(w,-.205,-.761,.015,.0105,.062,'blued')
    _add(w,'Lower wood handguard with genuine ventilation holes',_vented_loft([(-.220,.027,-.011,.060),(-.260,.031,-.016,.062),(-.354,.030,-.011,.061),(-.452,.026,-.003,.058),(-.485,.022,.008,.054)],[(-.268-j*.030,.016) for j in range(6)]),'wood')
    _stock(w,'Upper wood handguard',[(-.231,.025,.058,.092),(-.276,.028,.057,.094),(-.374,.026,.056,.091),(-.467,.022,.054,.083)],'wood_dark',sides=24)
    # The forearm vents are actual negative openings in a closed visual shell.
    for y in [-.227,-.475]:
        _stock(w,'Handguard end ferrule',[(y+.005,.027,.000,.089),(y-.005,.027,.000,.089)],'blued',sides=24)
    _add(w,'External gas tube',_lathe_y([(-.442,.008),(-.549,.008),(-.561,.010),(-.571,.010)],.095,sides=24),'blued')
    _metal(w,'Gas block exterior',[(-.552,.103),(-.574,.103),(-.588,.067),(-.578,.047),(-.552,.051)],.026,'blued',bevel=.001)
    # Long fixed muzzle exterior, deliberately not a suppressor or optional accessory.
    _add(w,'Fixed muzzle exterior collar',_lathe_y([(-.707,.014),(-.713,.014),(-.715,.012),(-.754,.012),(-.762,.014),(-.774,.014),(-.776,.011),(-.776,.006),(-.768,.006)],.062,sides=32),'blued')
    for x in [-.012,.012]:
        for j in range(3):
            y=-.725-j*.010
            _metal(w,'Muzzle exterior slot shadow',[(y+.002,.058),(y-.003,.058),(y-.003,.067),(y+.002,.067)],.0007,'steel_dark',x=x,bevel=.0003)
    _metal(w,'SVD ten round magazine',[(.006,-.023),(-.119,-.023),(-.139,-.100),(-.119,-.145),(-.030,-.137),(-.007,-.116)],.039,'blued','Magazine',bevel=.0024)
    for x in [-.020,.020]:
        for j in range(3):
            y=-.035-j*.026
            _metal(w,'Magazine reinforcing flute',[(y+.005,-.046),(y-.003,-.046),(y-.016,-.117),(y-.008,-.127),(y+.001,-.119)],.0009,'blued','Magazine',x=x,bevel=.0004)
    _metal(w,'Magazine floor plate',[(-.137,-.101),(-.117,-.145),(-.029,-.138),(-.026,-.145),(-.122,-.151),(-.144,-.106)],.043,'steel_dark','Magazine',bevel=.001)
    w.pivot('Magazine',(0,-.061,-.029),'Z','translation')
    _guard(w,.041,-.029,.073,.045);_trigger(w,.038,-.029)
    _metal(w,'Charging handle root',[(-.036,.067),(-.080,.067),(-.080,.048),(-.038,.048)],.005,'steel','Bolt',x=.027,bevel=.0009)
    _sweep_add(w,'Charging handle',[(.027,-.049,.057),(.046,-.047,.053),(.058,-.039,.052)],.009,.008,'blued','Bolt',steps=3)
    _add(w,'Charging handle end',_ellipsoid((.059,-.039,.052),(.008,.011,.007),8,16),'blued','Bolt')
    w.pivot('Bolt',(0,-.048,.058),'Y','translation')
    _metal(w,'Right ejection recess',[(-.031,.078),(-.158,.078),(-.167,.050),(-.034,.047)],.0007,'steel_dark',x=.0165,bevel=.001)
    _metal(w,'Visible bolt edge',[(-.054,.073),(-.153,.073),(-.153,.062),(-.052,.062)],.0008,'steel','Bolt',x=.018,bevel=.0003)
    _metal(w,'Selector lever external',[(.065,.037),(.033,.029),(-.055,.021),(-.065,.011),(.037,.015),(.072,.025)],.004,'steel','Safety',x=.028,bevel=.0006)
    w.pivot('Safety',(.028,.060,.031),'X','rotation')
    _irons(w,-.209,-.691,.067,'protected')
    for y,z in [(.059,.010),(-.181,.024)]:_screw(w,'Receiver fastener',.025,y,z,.0035,'steel')
    return _svd_reference_finish(w,notes='Classic wood-furniture SVD-inspired exterior, approx 1.20 m overall. National Army Museum NAM.1992-06-157-1 is the historical reference. Deliberately unscoped fixed iron-only game configuration per request, not a claim of the usual issued optical configuration. No bipod, detachable accessory pack or suppressor. Actual stock opening; separate magazine, charging handle/bolt exterior, selector and trigger.')


def build_awm(api):
    w=api.weapon('AWMSniperRifle','AWM — fixed iron-only game variant','Historical & Hunting Rifles')
    # Classic AW-family thumbhole stock, not a modern accessory-rail chassis.
    # One continuous molded stock contour from fore-end through wrist to butt.
    outer=[(-.408,.031),(-.389,.046),(-.200,.051),(.062,.048),(.145,.050),(.228,.057),(.344,.059),(.457,.052),(.461,.040),(.460,-.113),(.439,-.127),(.325,-.119),(.233,-.112),(.164,-.121),(.126,-.106),(.070,-.037),(-.187,-.034),(-.316,-.024),(-.389,-.013),(-.408,.001)]
    stock=_stock(w,'Continuous_molded_thumbhole_stock',[(-.408,.020,-.008,.031),(-.385,.030,-.016,.046),(-.300,.033,-.026,.050),(-.190,.032,-.034,.051),(-.070,.030,-.035,.049),(.065,.029,-.038,.048),(.115,.031,-.091,.049),(.155,.032,-.120,.051),(.215,.030,-.114,.055),(.290,.029,-.118,.059),(.380,.029,-.123,.057),(.448,.028,-.123,.050),(.460,.026,-.113,.043)],'polymer_green',sides=40,exponent=.82)
    from lane_military_realism import cut_visual_recess
    hole=[(.247+.049*math.cos(i*TAU/32),-.023+.036*math.sin(i*TAU/32)) for i in range(32)]
    # Through cut is an external stock opening only, not firearm mechanics.
    cut_visual_recess(w,stock,'Thumbhole_stock_negative_space',_rounded_contour(hole,.20),-.040,.040)
    _stock(w,'Fixed cheekrest gently crowned',[(.424,.025,.036,.058),(.389,.028,.035,.067),(.315,.028,.039,.069),(.250,.026,.040,.063),(.207,.022,.039,.053)],'polymer_green',sides=28,exponent=.42)
    _buttpad(w,.460,-.124,.045,.030,'rubber')
    # Thin fixed stock spacers are integral to this one configuration.
    for y in [.442,.448]:
        _stock(w,'Butt spacer',[(y-.001,.029,-.120,.045),(y+.001,.029,-.120,.045)],'polymer',sides=24,exponent=.65)
    _receiver(w,.101,-.195,.071,.029,'blued',True)
    _barrel(w,-.173,-.745,.020,.014,.071,'steel_dark')
    _bolt(w,.073,.075,-.169,'Bolt',True)
    # Larger AWM bolt knob and angular rear safety mark this as different from the sporter.
    _add(w,'Oversize tactical bolt knob',_ellipsoid((.049,.092,.043),(.012,.012,.013),10,24),'polymer','Bolt')
    _metal(w,'Rear bolt safety tab',[(.132,.074),(.105,.081),(.100,.090),(.128,.088)],.009,'steel',x=.017,bevel=.001)
    _metal(w,'AWM detachable magazine',[(.018,-.028),(-.108,-.028),(-.112,-.124),(.012,-.124)],.046,'steel_dark','Magazine',bevel=.0021)
    _metal(w,'Magazine floor plate',[(.020,-.119),(-.117,-.119),(-.117,-.130),(.020,-.130)],.051,'blued','Magazine',bevel=.001)
    for x in [-.0235,.0235]:
        _metal(w,'Magazine inset pressing',[(-.006,-.046),(-.086,-.046),(-.087,-.109),(-.007,-.109)],.0008,'blued','Magazine',x=x,bevel=.002)
    w.pivot('Magazine',(0,-.045,-.031),'Z','translation')
    _guard(w,.061,-.036,.081,.054,mat='polymer');_trigger(w,.058,-.036)
    _metal(w,'Triggerguard front reinforcement',[(-.010,-.035),(-.024,-.035),(-.021,-.081),(-.009,-.084)],.015,'polymer',bevel=.0014)
    # Fixed factory-style simple sights are an explicit game-art adaptation, no optic rail/mounts.
    _irons(w,.082,-.704,.071,'aperture')
    _stock(w,'Front sight integral collar',[(-.695,.017,.053,.088),(-.716,.017,.053,.088)],'blued',sides=24,exponent=.8)
    for side in [-1,1]:
        for y,z,xx in [(-.282,.010,.032),(-.164,.007,.031),(-.024,.004,.029),(.116,-.038,.029),(.376,-.054,.027)]:
            _screw(w,'Molded stock fastening',side*xx,y,z,.0040,'steel_dark')
    # Recessed side seam / grip inserts add molded rather than box-like surface language.
    for x in [-.030,.030]:
        pass # Molded forearm relief is part of the continuous rounded shell.

    _sling_stud(w,'Rear stock swivel',.388,-.118);_sling_stud(w,'Forearm swivel',-.355,-.023)
    return _awm_reference_finish(w,notes='AWM/AW-family classic olive thumbhole-stock-inspired exterior, approx 1.22 m overall. Fixed unscoped iron-only game adaptation per request: the unusual added fixed irons are an explicit assumption, not represented as standard factory AWM issue. No scope, rail attachments, suppressor, bipod or configurable stock parts. Separate bolt, magazine and trigger visuals; source is not a functional engineering model.')


ALL_BUILDERS = PRIORITY_BUILDERS + [
    ('Blunderbuss',build_blunderbuss),
    ('SingleShotBreakActionRifle',build_break_action),
    ('DragunovSVD',build_svd),
    ('AWMSniperRifle',build_awm),
]

def build_all(api, only=None):
    selected=set(only) if only is not None else None
    return [fn(api) for ident,fn in ALL_BUILDERS if selected is None or ident in selected]


def _recessed_prism(outer,hole,width,depth):
    """Convex profiled receiver with a closed inset on the +X face, all quads at rim."""
    assert len(outer)==len(hole)
    n=len(outer); vs=[(-width/2,y,z) for y,z in outer]+[(width/2,y,z) for y,z in outer]+[(width/2,y,z) for y,z in hole]+[(width/2-depth,y,z) for y,z in hole]
    fs=[tuple(reversed(range(n)))]
    for i in range(n):
        j=(i+1)%n
        fs.extend([(i,j,n+j,n+i),(n+i,n+j,2*n+j,2*n+i),(2*n+i,2*n+j,3*n+j,3*n+i)])
    fs.append(tuple(3*n+i for i in range(n)))
    return vs,fs


def _vented_loft(sections,slots,sides=32,subdivisions=12,thickness=.0032):
    """Closed thin visual handguard shell with genuine side openings, no machinery."""
    ss=_interp_sections(sections,subdivisions)
    vs,allfaces=_loft(ss,sides,1,.72)
    inn=[(y,max(.003,w-thickness),b+thickness,t-thickness) for y,w,b,t in ss]
    vi,fi=_loft(inn,sides,1,.72); off=len(vs); fs=[]
    for j in range(len(ss)-1):
        yc=(ss[j][0]+ss[j+1][0])/2
        in_slot=any(abs(yc-y)<=width/2 for y,width in slots)
        for k in range(sides):
            ang=TAU*(k+.5)/sides
            remove=in_slot and abs(math.cos(ang))>.78 and .10<math.sin(ang)<.75
            if not remove:fs.append(allfaces[j*sides+k])
    # Duplicate inner skin with opposite winding; bridge every open skin boundary.
    edge_count={}
    for face in fs:
        for a,b in zip(face,face[1:]+face[:1]):
            key=tuple(sorted((a,b)))
            if key in edge_count:edge_count[key][0]+=1
            else:edge_count[key]=[1,a,b]
    outer=list(fs)
    fs += [tuple(off+i for i in reversed(face)) for face in outer]
    for count,a,b in edge_count.values():
        if count==1:fs.append((a,b,off+b,off+a))
    return vs+vi,fs


def build_snipers(api,only=None):
    return [fn(api) for aid,fn in [('DragunovSVD',build_svd),('AWMSniperRifle',build_awm)] if only is None or aid in only]


def _svd_reference_finish(w,notes=''):
    # Global continuous silhouette mapping preserves exterior joins and animation pivots.
    # Reference photo: Hokos, Wikimedia SVD_Dragunov.jpg (exterior shape only).
    def map_y(y):
        if y<-.48:return -.47+(y+.48)*1.30
        if y<-.23:return -.23+(y+.23)*.96
        if y<.08:return -.23+(y+.23)*.88
        return .0428+(y-.08)*.85
    for role,objects in w.parts.items():
        for obj in objects:
            matrix=obj.matrix_world.copy();inv=matrix.inverted()
            for v in obj.data.vertices:
                p=matrix@v.co
                if role=='Magazine':p.y=-.065+(p.y+.065)*.86;p.z=-.026+(p.z+.026)*.80
                p.y=map_y(p.y);p.z=.04+(p.z-.04)*.86
                v.co=inv@p
            obj.data.update()
            # Recompute split normals after the nonuniform visual silhouette mapping.
            # Old authored weighted normals describe the pre-map shape and must not survive.
            obj.data.normals_split_custom_set([(0.0,0.0,0.0)]*len(obj.data.loops))
    for role,pivot in w.pivots.items():
        x,y,z=pivot['position']
        if role=='Magazine':y=-.065+(y+.065)*.86;z=-.026+(z+.026)*.80
        pivot['position']=[x,map_y(y),.04+(z-.04)*.86]
    from item_studio_hunting import _longgun_surface_finish
    return _longgun_surface_finish(w,notes)


def _awm_reference_finish(w,notes=''):
    for role,objects in w.parts.items():
        if role=='Magazine':
            for obj in objects:
                for v in obj.data.vertices:v.co.z=-.028+(v.co.z+.028)*.78
                obj.data.update()
    from item_studio_hunting import _longgun_surface_finish
    return _longgun_surface_finish(w,notes)
