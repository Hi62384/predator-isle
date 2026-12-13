"""PredatorIsle historical/hunting rifle source models.
Exterior game-art meshes only; no functional internal construction.
World convention: metres, right +X, forward -Y, up +Z.
The assembly lead executes build_all(api), owns UV / export / validation.
Realism revision 2026-10-27: see HUNTING_REALISM_NOTES.txt.
"""
import math
import bpy
from mathutils import Vector

TAU = math.tau

# Geometry helpers deliberately describe curved silhouettes, not stock cube kits.
def _signed_pow(v, p):
    return math.copysign(abs(v)**p, v)

def _interp_sections(sections, subdivisions=4):
    """Monotonic linear section interpolation; avoids spline silhouette overshoot."""
    out=[]
    for a,b in zip(sections[:-1],sections[1:]):
        for j in range(subdivisions):
            t=j/subdivisions
            out.append(tuple((1-t)*x+t*y for x,y in zip(a,b)))
    return out+[tuple(sections[-1])]

def _loft(sections, sides=24, subdivisions=3, exponent=.68):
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

def _stock(w,name,sections,mat='wood',part='fixed',sides=28,exponent=.68):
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
    return _finish_refined(w,notes='Approx 0.95 m overall. Fictional rough handmade single-shot silhouette: salvaged steel, shaped wood, repaired stock, fixed open irons. Exterior visual prop, not a viable construction design. Bolt and trigger are separate visual animation meshes.')


def build_musket(api):
    w=api.weapon('Musket','Long Land Flintlock Musket','Historical & Hunting Rifles')
    _stock(w,'Long walnut musket stock',[(.465,.027,-.155,-.005),(.448,.030,-.153,.003),(.362,.028,-.114,.021),(.280,.023,-.078,.034),(.201,.018,-.045,.039),(.123,.019,-.033,.042),(.040,.026,-.035,.044),(-.100,.026,-.028,.044),(-.250,.023,-.021,.041),(-.460,.020,-.015,.038),(-.690,.018,-.009,.035),(-.904,.015,-.004,.031),(-.984,.012,.005,.030)],'wood',sides=28,exponent=.72)
    _barrel(w,.040,-1.016,.016,.0105,.053,'steel_light',name='Long round musket barrel')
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
    _metal(w,'Closed frizzen external face',[(-.044,.050),(-.057,.046),(-.070,.074),(-.062,.101),(-.052,.101),(-.053,.072)],.014,'steel','Frizzen',x=.031,bevel=.0014)
    w.pivot('Frizzen',(.031,-.054,.051),'X','rotation')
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
    return _finish_refined(w,notes='Approx 1.49 m overall. Brown Bess / Long Land Pattern-inspired exterior, using National Army Museum NAM.1994-06-2-1 as historical visual reference. Long full wood stock, brass furniture, ramrod, external flintlock. No bayonet, optic or suppressor. Simplified art geometry, not an exact replica or functioning mechanism.')


def build_hunting_bolt(api):
    w=api.weapon('BoltActionHuntingRifle','Walnut Bolt-action Hunting Rifle','Historical & Hunting Rifles')
    _stock(w,'Sculpted sporter walnut stock',[(.438,.029,-.130,.019),(.425,.032,-.129,.025),(.346,.029,-.106,.034),(.270,.024,-.080,.035),(.222,.019,-.052,.024),(.191,.018,-.060,.022),(.174,.022,-.078,.019),(.140,.025,-.079,.025),(.113,.025,-.053,.032),(.072,.026,-.032,.052),(-.044,.027,-.035,.051),(-.131,.027,-.036,.048),(-.208,.023,-.022,.040),(-.296,.020,-.011,.035),(-.350,.016,.000,.031),(-.362,.010,.009,.027)],'wood',sides=32,exponent=.72)
    _buttpad(w,.438,-.130,.020,.030)
    _receiver(w,.078,-.125,.055,.024,'blued',True)
    _barrel(w,-.110,-.654,.0165,.009,.055,'blued')
    _bolt(w,.045,.061,-.134,'Bolt',True)
    _guard(w,.065,-.036,.081,.050);_trigger(w,.063,-.035)
    _metal(w,'Flush magazine floorplate',[(.015,-.037),(-.110,-.037),(-.116,-.043),(.012,-.043)],.036,'blued',bevel=.0012)
    _irons(w,-.179,-.617,.055,'open')
    _sling_stud(w,'Rear sling stud',.353,-.108);_sling_stud(w,'Forearm sling stud',-.283,-.021)
    _metal(w,'Safety thumb tab',[(.095,.063),(.073,.067),(.069,.071),(.094,.071)],.007,'steel',x=.019,bevel=.001)
    for y,z in [(.080,-.030),(-.118,-.034)]:_screw(w,'Action screw',.026,y,z,.003,'blued')
    return _longgun_surface_finish(w,notes='Approx 1.10 m overall. Generic classic walnut sporter bolt rifle, fixed open iron sights and internal-magazine floorplate. Original art silhouette rather than a specific make. Shaped comb, pistol wrist, tapered forearm and barrel; separate visible bolt and trigger.')


def build_lee_enfield(api):
    w=api.weapon('LeeEnfield','Lee-Enfield No.4-style Rifle','Historical & Hunting Rifles')
    _stock(w,'Lee Enfield rear buttstock',[(.425,.029,-.135,.009),(.412,.031,-.134,.015),(.326,.027,-.099,.022),(.242,.022,-.064,.025),(.199,.018,-.039,.025),(.163,.019,-.037,.029),(.138,.023,-.041,.035),(.112,.025,-.037,.035)],'wood_dark',sides=32)
    _buttpad(w,.425,-.134,.012,.029,'brass')
    _stock(w,'Full length lower forestock',[(.113,.025,-.037,.037),(.059,.028,-.036,.043),(-.055,.028,-.038,.040),(-.165,.027,-.029,.041),(-.313,.023,-.020,.039),(-.478,.021,-.012,.036),(-.620,.018,-.005,.033),(-.653,.017,.004,.030)],'wood',sides=28)
    _receiver(w,.107,-.136,.059,.026,'blued',True)
    _barrel(w,-.112,-.706,.016,.0105,.059,'blued')
    _stock(w,'Rear upper handguard',[(-.150,.022,.040,.076),(-.196,.023,.040,.075),(-.320,.021,.038,.073),(-.359,.020,.037,.070)],'wood_dark',sides=24,exponent=.8)
    _stock(w,'Front upper handguard',[(-.371,.020,.036,.070),(-.474,.019,.034,.068),(-.620,.017,.033,.065),(-.650,.016,.031,.060)],'wood_dark',sides=24,exponent=.8)
    for y in [-.351,-.641]:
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
    _irons(w,.091,-.670,.059,'aperture')
    _metal(w,'No4 rear sight folded leaf',[(.099,.080),(.072,.080),(.046,.087),(.096,.088)],.018,'blued',bevel=.0005)
    _metal(w,'Left safety catch',[(.127,.047),(.103,.060),(.092,.054),(.107,.039),(.127,.036)],.004,'blued',x=-.028,bevel=.001)
    for y,z in [(.134,.013),(-.128,.018)]:_screw(w,'Stock bedding screw',.026,y,z,.004,'steel')
    _sling_stud(w,'Butt sling swivel',.332,-.100);_sling_stud(w,'Middle band sling swivel',-.351,-.017)
    return _finish_refined(w,notes='Approx 1.14 m overall. No.4 Mk I-style external configuration based on National Army Museum NAM.1982-04-759-4: full wood handguards, protruding muzzle, rear aperture, detachable box magazine. Fixed iron-only configuration; no bayonet or scope. Bolt, trigger and magazine are separate visual animation meshes.')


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
    _stock(w,'Swept blunderbuss walnut stock',[(.375,.030,-.139,-.006),(.360,.033,-.138,.002),(.289,.028,-.108,.013),(.214,.023,-.068,.031),(.156,.019,-.037,.034),(.092,.021,-.030,.037),(.020,.027,-.032,.040),(-.081,.028,-.025,.042),(-.155,.027,-.022,.041),(-.232,.022,-.007,.039),(-.265,.017,.009,.036)],'wood_dark',sides=32)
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
    _metal(w,'Frizzen face',[(-.045,.049),(-.056,.047),(-.070,.076),(-.061,.103),(-.053,.102),(-.054,.073)],.014,'steel','Frizzen',x=.036,bevel=.0011)
    w.pivot('Frizzen',(.036,-.054,.051),'X','rotation')
    _sweep_add(w,'Curved external lock spring',[(.036,-.078,.027),(.038,-.051,.024),(.039,-.041,.040)],.005,.004,'steel',steps=5)
    _add(w,'Pan shell',_ellipsoid((.037,-.041,.049),(.016,.019,.008),8,16),'steel')
    _add(w,'Short external ramrod',_lathe_y([(-.062,.003),(-.230,.003),(-.280,.005)],-.023,sides=20),'wood')
    for y in [-.100,-.227]:_add(w,'Brass ramrod keeper',_lathe_y([(y+.012,.006),(y-.012,.006)],-.022,sides=24),'brass')
    for y,z in [(.094,.029),(-.061,.029)]:_screw(w,'Lock screw',.032,y,z,.004,'steel')
    _metal(w,'Opposite brass furniture',[(.111,.031),(.092,.045),(-.051,.040),(-.071,.029),(-.040,.020),(.085,.018)],.003,'brass',x=-.029,bevel=.0012)
    _metal(w,'Fixed simple rear notch',[(-.017,.087),(-.032,.087),(-.032,.095),(-.017,.095)],.010,'steel',bevel=.0003)
    _metal(w,'Fixed front bead base',[(-.321,.104),(-.335,.108),(-.337,.115),(-.324,.113)],.004,'brass',bevel=.0004)
    return _finish_refined(w,notes='Generic European-style flintlock blunderbuss exterior; approx .75 m overall. Historic short flaring-mouth form, dark walnut, brass trumpet and furniture. Small fixed game-art iron alignment cues. No bayonet, optic, suppressor or alternate parts. Hammer and trigger visual pivots; no working internal lock.')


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
    return _finish_refined(w,notes='Original classic sporting single-shot break-action exterior, approx 1.05 m overall. Fixed walnut furniture and open irons. Separate closed break-barrel/forearm mesh with hinge pivot plus hammer, opening lever and trigger visual meshes. No internal firing components, optic, suppressor or accessory set.')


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

# 2026-10-27 realism rebuild. All dimensions are artistic exterior proportions.
# Closed-form stock skins are continuous, shape-preserving curves, not joined capsules.
def _interp_sections(sections, subdivisions=4):
    if len(sections)<3:return [tuple(a) for a in sections]
    data=[tuple(a) for a in sections];n=len(data);out=[]
    slopes=[]
    for k in range(1,4):
        delta=[(data[i+1][k]-data[i][k])/(data[i+1][0]-data[i][0]) for i in range(n-1)]
        tang=[delta[0]]
        for i in range(1,n-1):
            a,b=delta[i-1],delta[i]
            tang.append(0 if a*b<=0 else 2*a*b/(a+b))
        tang.append(delta[-1]);slopes.append(tang)
    for i in range(n-1):
        a,b=data[i],data[i+1];h=b[0]-a[0]
        for j in range(subdivisions):
            t=j/subdivisions;t2=t*t;t3=t2*t
            row=[a[0]+h*t]
            for k in range(1,4):
                row.append((2*t3-3*t2+1)*a[k]+(t3-2*t2+t)*h*slopes[k-1][i]+(-2*t3+3*t2)*b[k]+(t3-t2)*h*slopes[k-1][i+1])
            out.append(tuple(row))
    return out+[data[-1]]

_old_stock=_stock

def _stock(w,name,sections,mat='wood',part='fixed',sides=28,exponent=.68):
    obj=_add(w,name,_loft(sections,max(32,sides),4,.91 if mat in ('wood','wood_dark','walnut') else exponent),mat,part)
    # Carved stocks have rounded circumferences but need no weighted-normal faceting.
    for p in obj.data.polygons:p.use_smooth=len(p.vertices)==4
    if w.id=='BoltActionHuntingRifle' and 'stock' in name.lower() and mat=='wood':
        obj.data.materials.append(w.api.materials.get('walnut_checkered',w.api.materials[mat]))
        for p in obj.data.polygons:
            y,z=p.center.y,p.center.z
            if abs(p.normal.x)>.65 and ((.139<y<.205 and -.068<z<-.027) or (-.28<y<-.17 and -.012<z<.015)):
                p.material_index=1
    return obj

# Small countersunk screw with an actual recessed slot, not a black glued-on box.
def _screw(w,name,x,y,z,r=.003,mat='steel_light',part='fixed'):
    sign=1 if x>=0 else -1
    rings=[(x-sign*.00045,r*.88),(x,r),(x+sign*.00035,r*.94)]
    n=24;vs=[];fs=[]
    for xx,rad in rings:
        for k in range(n):
            a=TAU*k/n;vs.append((xx,y+rad*math.cos(a),z+rad*math.sin(a)))
    for j in range(2):
        for k in range(n):fs.append((j*n+k,j*n+(k+1)%n,(j+1)*n+(k+1)%n,(j+1)*n+k))
    fs += [tuple(reversed(range(n))),tuple(2*n+k for k in range(n))]
    obj=_add(w,name+' flush slotted head',(vs,fs),mat,part,smooth=False)
    from lane_m1911_realism import S,cut_profile
    ps=[((y-r*.73)*1000,(z-r*.12)*1000),((y+r*.73)*1000,(z-r*.12)*1000),((y+r*.73)*1000,(z+r*.12)*1000),((y-r*.73)*1000,(z+r*.12)*1000)]
    a,b=sorted(((x-sign*.00005)*1000,(x+sign*.001)*1000))
    cut_profile(S(w),obj,name+' slot',ps,a,b)
    return obj

# Rounded receiver continuous shell with bounded exterior ejection recess.
def _receiver(w,back=.060,front=-.130,z=.055,width=.025,mat='blued',port=True):
    obj=_stock(w,'Continuous machined receiver',[(back,width*.77,z-.016,z+.013),(back-.009,width,z-.020,z+.018),(front+.009,width,z-.020,z+.018),(front,width*.90,z-.017,z+.016)],mat,sides=40,exponent=.52)
    if port:
        from lane_m1911_realism import S,cut_profile
        port_back=back-.039
        port_front=max(front+.030,port_back-.092)
        ps=[(port_back*1000,(z+.011)*1000),((port_front+.006)*1000,(z+.011)*1000),(port_front*1000,(z+.005)*1000),(port_front*1000,(z-.003)*1000),((port_front+.006)*1000,(z-.007)*1000),((port_back-.005)*1000,(z-.007)*1000),((port_back+.003)*1000,(z-.002)*1000),((port_back+.003)*1000,(z+.005)*1000)]
        cut_profile(S(w),obj,'Right-side exterior port recess',ps,(width-.006)*1000,(width+.005)*1000)
        # Shallow dark interior stop is only a visual recess backing, no internal mechanism.
        backing=[(y/1000,zz/1000) for y,zz in ps]
        _metal(w,'Exterior port shadow floor',backing,.0003,'black_oxide',x=width-.0058,bevel=0)
        _metal(w,'Bolt exterior visible through recess',[(port_back-.008,z+.004),(port_front+.010,z+.004),(port_front+.010,z-.004),(port_back-.008,z-.004)],.0003,'steel_light','Bolt',x=width-.0054,bevel=0)
    return obj

# Rebuilt Winchester follows official side photo silhouette (uncheckered .30-30 Short Rifle).
def build_winchester(api):
    w=api.weapon('WinchesterLeverActionRifle','Winchester Model 94 Short Rifle','Historical & Hunting Rifles')
    scale=.965/1143
    def yz(px,pz):return ((515-px)*scale,(100-pz)*scale)
    def trace(ps):return [yz(*p) for p in ps]
    # Crown the photographed slab outline across its thickness without losing comb notch.
    outline=trace([(42,117),(106,110),(180,100),(240,91),(251,92),(270,106),(286,110),(300,109),(326,99),(357,88),(390,80),(423,78),(432,116),(401,129),(351,145),(290,166),(223,190),(153,215),(52,246)])
    from lane_m1911_realism import catmull
    outline=_bounded_outline(outline,3)
    def crowned_profile(name,ps,width,mat,part='fixed',crown=.002):
        # Constant-distance rolled perimeter, not whole-outline centroid shrink.
        # The latter amplified short comb corners and produced a fake beveled plaque.
        n=len(ps);area=sum(ps[i][0]*ps[(i+1)%n][1]-ps[(i+1)%n][0]*ps[i][1] for i in range(n));sgn=1 if area>0 else -1
        inward=[]
        for i,p in enumerate(ps):
            a=Vector(ps[i-1]);b=Vector(p);c=Vector(ps[(i+1)%n]);e0=(b-a).normalized();e1=(c-b).normalized()
            n0=Vector((-e0.y,e0.x))*sgn;n1=Vector((-e1.y,e1.x))*sgn
            bis=(n0+n1).normalized();den=max(.35,bis.dot(n0));inward.append(bis/den)
        radius=.0018;vs=[];rings=[]
        for sign in [-1,1]:
            for angle in [0,math.pi/6,math.pi/3,math.pi/2]:
                x=sign*(width/2-radius+radius*math.cos(angle));offset=radius*(1-math.sin(angle))
                rings.append((x,offset))
        for x,d in rings:
            vs.extend((x,p[0]+iv.x*d,p[1]+iv.y*d) for p,iv in zip(ps,inward))
        fs=[tuple(reversed(range(n))),tuple(4*n+i for i in range(n))]
        for a,b in [(0,1),(1,2),(2,3),(3,7),(7,6),(6,5),(5,4)]:
            for i in range(n):j=(i+1)%n;fs.append((a*n+i,a*n+j,b*n+j,b*n+i))
        ob=_add(w,name,(vs,fs),mat,part)
        for p in ob.data.polygons:p.use_smooth=len(p.vertices)==4
        return ob
    stocksections=[]
    for px,top,bottom,halfwidth in [(43,118,235,.017),(52,117,245,.020),(85,113,235,.022),(140,105,219,.024),(200,98,197,.023),(238,93,184,.021),(251,95,179,.020),(270,108,172,.018),(285,112,167,.016),(305,106,159,.015),(340,94,149,.015),(380,83,135,.017),(420,78,121,.019),(432,79,116,.017)]:
        stocksections.append((yz(px,0)[0],halfwidth,yz(0,bottom)[1],yz(0,top)[1]))
    _stock(w,'Continuous rounded walnut straight stock',stocksections,'walnut',sides=40,exponent=.9)
    butt=trace([(33,117),(41,116),(52,246),(45,250)])
    _metal(w,'Fitted hard rubber buttplate',butt,.037,'rubber',bevel=.0006)
    # Slab receiver side flats, stepped nose and shallow actual loading-gate recess.
    outline=trace([(431,55),(442,51),(573,51),(575,45),(590,45),(592,99),(565,100),(474,108),(442,115),(434,110),(429,85)])
    rec=_metal(w,'One-piece contoured machined receiver',outline,.033,'blued_polished',bevel=.0007)
    from lane_m1911_realism import S,cut_profile
    gate=trace([(516,77),(548,77),(553,80),(550,86),(517,88),(511,85),(511,81)])
    cut_profile(S(w),rec,'Loading gate bounded inset',[(a*1000,b*1000) for a,b in gate],14.7,18)
    _metal(w,'Loading gate recessed steel tongue',[(a,b) for a,b in gate],.0004,'blued','fixed',x=.015,bevel=.0002)
    # Top slab reveals longitudinal bolt strip between correctly thin receiver walls.
    bolt=trace([(463,47),(571,47),(570,53),(463,53)])
    _metal(w,'Visible top bolt strip',bolt,.021,'blued','Bolt',bevel=.0003);w.pivot('Bolt',(0,*yz(505,52)),'Y','translation')
    barrelz=yz(0,59)[1];back=yz(585,0)[0];front=yz(1173,0)[0]
    _barrel(w,back,front,.011,.0082,barrelz,'blued_polished')
    _add(w,'Continuous full length magazine tube',_lathe_y([(back,.008),(front+.004,.008),(front+.001,.0075)],yz(0,79)[1],sides=40),'blued')
    # Rounded oval forearm, subtly fuller at receiver, no sharp box corners.
    sections=[]
    for px,width,b,t in [(594,.020,99,59),(605,.022,99,59),(660,.023,98,59),(740,.022,97,59),(811,.020,96,59),(816,.018,94,60)]:
        y=yz(px,0)[0];sections.append((y,width,yz(0,b)[1],yz(0,t)[1]))
    _stock(w,'Walnut rifle forearm',sections,'walnut',sides=40,exponent=.9)
    _stock(w,'Form-fitting forearm end cap',[(yz(816,0)[0],.0188,yz(0,95)[1],yz(0,60)[1]),(yz(835,0)[0],.0175,yz(0,94)[1],yz(0,61)[1])],'blued_polished',sides=32,exponent=.85)
    _add(w,'Magazine band',_lathe_y([(yz(1044,0)[0],.009),(yz(1054,0)[0],.009)],yz(0,79)[1],sides=32),'blued')
    # Single continuous radiused steel lever web with two genuine negative openings.
    leverouter=trace([(480,108),(488,110),(488,126),(484,145),(475,157),(460,164),(442,165),(430,162),(425,173),(413,181),(382,190),(363,195),(349,193),(340,185),(338,174),(341,163),(349,155),(362,149),(406,133),(417,127),(420,112)])
    lever=_metal(w,'Continuous forged lever and trigger bow',_bounded_outline(leverouter,2),.010,'blued_polished','Lever',bevel=.00045)
    for name,points in [('Trigger bow opening',[(429,114),(478,113),(478,130),(474,143),(466,151),(454,155),(443,154),(434,148),(429,137)]),('Finger loop opening',[(414,140),(419,147),(419,160),(414,169),(404,174),(377,184),(363,188),(353,185),(347,177),(347,169),(353,163),(365,156)])]:
        ps=_bounded_outline(trace(points),3)
        cut_profile(S(w),lever,name,[(a*1000,b*1000) for a,b in ps],-8,8)
    w.pivot('Lever',(0,*yz(481,109)),'X','rotation')
    _sweep_add(w,'Curved trigger shoe',[(0,*yz(a,b)) for a,b in [(443,111),(443,124),(446,137),(454,145)]],.005,.0035,'blued_polished','Trigger',steps=4)
    w.pivot('Trigger',(0,*yz(443,111)),'X','rotation')
    _metal(w,'Exposed hammer spur',trace([(429,67),(423,62),(423,53),(415,49),(418,47),(432,51),(438,56),(434,63)]),.008,'blued','Hammer',bevel=.0004)
    w.pivot('Hammer',(0,*yz(431,63)),'X','rotation')
    for sign in [-1,1]:
        for px,pz,r in [(473,81,.0022),(474,94,.002),(562,94,.0021),(446,104,.002)]:
            y,z=yz(px,pz);_screw(w,'Receiver slotted screw',sign*.0168,y,z,r,'blued_polished')
    # Ref-specific low leaf irons, no overlarge generic ramp or decorative rear wings.
    ry=yz(647,0)[0];fy=yz(1149,0)[0]
    _metal(w,'Rear sight low leaf',[(ry+.021,barrelz+.008),(ry-.056,barrelz+.008),(ry-.061,barrelz+.010),(ry+.019,barrelz+.012)],.009,'blued',bevel=.00025)
    notch=[(-.007,barrelz+.011),(-.007,barrelz+.019),(-.004,barrelz+.019),(0,barrelz+.015),(.004,barrelz+.019),(.007,barrelz+.019),(.007,barrelz+.011)]
    _add(w,'Semi buckhorn notch',_front_prism(notch,.0028,ry),'blued',bevel=.0002)
    _metal(w,'Front sight base',[(fy+.009,barrelz+.007),(fy-.009,barrelz+.007),(fy-.008,barrelz+.010),(fy+.006,barrelz+.011)],.011,'blued',bevel=.00025)
    _metal(w,'Front sight blade',[(fy+.004,barrelz+.011),(fy-.004,barrelz+.011),(fy-.004,barrelz+.018),(fy+.003,barrelz+.018)],.0025,'blued',bevel=.0002)
    _add(w,'Tiny brass sight bead',_ellipsoid((0,fy-.003,barrelz+.018),(.0012,.0012,.0012),6,12),'brass')
    return _finish_refined(w,notes='Reference-led exterior rebuild from official Winchester Model 94 Short Rifle side photograph, fixed walnut/no checkering configuration; only overall visual dimensions. Original art mesh with continuous crowned stock, shallow recessed gate, realistic double-area lever silhouette, low fixed irons. No functional internal components or manufacturing specifications.')


ALL_BUILDERS=[('SingleShotSurvivalRifle',build_survival),('Musket',build_musket),('BoltActionHuntingRifle',build_hunting_bolt),('LeeEnfield',build_lee_enfield),('WinchesterLeverActionRifle',build_winchester),('Blunderbuss',build_blunderbuss),('SingleShotBreakActionRifle',build_break_action)]

def build_all(api,only=None):
    selected=set(only) if only is not None else None
    return [fn(api) for ident,fn in ALL_BUILDERS if selected is None or ident in selected]


def _finish_refined(w,notes=''):
    if w.id=='Blunderbuss':
        # Historic museum silhouette is compact; remove cartoon oversized trumpet/lock/stock height.
        # Uniform transverse art rescale keeps round barrel sections round.
        from mathutils import Vector
        for objs in w.parts.values():
            for obj in objs:
                mat=obj.matrix_world.copy();inv=mat.inverted()
                for v in obj.data.vertices:
                    p=mat@v.co;p.x*=.64;p.y*=.94;p.z=.062+(p.z-.062)*.64;v.co=inv@p
                obj.data.update()
        for part,pivot in w.pivots.items():
            x,y,z=pivot['position'];pivot['position']=[x*.64,y*.94,.062+(z-.062)*.64]
        notes+=' Proportions corrected against Royal Museums Greenwich AAA2515 exterior; compact brass muzzle flare and restrained transverse profile, not the oversized fantasy trumpet prototype.'
    record=w.finish(notes)
    record['art_revision']='20261027 reference-led continuous-surface realism pass'
    return record


def _bounded_outline(ps,steps=3):
    out=[];n=len(ps);tangents=[]
    for i,b in enumerate(ps):
        a=Vector(ps[i-1]);b=Vector(b);c=Vector(ps[(i+1)%n]);t=(c-a)*.5
        cap=.6*min((b-a).length,(c-b).length)
        if t.length>cap:t=t.normalized()*cap
        tangents.append(t)
    for i,b in enumerate(ps):
        b=Vector(b);c=Vector(ps[(i+1)%n]);m0=tangents[i];m1=tangents[(i+1)%n]
        for j in range(steps):
            t=j/steps;t2=t*t;t3=t2*t
            out.append(tuple((2*t3-3*t2+1)*b+(t3-2*t2+t)*m0+(-2*t3+3*t2)*c+(t3-t2)*m1))
    return out

# Historical exterior silhouette cleanup after actual render review.
_original_metal=_metal

def _metal(w,name,poly,width,mat='blued',part='fixed',x=0,bevel=.0007):
    if w.id in ('Musket','Blunderbuss'):
        if name in ('Lock plate','Flintlock side plate'):
            poly=[(.098,.045),(.087,.052),(-.052,.051),(-.078,.041),(-.064,.022),(-.027,.012),(.064,.013),(.094,.025)]
            poly=_bounded_outline(poly,4);mat='steel_light';bevel=.00035
        elif name in ('Flint cock swan neck','Flint cock'):
            poly=[(.039,.029),(.051,.029),(.059,.035),(.060,.044),(.052,.055),(.045,.063),(.047,.074),(.057,.086),(.057,.098),(.049,.106),(.035,.105),(.031,.096),(.039,.087),(.039,.078),(.034,.064),(.030,.050),(.030,.039)]
            poly=_bounded_outline(poly,4);mat='steel_light';bevel=.0003;width=.007
            _screw(w,'Rounded cock pivot exterior',x+.004,.044,.040,.006,'steel_light',part)
        elif 'frizzen' in name.lower():
            poly=_bounded_outline(poly,3);mat='steel_light';bevel=.00025
        elif name in ('Visible flint','Flint face'):
            mat='rubber'
        elif name in ('Cock upper jaw','Cock jaws'):
            poly=_bounded_outline(poly,2);mat='steel_light';bevel=.0003
    return _original_metal(w,name,poly,width,mat,part,x,bevel)

_original_finish_refined=_finish_refined

def _finish_refined(w,notes=''):
    if w.id=='SingleShotSurvivalRifle':
        # Hand-planed uneven outer surface, not a pristine factory sporter stock.
        for objs in w.parts.values():
            for obj in objs:
                if any(key in obj.name for key in ('Hand shaped salvage stock','Short uneven foregrip')):
                    for v in obj.data.vertices:
                        p=v.co;amount=.0007*math.sin(p.y*107+1.8)*math.sin(p.z*159+.4)
                        p.x+=amount*(1 if p.x>=0 else -1)
                        if p.z<-.01:p.z+=.0005*math.sin(p.y*193+p.x*71)
                    obj.data.update()
                    base=obj.data.materials[0];key=base.name+'_HandPlaned'
                    mat=bpy.data.materials.get(key)
                    if mat is None:
                        mat=base.copy();mat.name=key;bs=mat.node_tree.nodes.get('Principled BSDF')
                        for link in list(mat.node_tree.links):
                            if link.to_node==bs and link.to_socket==bs.inputs['Roughness']:mat.node_tree.links.remove(link)
                        bs.inputs['Roughness'].default_value=.72;bs.inputs['Coat Weight'].default_value=0
                    obj.data.materials[0]=mat
                if 'exterior weld' in obj.name:
                    obj.data.materials[0]=w.api.materials['steel_dark']
    return _original_finish_refined(w,notes)

# Item Studio longgun-only surface pass. Does not change shared source materials.
def _longgun_surface_finish(w, notes='', mode=''):
    from pathlib import Path
    photo=Path(__file__).resolve().parents[3]/'materials'/'photographic'
    replacements={}
    for objects in w.parts.values():
        for obj in objects:
            for index,base in enumerate(list(obj.data.materials)):
                key=base.name
                if key not in replacements:
                    mat=base.copy();mat.name=base.name+'_ItemLonggun';bs=mat.node_tree.nodes.get('Principled BSDF');links=mat.node_tree.links
                    if any(s in key.lower() for s in ['wood','walnut']):
                        for socket in ['Base Color','Normal','Roughness']:
                            for link in list(bs.inputs[socket].links):links.remove(link)
                        for suffix,socket,space in [('col','Base Color','sRGB'),('rough','Roughness','Non-Color'),('nor_gl','Normal','Non-Color')]:
                            tex=mat.node_tree.nodes.new('ShaderNodeTexImage');tex.image=bpy.data.images.load(str(photo/('fine_grained_wood_'+suffix+'_1k.png')),check_existing=True);tex.image.colorspace_settings.name=space;tex.image.pack()
                            if socket=='Normal':
                                normal=mat.node_tree.nodes.new('ShaderNodeNormalMap');normal.inputs['Strength'].default_value=.12;links.new(tex.outputs['Color'],normal.inputs['Color']);links.new(normal.outputs['Normal'],bs.inputs[socket])
                            elif socket=='Roughness':
                                remap=mat.node_tree.nodes.new('ShaderNodeMapRange');remap.inputs['To Min'].default_value=.38;remap.inputs['To Max'].default_value=.62;links.new(tex.outputs['Color'],remap.inputs['Value']);links.new(remap.outputs['Result'],bs.inputs[socket])
                            else:links.new(tex.outputs['Color'],bs.inputs[socket])
                        bs.inputs['Coat Weight'].default_value=.08
                    elif any(s in key.lower() for s in ['steel','blued']):
                        for link in list(bs.inputs['Roughness'].links):links.remove(link)
                        bs.inputs['Roughness'].default_value=.36
                    mat.use_backface_culling=True;replacements[key]=mat
                obj.data.materials[index]=replacements[key]
    return w.finish(notes+' Item Studio exterior revision: locally calibrated fine-grained wood, restrained metal roughness; no functional internals.')
