"""Reference-led realism revision of external-only game-art props. Metres, Z up, -Y forward, X right.
Single assembled defaults; no functional internals or accessory variants.
Silhouette references: H&K MP5/G36 manufacturer catalogue; Colt RO901 catalogue;
Smithsonian Uzi Model B; NPS Springfield Armory M14; museum AKM/FAL/MAC10 imagery.
All visible moving components are separate visual-animation meshes, not mechanisms.
"""
import math


class _ExternalEnvelope:
    """Art-proportion pass: compress schematic vertical spacing, preserve round tubes.
    This is not a mechanically dimensioned model. External lengths stay unchanged.
    """
    def __init__(self,w,zscale): self._w=w; self.s=zscale
    def p(self,v): return (v[0],v[1],v[2]*self.s)
    def mesh(self,n,vertices,faces,**kw): return self._w.mesh(n,[self.p(v) for v in vertices],faces,**kw)
    def profile(self,n,yz,width,**kw): return self._w.profile(n,[(y,z*self.s) for y,z in yz],width,**kw)
    def box(self,n,c,size,**kw): return self._w.box(n,self.p(c),(size[0],size[1],size[2]*self.s),**kw)
    def cylinder(self,n,a,b,radius,**kw): return self._w.cylinder(n,self.p(a),self.p(b),radius,**kw)
    def tube(self,n,a,b,outer_radius,inner_radius,**kw): return self._w.tube(n,self.p(a),self.p(b),outer_radius,inner_radius,**kw)
    def sphere(self,n,c,scale,**kw): return self._w.sphere(n,self.p(c),(scale[0],scale[1],scale[2]*self.s),**kw)
    def line(self,n,pts,radius,**kw): return self._w.line(n,[self.p(p) for p in pts],radius,**kw)
    def pivot(self,part,p,**kw): return self._w.pivot(part,self.p(p),**kw)
    def finish(self,**kw): return self._w.finish(**kw)

# Authored rounded-rectangle/elliptical sections rather than swollen generic tubes.
# Each transition is monotone interpolated to preserve reference silhouette landmarks.
def _sections(ss, steps=3):
    out=[]
    for a,b in zip(ss,ss[1:]):
        for j in range(steps):
            t=j/steps; u=t*t*(3-2*t)
            out.append((a[0]*(1-t)+b[0]*t,)+tuple(x*(1-u)+y*u for x,y in zip(a[1:],b[1:])))
    return out+[ss[-1]]

def _monotone_sections(ss,steps=4):
    # Continuous-slope interpolation avoids repeated stationary kinks in curved magazines.
    dims=len(ss[0]);tans=[[0.0]*dims for _ in ss]
    for k in range(1,dims):
        slopes=[(b[k]-a[k])/(b[0]-a[0]) for a,b in zip(ss,ss[1:])]
        tans[0][k]=slopes[0];tans[-1][k]=slopes[-1]
        for i in range(1,len(ss)-1):
            a,b=slopes[i-1],slopes[i]
            tans[i][k]=0 if a*b<=0 else 2*a*b/(a+b)
    out=[]
    for i,(a,b) in enumerate(zip(ss,ss[1:])):
        h=b[0]-a[0]
        for j in range(steps):
            t=j/steps;t2=t*t;t3=t2*t
            out.append((a[0]+h*t,)+tuple((2*t3-3*t2+1)*a[k]+(t3-2*t2+t)*h*tans[i][k]+(-2*t3+3*t2)*b[k]+(t3-t2)*h*tans[i+1][k] for k in range(1,dims)))
    return out+[ss[-1]]

def _section_ring(rx,rz,sides=32,roundness=.27):
    # Four tangent quarter circles joined by true flat side faces.
    pts=[]; r=min(rx,rz)*roundness
    corners=[(rx-r,rz-r,0),(-rx+r,rz-r,90),(-rx+r,-rz+r,180),(rx-r,-rz+r,270)]
    for cx,cz,base in corners:
        for i in range(sides//4):
            a=math.radians(base+i*90/(sides//4-1))
            pts.append((cx+r*math.cos(a),cz+r*math.sin(a)))
    return pts

def _vented_forearm(w,name,sections,mat,part,kind):
    # Outer and inner skins with bridged opening borders: actual negative vent spaces.
    # Only hollow cosmetic shell, no functional internals.
    sides=32;vs=[]
    centers=[-.260-i*.034 for i in range(6)] if kind=='g36' else [-.237-i*.031 for i in range(7)]
    ys=sorted(set([v[0] for v in sections]+[c+d for c in centers for d in (-.0105,.0105)]),reverse=True)
    ss=[]
    for y in ys:
        for a,b in zip(sections,sections[1:]):
            if b[0]<=y<=a[0]:
                t=(y-a[0])/(b[0]-a[0]);ss.append((y,)+tuple(x*(1-t)+z*t for x,z in zip(a[1:],b[1:])));break
    for shrink in (0,.0025):
        for y,z,rx,rz in ss:
            for i in range(sides):
                a=math.tau*i/sides
                vs.append(((rx-shrink)*math.cos(a),y,z+(rz-shrink)*math.sin(a)))
    off=len(ss)*sides;outer=[]
    for j in range(len(ss)-1):
        y=(ss[j][0]+ss[j+1][0])/2
        for i in range(sides):
            a=math.tau*(i+.5)/sides
            remove=any(abs(y-c)<.01050001 for c in centers) and abs(math.cos(a))>.82 and .08<math.sin(a)<.62
            if not remove:
                k=(i+1)%sides;outer.append((j*sides+i,j*sides+k,(j+1)*sides+k,(j+1)*sides+i))
    from collections import Counter
    edges=Counter(tuple(sorted((a,b))) for f in outer for a,b in zip(f,f[1:]+f[:1]))
    fs=outer+[tuple(off+i for i in reversed(f)) for f in outer]
    fs.extend((a,b,off+b,off+a) for (a,b),n in edges.items() if n==1)
    return w.mesh(name,vs,fs,mat=mat,part=part,bevel=0,smooth=True,weighted=True)

def _m16_vented_forend(w,name,sections,mat,part):
    centers=[-.208-i*.020 for i in range(10)]
    stations=sorted(set([v[0] for v in sections]+[c+d for c in centers for d in (-.0055,.0055)]),reverse=True)
    ss=[]
    for y in stations:
        for a,b in zip(sections,sections[1:]):
            if b[0]<=y<=a[0]:
                t=(y-a[0])/(b[0]-a[0]);ss.append((y,)+tuple(x*(1-t)+z*t for x,z in zip(a[1:],b[1:])));break
    sides=40;vs=[]
    for shrink in (0,.0022):
        for y,z,rx,rz in ss:
            vs.extend(((rx-shrink)*math.cos(i*math.tau/sides),y,z+(rz-shrink)*math.sin(i*math.tau/sides)) for i in range(sides))
    off=len(ss)*sides;outer=[]
    for j in range(len(ss)-1):
        y=(ss[j][0]+ss[j+1][0])/2
        for i in range(sides):
            a=(i+.5)*math.tau/sides
            omit=any(abs(y-c)<.0056 for c in centers) and abs(math.sin(a))>.98
            if not omit:
                k=(i+1)%sides;outer.append((j*sides+i,j*sides+k,(j+1)*sides+k,(j+1)*sides+i))
    from collections import Counter
    edges=Counter(tuple(sorted((a,b))) for f in outer for a,b in zip(f,f[1:]+f[:1]))
    fs=outer+[tuple(off+i for i in reversed(f)) for f in outer]
    fs.extend((a,b,off+b,off+a) for (a,b),count in edges.items() if count==1)
    return w.mesh(name,vs,fs,mat=mat,part=part,bevel=0,smooth=True,weighted=True)

def _profile_ring(w,name,outer,inner,width,mat='steel_dark'):
    n=len(outer);assert len(inner)==n
    vs=[(x,y,z) for x in (-width/2,width/2) for loop in (outer,inner) for y,z in loop];fs=[]
    for i in range(n):
        j=(i+1)%n
        fs.extend([(i,j,n+j,n+i),(2*n+i,3*n+i,3*n+j,2*n+j),(i,2*n+i,2*n+j,j),(n+i,n+j,3*n+j,3*n+i)])
    return w.mesh(name,vs,fs,mat=mat,bevel=.00065,smooth=True,weighted=True)

def loft_y(w,name,sections,mat='polymer',part='fixed',sides=32,pocket=None):
    if name=='Rifle_handguard':return _m16_vented_forend(w,name,sections,mat,part)
    if name in ("Long_polymer_handguard","Tapered_handguard"):
        return _vented_forearm(w,name,sections,mat,part,"g36" if name.startswith("Long") else "fal")
    round_names=('upper','cover','tube','handguard','barrel','collar','foregrip')
    elliptical=any(k in name.lower() for k in round_names)
    # MP5 tropical forend has rounded corners but defined flat flanks and underside.
    if 'tropical' in name.lower():elliptical=False
    # Preserve explicit pocket station edges; avoid changing its coordinates.
    ss=sections if pocket else _sections(sections,3)
    vs=[]
    for y,z,rx,rz in ss:
        if elliptical:
            ring=[(rx*math.cos(i*math.tau/sides),rz*math.sin(i*math.tau/sides)) for i in range(sides)]
        else:ring=_section_ring(rx,rz,sides,.45 if 'stock' in name.lower() else .24)
        vs.extend((x,y,z+zz) for x,zz in ring)
    fs=[tuple(reversed(range(sides))),tuple((len(ss)-1)*sides+i for i in range(sides))];patch=[]
    for j in range(len(ss)-1):
        for i in range(sides):
            k=(i+1)%sides;f=(j*sides+i,j*sides+k,(j+1)*sides+k,(j+1)*sides+i)
            # Source pocket angular regions were authored at 24 sides.
            hit=pocket and pocket[0][0]<(ss[j][0]+ss[j+1][0])/2<pocket[0][1] and int(i*24/sides) in pocket[1]
            (patch if hit else fs).append(f)
    if patch:
        from collections import Counter
        used=sorted(set(v for f in patch for v in f));remap={}
        for v in used:
            x,y,z=vs[v];remap[v]=len(vs);vs.append((x-pocket[2],y,z))
        edges=Counter(tuple(sorted((a,b))) for f in patch for a,b in zip(f,f[1:]+f[:1]))
        fs += [tuple(remap[v] for v in f) for f in patch]
        fs += [(a,b,remap[b],remap[a]) for (a,b),count in edges.items() if count==1]
        used=sorted(set(v for f in fs for v in f));mp={v:i for i,v in enumerate(used)}
        vs=[vs[v] for v in used];fs=[tuple(mp[v] for v in f) for f in fs]
    return w.mesh(name,vs,fs,mat=mat,part=part,bevel=.00025,smooth=True,weighted=True)


def pocket_profile(w,name,outline,width,hole,anchors=(0,1,4,5),depth=.006,mat='blued'):
    """Closed profile with shallow right-side cosmetic recess; no working internals."""
    n=len(outline); vs=[(x,y,z) for x in (-width/2,width/2) for y,z in outline]
    fs=[tuple(reversed(range(n)))]
    fs += [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
    rim=len(vs); vs += [(width/2,y,z) for y,z in hole]
    back=len(vs); vs += [(width/2-depth,y,z) for y,z in hole]
    for k in range(4):
        a,b=anchors[k],anchors[(k+1)%4]; path=[a]
        while path[-1]!=b: path.append((path[-1]+1)%n)
        fs.append(tuple(n+i for i in path)+(rim+(k+1)%4,rim+k))
        fs.append((rim+k,rim+(k+1)%4,back+(k+1)%4,back+k))
    fs.append(tuple(back+k for k in range(4)))
    return w.mesh(name,vs,fs,mat=mat,bevel=.0006,smooth=True)

def _mag_ring(rx,ry):
    # Formed stamped-steel side walls: shallow flutes cut into the profile, not rods.
    flank=[(-.92,0)]
    for center in (-.56,0,.56):
        flank.extend([(center-.10,0),(center-.055,-.00065),(center+.055,-.00065),(center+.10,0)])
    flank.append((.92,0))
    right=[(rx+d,ry*t) for t,d in flank]
    end=[(rx*.88,ry),(-rx*.88,ry)]
    left=[(-rx-d,ry*t) for t,d in reversed(flank)]
    return right+end+left+[(-rx*.88,-ry),(rx*.88,-ry)]

def loft_z(w,name,sections,mat='polymer',part='fixed',sides=32):
    ss=_monotone_sections(sections,4) if name in {'Curved_steel_magazine','Polymer_curved_magazine'} else _sections(sections,3)
    vs=[]
    for z,y,rx,ry in ss:
        ring=_mag_ring(rx,ry) if part=='magazine' else _section_ring(rx,ry,sides,.50)
        vs.extend((x,y+yy,z) for x,yy in ring)
    sides=len(ring)
    fs=[tuple(reversed(range(sides))),tuple((len(ss)-1)*sides+i for i in range(sides))]
    for j in range(len(ss)-1):
        for i in range(sides):
            k=(i+1)%sides;fs.append((j*sides+i,j*sides+k,(j+1)*sides+k,(j+1)*sides+i))
    return w.mesh(name,vs,fs,mat=mat,part=part,bevel=0,smooth=True,weighted=True)


def pin(w,name,y,z,width=.052,r=.003,mat='steel_light',part='fixed'):
    w.cylinder(name,(-width/2,y,z),(width/2,y,z),r,mat=mat,vertices=20,part=part)

def screws(w,coords,x=.024,r=.003):
    for i,(y,z) in enumerate(coords):
        for s in (-1,1):
            w.cylinder('Pin_%d_%s'%(i,s),(s*x,y,z),(s*(x+.0014),y,z),r,mat='steel_dark',vertices=20)
            w.line('Pin_slot_%d_%s'%(i,s),[(s*(x+.0017),y-r*.55,z),(s*(x+.0017),y+r*.55,z)],.00028,mat='steel_light')

def _round_path(points,passes=2):
    for _ in range(passes):
        points=[(a[0]*t+b[0]*(1-t),a[1]*t+b[1]*(1-t)) for a,b in zip(points,points[1:]+points[:1]) for t in (.82,.18)]
    return points

def trigger(w,y,z,guard_points,mat='steel_dark',rootrise=.006):
    pts=_round_path(guard_points,2);vs=[];n=len(pts);width=.010;thick=.0026
    for i,(py,pz) in enumerate(pts):
        a,b=pts[(i-1)%n],pts[(i+1)%n];dy,dz=b[0]-a[0],b[1]-a[1];l=math.hypot(dy,dz);ny,nz=-dz/l,dy/l
        vs.extend([(sx*width/2,py+sgn*ny*thick/2,pz+sgn*nz*thick/2) for sx,sgn in [(-1,-1),(1,-1),(1,1),(-1,1)]])
    fs=[]
    for i in range(n):
        for j in range(4):fs.append((i*4+j,i*4+(j+1)%4,((i+1)%n)*4+(j+1)%4,((i+1)%n)*4+j))
    w.mesh('Formed_flat_trigger_guard',vs,fs,mat=mat,bevel=.00025,smooth=True)
    w.profile('Curved_trigger_shoe',[(y-.006,z+.002+rootrise),(y-.008,z-.009),(y-.004,z-.021),(y+.004,z-.027),(y+.006,z-.024),(y+.001,z-.015),(y+.001,z+rootrise)],.007,mat='steel_dark',bevel=.0007,part='trigger')
    w.pivot('trigger',(0,y,z),axis='X',motion='rotation')


def aperture(w,name,y,z,r=.009):
    w.tube(name,(0,y-.003,z),(0,y+.003,z),r,r*.42,mat='steel_dark',vertices=32)

def sight_hood(w,y,z,r=.017):
    w.tube('Front_sight_hood',(0,y-.005,z),(0,y+.005,z),r,r-.0032,mat='steel',vertices=32)
    w.box('Front_sight_post',(0,y,z-r*.27),(.0035,.004,r*1.2),mat='steel_dark',bevel=.0004)

def muzzle(w,y1,y2,z,r=.011):
    w.tube('Muzzle_exterior',(0,y1,z),(0,y2,z),r,r*.4,mat='steel_dark',vertices=32)
    w.cylinder('Bore_dark_recess',(0,y2+.006,z),(0,y2+.007,z),r*.39,mat='rubber',vertices=24)

def groove_mag(w,sections,width,mat='steel',count=3):
    # Flutes are now integrated into the closed magazine mesh by loft_z.
    return None


def finish(w,notes,mag=(0,-.1,.035),bolt=(0,.03,.11)):
    w.pivot('magazine',mag,axis='Z',motion='translation')
    w.pivot('bolt',bolt,axis='Y',motion='translation')
    return w.finish(notes=notes+' External visual prop only; fixed iron-sight configuration; trigger, external bolt/charging handle, and magazine separated.')


def _m16_y(y):
    old=(-.583,-.423,-.175,.142,.438);new=(-.615,-.420,-.105,.082,.389)
    for a,b,c,d in zip(old,old[1:],new,new[1:]):
        if y<=b:return c+(y-a)/(b-a)*(d-c)
    return new[-1]+(y-old[-1])

def _m16_reference_proportions(raw):
    # Exterior photo landmark ratios from the Colt 2020 R0901 product sheet.
    # Shorter receiver, longer rifle-length fore-end, unchanged magazine depth.
    for part,objs in raw.parts.items():
        for obj in objs:
            inv=obj.matrix_world.inverted()
            for v in obj.data.vertices:
                co=obj.matrix_world@v.co
                if part=='magazine':co.y+=_m16_y(-.102)+.102
                elif any(n in obj.name for n in ('A2_pistol_grip','Finger_shelf')):co.y+=_m16_y(.100)-.100
                else:co.y=_m16_y(co.y)
                v.co=inv@co
            obj.data.update()
    for p in raw.pivots.values():p['position'][1]=_m16_y(p['position'][1])

class _ArtSurface:
    def __init__(self,w):self.w=w
    def __getattr__(self,key):return getattr(self.w,key)
    def finish(self,**kwargs):
        if self.w.id=='M16A4':_m16_reference_proportions(self.w)
        return self.w.finish(**kwargs)
    def line(self,name,*args,**kwargs):
        if name in {'Grip_stipple_band','Grip_texture','Grip_texture_strip','Grip_panel_groove','Receiver_side_stamping','Cover_press_crease'}:return None
        if name in {'Magazine_stamp','Magazine_flute','Magazine_stamp_'}:return None
        return self.w.line(name,*args,**kwargs)
    def box(self,name,*args,**kwargs):
        if name in {'Upper_cooling_slot','Lower_cooling_slot'}:return None
        return self.w.box(name,*args,**kwargs)
    def profile(self,name,*args,**kwargs):
        if name=='Handguard_vent':return None
        return self.w.profile(name,*args,**kwargs)
class _ArtAPI:
    def __init__(self,api):
        self.api=api
        if hasattr(api,'materials') and 'bakelite' not in api.materials:
            m=api.materials['polymer'].copy();m.name='PI_Brown_Phenolic_Grip'
            bs=m.node_tree.nodes.get('Principled BSDF')
            for link in list(bs.inputs['Base Color'].links):m.node_tree.links.remove(link)
            bs.inputs['Base Color'].default_value=(.105,.031,.013,1);bs.inputs['Metallic'].default_value=0
            m.diffuse_color=(.105,.031,.013,1)
            api.materials['bakelite']=m
        if hasattr(api,'materials') and 'magazine_gray' not in api.materials:
            m=api.materials['aluminum'].copy();m.name='PI_Anodized_Magazine_Gray'
            bs=m.node_tree.nodes.get('Principled BSDF')
            for socket in ('Base Color','Roughness'):
                for link in list(bs.inputs[socket].links):m.node_tree.links.remove(link)
            bs.inputs['Base Color'].default_value=(.068,.073,.078,1);bs.inputs['Roughness'].default_value=.61;bs.inputs['Metallic'].default_value=.8
            m.diffuse_color=(.068,.073,.078,1);m.roughness=.61;api.materials['magazine_gray']=m
    def weapon(self,*args,**kwargs):return _ArtSurface(self.api.weapon(*args,**kwargs))

def cut_visual_recess(w,obj,name,outline,xlo,xhi):
    """Only a shallow external art recess; no functioning internal components."""
    import bpy,bmesh
    n=len(outline);vs=[(x,y,z) for x in (xlo,xhi) for y,z in outline]
    fs=[tuple(reversed(range(n))),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
    me=bpy.data.meshes.new(name);me.from_pydata(vs,[],fs);me.update()
    bm=bmesh.new();bm.from_mesh(me);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(me);bm.free()
    cutter=bpy.data.objects.new(name,me);bpy.context.scene.collection.objects.link(cutter)
    bpy.ops.object.select_all(action='DESELECT');obj.select_set(True);bpy.context.view_layer.objects.active=obj
    mod=obj.modifiers.new(name,'BOOLEAN');mod.operation='DIFFERENCE';mod.solver='EXACT';mod.object=cutter
    bpy.ops.object.modifier_apply(modifier=mod.name);bpy.data.objects.remove(cutter,do_unlink=True)
    if not me.users:bpy.data.meshes.remove(me)
    bm=bmesh.new();bm.from_mesh(obj.data);bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=1e-7);bmesh.ops.dissolve_degenerate(bm,edges=list(bm.edges),dist=1e-7);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(obj.data);bm.free();obj.select_set(False)

def _rounded_rectangle(y0,y1,z0,z1,r,steps=4):
    ps=[]
    for y,z,a0 in [(y1-r,z1-r,0),(y0+r,z1-r,90),(y0+r,z0+r,180),(y1-r,z0+r,270)]:
        for i in range(steps+1):
            a=math.radians(a0+i*90/steps);ps.append((y+r*math.cos(a),z+r*math.sin(a)))
    return ps

def mp5_stamped_upper(w):
    # Flattened side flanks and a rolled upper crown, closed underneath.
    cross=[(-.020,.070),(.020,.070),(.023,.076),(.023,.095),(.022,.105)]
    cross += [(.022*math.cos(a),.104+.020*math.sin(a)) for a in [i*math.pi/12 for i in range(1,12)]]
    cross += [(-.022,.105),(-.023,.095),(-.023,.076)]
    n=len(cross);vs=[(x,y,z) for y in (.123,-.164) for x,z in cross]
    fs=[tuple(reversed(range(n))),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
    obj=w.mesh('Stamped_receiver_closed_rolled_crown',vs,fs,mat='blued',bevel=.0006,smooth=True,weighted=True)
    cut_visual_recess(w,obj,'Bounded_ejection_window',_rounded_rectangle(-.094,-.025,.091,.114,.0035),.012,.030)
    return obj

def mp5_polymer_housing(w):
    # Continuous trigger housing and canted grip contour, no rectangular lower plus grip seam.
    outline=[(.119,.076),(.104,.079),(-.052,.079),(-.060,.071),(-.060,.049),(-.052,.042),(-.035,.036),(.025,.035),(.040,.031),(.050,.020),(.057,-.004),(.068,-.034),(.082,-.072),(.088,-.090),(.097,-.095),(.124,-.094),(.130,-.087),(.123,-.069),(.110,-.034),(.095,.004),(.085,.027),(.079,.043),(.093,.048),(.115,.051)]
    # Small bounded corner smoothing preserves the purposeful moulded contour.
    points=[]
    for i,b in enumerate(outline):
        a=outline[i-1];c=outline[(i+1)%len(outline)]
        points.extend([(a[0]*.10+b[0]*.90,a[1]*.10+b[1]*.90),(b[0]*.90+c[0]*.10,b[1]*.90+c[1]*.10)])
    obj=w.profile('Continuous_molded_lower_and_grip',points,.039,mat='polymer',bevel=.0032)
    # Width tapers at heel and shoulder, with an ergonomic palm swell between.
    # Apply only to the grip portion of the already continuous closed shell.
    for v in obj.data.vertices:
        if v.co.z<.02:
            t=max(0,min(1,(.02-v.co.z)/.115));v.co.x*=.92+.13*math.sin(math.pi*t)
    obj.data.update()
    return obj

def build_mp5(api):
    w=api.weapon('MP5','MP5','Submachine Gun')
    # MP5A2: rounded stamped upper with low polymer trigger housing and full stock.
    mp5_stamped_upper(w)
    mp5_polymer_housing(w)
    w.profile('Stamped_magwell',[(-.145,.085),(-.073,.085),(-.071,.055),(-.084,.044),(-.130,.044),(-.144,.055)],.033,mat='blued',bevel=.0012)
    loft_y(w,'A2_fixed_stock',[(.105,.083,.021,.029),(.133,.082,.021,.027),(.160,.078,.021,.029),(.187,.068,.023,.035),(.225,.054,.026,.047),(.270,.042,.028,.059),(.315,.034,.028,.069),(.337,.033,.029,.072)],'polymer')
    loft_y(w,'Stock_buttpad',[(.334,.033,.030,.074),(.345,.032,.031,.074)],'rubber')
    for z in (-.022,-.006,.010,.026,.042,.058,.074):
        w.line('Buttpad_horizontal',[(x,.346,z) for x in (-.020,.020)],.0012,mat='polymer')
    loft_y(w,'Tapered_tropical_handguard',[(-.148,.080,.025,.030),(-.158,.078,.028,.032),(-.179,.078,.030,.033),(-.236,.081,.028,.031),(-.278,.088,.023,.026),(-.295,.094,.019,.020),(-.300,.094,.019,.020)],'polymer')
    w.cylinder('Exposed_barrel',(0,-.277,.097),(0,-.328,.097),.009,mat='steel_dark',vertices=32)
    muzzle(w,-.326,-.343,.097,.010)
    w.cylinder('Cocking_tube',(0,-.128,.123),(0,-.289,.123),.009,mat='blued',vertices=32)
    w.cylinder('Front_trunnion_ring',(0,-.293,.095),(0,-.306,.095),.018,mat='blued',vertices=32)
    w.profile('Front_sight_tower',[(-.306,.099),(-.287,.099),(-.287,.119),(-.290,.134),(-.300,.134),(-.303,.117)],.011,mat='blued',bevel=.001)
    sight_hood(w,-.296,.142,.016)
    w.profile('Rear_sight_pedestal',[(.048,.120),(.088,.120),(.084,.128),(.052,.128)],.027,mat='blued',bevel=.002)
    drum=w.cylinder('Diopter_drum',(0,.068,.128),(0,.068,.145),.012,mat='steel_dark',vertices=40,radius2=.0105)
    # Exterior aperture represented as real transverse recess, not black circle on a peg.
    cut_visual_recess(w,drum,'Rear_diopter_side_aperture',_rounded_rectangle(.064,.072,.136,.141,.0018),-.016,.016)
    w.tube('Diopter_top_lip',(0,.068,.144),(0,.068,.146),.0108,.0088,mat='steel_dark',vertices=32)
    for s in (-1,1):
        w.line('Receiver_pressed_channel',[(s*.0255,.110,.086),(s*.0255,-.125,.086)],.0015,mat='steel_dark')
        w.line('Handguard_mold_seam',[(s*.028,-.17,.052),(s*.027,-.253,.055)],.0006,mat='rubber')
    w.profile('Ejection_port_shadow',[(-.093,.092),(-.026,.092),(-.026,.113),(-.093,.113)],.001,x=.0125,mat='rubber',bevel=.001)
    w.profile('Visible_bolt',[(-.091,.095),(-.028,.095),(-.028,.110),(-.091,.110)],.001,x=.0135,mat='steel',bevel=.0007,part='bolt')
    w.box('Cocking_slot',(-.009,-.195,.132),(.013,.090,.004),mat='steel_dark',bevel=.0007)
    w.cylinder('Charging_handle_stem',(-.006,-.215,.132),(-.033,-.215,.132),.004,mat='steel',part='bolt')
    w.cylinder('Charging_handle_grip',(-.034,-.223,.132),(-.034,-.206,.132),.006,mat='polymer',part='bolt')
    loft_z(w,'Curved_30rd_magazine',[(.059,-.106,.013,.019),(.022,-.110,.0135,.020),(-.018,-.119,.0135,.020),(-.059,-.133,.0135,.020),(-.101,-.151,.0135,.020)],'steel_dark','magazine')
    groove_mag(w,[(.038,-.123,-.089),(-.006,-.132,-.096),(-.050,-.149,-.113),(-.092,-.166,-.132)],.027,'blued',2)
    w.profile('Magazine_floorplate',[(-.172,-.100),(-.132,-.108),(-.131,-.111),(-.173,-.103)],.028,mat='steel_dark',bevel=.001,part='magazine')
    w.profile('Magazine_release_paddle',[(-.074,.044),(-.065,.038),(-.067,.018),(-.078,.018)],.016,mat='steel',bevel=.001)
    trigger(w,.006,.021,[(.041,.029),(-.052,.029),(-.057,-.006),(-.044,-.018),(.020,-.018),(.040,.0)],rootrise=.017)
    screws(w,[(.112,.063),(.051,.048),(-.147,.066),(-.295,.086)],x=.024,r=.0038)
    w.cylinder('Selector_hub',(-.024,.052,.035),(-.028,.052,.035),.006,mat='steel_dark')
    w.profile('Selector_lever',[(.05,.039),(.025,.028),(.026,.022),(.055,.030)],.004,x=-.029,mat='steel_dark',bevel=.001)
    w.box('Safe_mark',(-.031,.058,.045),(.001,.006,.002),mat='sight_white',bevel=0)
    w.box('Fire_mark',(-.031,.041,.048),(.001,.005,.002),mat='sight_red',bevel=0)
    w.cylinder('Right_selector_hub',(.019,.052,.049),(.022,.052,.049),.006,mat='steel_dark',vertices=24)
    w.profile('Right_selector_lever',[(.054,.053),(.031,.045),(.030,.039),(.056,.046)],.0025,x=.024,mat='steel_dark',bevel=.0005)
    for yy,zz in [(.064,.063),(.043,.065)]:w.box('Selector_index_mark',(.0203,yy,zz),(.0004,.004,.0014),mat='sight_white',bevel=0)
    w.cylinder('Magazine_release_button',(.017,-.067,.054),(.022,-.067,.054),.0055,mat='steel_dark',vertices=24)
    w.line('Receiver_pressed_fold_lower',[(.0235,-.155,.080),(.0235,.116,.080)],.0006,mat='steel_dark')
    return finish(w,'Approx. overall length 0.688 m. MP5A2 full polymer stock, tropical handguard, curved magazine and drum iron sights.',mag=(0,-.106,.055),bolt=(0,-.215,.132))


def build_akm(api):
    w=_ExternalEnvelope(api.weapon('AKM','AKM','Rifle'),0.82)
    pocket_profile(w,'Stamped_receiver',[(-.154,.115),(.140,.115),(.150,.096),(.146,.047),(.100,.042),(-.14,.042),(-.156,.065)],.036,[(-.123,.111),(.009,.111),(.009,.094),(-.123,.094)],depth=.008,mat='blued')
    loft_y(w,'Ribbed_receiver_cover',[(.143,.116,.018,.010),(.130,.122,.020,.015),(-.110,.122,.020,.015),(-.141,.119,.018,.014)],'steel_dark')
    loft_y(w,'Laminated_fixed_stock',[(.135,.090,.019,.024),(.175,.075,.022,.030),(.227,.070,.027,.048),(.343,.055,.029,.065),(.391,.049,.028,.068)],'wood')
    loft_y(w,'Steel_buttplate',[(.389,.049,.029,.069),(.397,.048,.029,.070)],'steel_dark')
    loft_z(w,'Bakelite_canted_grip',[(.050,.096,.018,.020),(.010,.109,.020,.023),(-.043,.126,.019,.024),(-.086,.140,.019,.024),(-.091,.137,.017,.021)],'bakelite')
    for s in (-1,1):
        w.profile('Grip_side_inset',[(.09,.012),(.126,-.081),(.153,-.080),(.123,.016)],.001,x=s*.0195,mat='bakelite',bevel=.001)
    loft_y(w,'Lower_wood_handguard',[(-.141,.083,.022,.024),(-.166,.075,.031,.032),(-.222,.077,.030,.030),(-.282,.083,.024,.025),(-.295,.088,.022,.022)],'wood')
    loft_y(w,'Upper_wood_handguard',[(-.146,.147,.019,.014),(-.173,.149,.022,.017),(-.245,.149,.020,.016),(-.269,.148,.016,.013)],'wood')
    w.cylinder('Gas_tube',(0,-.255,.148),(0,-.321,.145),.011,mat='steel_dark',vertices=32)
    w.cylinder('Barrel',(0,-.278,.111),(0,-.468,.111),.0095,mat='blued',vertices=32)
    w.cylinder('Handguard_retainer',(0,-.289,.106),(0,-.300,.106),.025,mat='steel_dark',vertices=32)
    w.profile('Gas_block',[(-.331,.102),(-.310,.103),(-.293,.143),(-.308,.157),(-.326,.145)],.022,mat='steel',bevel=.001)
    w.cylinder('Gas_block_cap',(0,-.304,.15),(0,-.323,.15),.014,mat='steel_dark',vertices=24)
    w.cylinder('Front_sight_barrel_band',(0,-.423,.111),(0,-.440,.111),.016,mat='steel_dark',vertices=32)
    w.profile('Front_sight_tower',[(-.439,.112),(-.419,.112),(-.418,.156),(-.428,.166),(-.439,.154)],.016,mat='steel_dark',bevel=.001)
    # Open-top curved protective ears, not a closed telescopic-looking ring.
    w.line('AK_front_sight_protective_ears',[(.0145*math.cos(math.radians(120+i*300/28)),-.429,.168+.0145*math.sin(math.radians(120+i*300/28))) for i in range(29)],.0021,mat='steel_dark')
    w.box('AK_front_sight_post',(0,-.429,.165),(.0032,.004,.020),mat='steel_dark',bevel=.0004)
    # Slant-style external muzzle silhouette, not a suppressor.
    w.profile('Slant_muzzle_brake',[(-.464,.100),(-.483,.100),(-.476,.123),(-.464,.123)],.021,mat='steel_dark',bevel=.001)
    w.tube('Muzzle_opening',(0,-.473,.112),(0,-.480,.112),.009,.004,mat='steel_dark',vertices=32)
    w.box('Rear_sight_base',(0,-.133,.15),(.029,.049,.020),mat='steel',bevel=.002)
    w.profile('Tangent_rear_leaf',[(-.165,.163),(-.101,.163),(-.101,.169),(-.165,.167)],.020,mat='steel_dark',bevel=.0005)
    for x in (-.009,.009): w.box('Rear_notch_ear',(x,-.106,.174),(.006,.009,.010),mat='steel_dark',bevel=.0006)
    for i in range(7): w.line('Sight_leaf_tick',[(-.009,-.155+i*.007,.168),(.009,-.155+i*.007,.168)],.00035,mat='steel_light')
    for s in (-1,1):
        w.profile('Receiver_pressed_dimple',[(-.116,.085),(-.080,.085),(-.070,.071),(-.080,.058),(-.117,.058)],.002,x=s*.0185,mat='steel_dark',bevel=.0010)
        for y,z in [(-.139,.104),(-.130,.050),(.119,.105),(.115,.054),(.087,.069),(.048,.063)]:
            w.sphere('Stamped_rivet',(s*.0195,y,z),(.0020,.0037,.0037),mat='steel')
        w.line('Cover_press_crease',[(s*.015,.124,.143),(s*.018,.11,.145),(s*.018,-.10,.145)],.0011,mat='blued')
    w.profile('Ejection_shadow',[(-.121,.096),(.006,.096),(.006,.110),(-.121,.110)],.001,x=.0105,mat='rubber',bevel=.0006)
    w.box('Exposed_bolt_surface',(.0118,-.044,.103),(.001,.105,.010),mat='steel',bevel=.001,part='bolt')
    w.cylinder('Charging_handle',(.018,-.022,.112),(.050,-.022,.112),.0048,mat='steel',part='bolt')
    w.sphere('Charging_handle_tip',(.051,-.019,.112),(.008,.014,.006),mat='steel_dark',part='bolt')
    w.profile('Safety_selector',[(-.065,.09),(.09,.104),(.10,.10),(.09,.093),(-.066,.08)],.003,x=.022,mat='steel',bevel=.001)
    pin(w,'Selector_pivot',.088,.097,width=.046,r=.006,mat='steel_dark')
    loft_z(w,'Curved_steel_magazine',[(.055,-.073,.013,.032),(.016,-.080,.014,.034),(-.030,-.094,.014,.036),(-.072,-.116,.014,.038),(-.112,-.142,.014,.039),(-.145,-.173,.014,.038)],'blued','magazine')
    groove_mag(w,[(.034,-.106,-.044),(-.018,-.123,-.055),(-.065,-.150,-.078),(-.105,-.177,-.105),(-.137,-.206,-.137)],.028,'steel',3)
    w.profile('Magazine_floorplate',[(-.212,-.145),(-.134,-.145),(-.134,-.149),(-.212,-.149)],.030,mat='steel_dark',bevel=.001,part='magazine')
    w.profile('Magazine_latch',[(-.028,.038),(-.014,.032),(-.018,.012),(-.031,.014)],.016,mat='steel',bevel=.001)
    trigger(w,.037,.039,[(.080,.041),(-.024,.041),(-.025,.005),(-.014,-.008),(.056,-.008),(.070,.001)])
    pin(w,'Grip_fastener',.139,-.067,width=.043,r=.003)
    return finish(w,'Approx. overall length 0.880 m. AKM stamped receiver, fixed laminated-wood furniture, canted grip, curved ribbed steel magazine and iron sights.',mag=(0,-.074,.05),bolt=(.026,-.022,.112))


def build_m16(api):
    w=_ExternalEnvelope(api.weapon('M16A4','M16A4','Rifle'),0.78)
    # Colt RO901-style: two-piece rifle handguards, installed carry-handle irons.
    loft_y(w,'Forged_upper',[(-.175,.115,.020,.024),(-.142,.116,.023,.025),(-.100,.116,.023,.025),(-.011,.116,.023,.025),(.114,.116,.023,.025),(.142,.115,.019,.023)],'steel_dark',pocket=((-0.100,-0.011),[23,0,1],.007))
    w.profile('Forged_lower',[(-.164,.112),(.132,.112),(.139,.083),(.111,.061),(.060,.054),(.045,.038),(-.022,.038),(-.038,.012),(-.139,.015),(-.163,.035)],.040,mat='steel_dark',bevel=.002)
    loft_y(w,'A2_fixed_stock',[(.129,.108,.020,.026),(.164,.106,.021,.027),(.208,.095,.025,.041),(.366,.066,.029,.070),(.428,.057,.029,.074)],'polymer')
    loft_y(w,'Textured_buttplate',[(.427,.057,.030,.075),(.438,.056,.030,.075)],'rubber')
    for z in (-.005,.008,.021,.034,.047,.060,.073,.086,.099,.112):
        w.line('Buttplate_cross_rib',[(-.022,.439,z),(.022,.439,z)],.001,mat='polymer')
    loft_z(w,'A2_pistol_grip',[(.058,.083,.018,.023),(.023,.089,.020,.025),(-.034,.110,.019,.026),(-.092,.133,.018,.025),(-.101,.131,.018,.025)],'polymer')
    w.profile('Finger_shelf',[(.078,-.007),(.072,-.017),(.081,-.029),(.092,-.026)],.036,mat='polymer',bevel=.0010)
    for s in (-1,1):
        for z in (-.037,-.046,-.055,-.064,-.073,-.082):
            y=.1+(-z)*.34; w.line('Grip_texture',[(s*.0188,y-.016,z),(s*.0188,y+.017,z)],.0008,mat='rubber')
    loft_y(w,'Rifle_handguard',[(-.173,.116,.029,.033),(-.195,.116,.031,.034),(-.272,.116,.030,.033),(-.357,.116,.027,.030),(-.423,.116,.023,.027)],'polymer')
    for i in range(20):
        y=-.194-i*.011; r=.032-(i/19)*.006
        # Separate longitudinal rib slices preserve round cross section and silhouette.
        loft_y(w,'Handguard_circumferential_rib',[(y-.0014,.116,r,.034-(i/19)*.007),(y+.0014,.116,r,.034-(i/19)*.007)],'polymer')
    for i in range(10):
        y=-.208-i*.020
        w.box('Upper_cooling_slot',(0,y,.150-i*.00045),(.009,.011,.0018),mat='steel_dark',bevel=.001)
        w.box('Lower_cooling_slot',(0,y,.081+i*.00045),(.009,.011,.0018),mat='steel_dark',bevel=.001)
    w.cylinder('Delta_ring',(0,-.165,.116),(0,-.183,.116),.031,mat='steel_dark',vertices=32)
    w.cylinder('Handguard_front_cap',(0,-.420,.116),(0,-.426,.116),.027,mat='steel_dark',vertices=32)
    w.cylinder('Exposed_barrel',(0,-.425,.116),(0,-.552,.116),.009,mat='steel',vertices=32)
    w.cylinder('Gas_block_band',(0,-.429,.116),(0,-.445,.116),.015,mat='steel_dark',vertices=32)
    # Genuine open A-frame front sight, constructed as bars, not a filled triangle.
    for y in (-.432,-.451):
        w.profile('Front_sight_A_leg',[(y-.003,.122),(y+.003,.122),(-.438+.004,.190),(-.438-.003,.190)],.011,mat='steel_dark',bevel=.0008)
    w.box('Front_sight_crossbar',(0,-.441,.160),(.012,.022,.007),mat='steel_dark',bevel=.0007)
    w.box('Front_sight_tip',(0,-.438,.193),(.0035,.004,.012),mat='steel_dark',bevel=.0005)
    for x in (-.009,.009): w.box('Front_sight_protective_ear',(x,-.438,.195),(.004,.009,.017),mat='steel_dark',bevel=.001)
    # Birdcage flash hider: solid rear collar and external slotted cage strips.
    w.tube('Flash_hider_collar',(0,-.552,.116),(0,-.560,.116),.0118,.004,mat='steel_dark',vertices=32)
    w.tube('Flash_hider_front',(0,-.578,.116),(0,-.583,.116),.012,.0042,mat='steel_dark',vertices=32)
    for i in range(6):
        a=i*math.pi/3; x=.010*math.cos(a); z=.116+.010*math.sin(a)
        w.cylinder('Birdcage_strut',(x,-.559,z),(x,-.579,z),.0024,mat='steel_dark',vertices=16)
    # Installed, non-modular carry handle with true open middle.
    w.box('Carry_handle_integral_seat',(0,-.006,.144),(.032,.245,.012),mat='steel_dark',bevel=.00065)
    _profile_ring(w,'One_piece_fixed_carry_handle',
        [(-.126,.148),(-.118,.176),(-.106,.190),(.095,.190),(.112,.183),(.112,.148),(.077,.148),(-.094,.148)],
        [(-.096,.157),(-.090,.174),(-.082,.181),(.068,.181),(.077,.176),(.077,.157),(.063,.157),(-.082,.157)],.027)
    aperture(w,'Rear_sight_aperture',.087,.200,.009)
    pin(w,'Rear_sight_windage',.087,.181,width=.039,r=.007,mat='steel')
    for y in (-.073,.060): pin(w,'Carry_handle_fastener',y,.151,width=.039,r=.0045,mat='steel_dark')
    w.profile('Ejection_port_shadow',[(-.098,.110),(-.013,.110),(-.013,.130),(-.098,.130)],.001,x=.015,mat='rubber',bevel=.001)
    w.box('Visible_bolt',(.0165,-.054,.120),(.001,.075,.012),mat='steel',bevel=.001,part='bolt')
    w.box('Dust_cover',(.027,-.055,.103),(.004,.086,.012),mat='steel_dark',bevel=.001)
    w.cylinder('Dust_cover_hinge',(.030,-.105,.100),(.030,-.006,.100),.002,mat='steel',vertices=16)
    w.profile('Brass_deflector',[(-.005,.11),(.017,.108),(.009,.133),(-.005,.135)],.016,x=.028,mat='steel_dark',bevel=.002)
    w.cylinder('Forward_assist',(.020,.042,.117),(.044,.063,.132),.008,mat='steel_dark',vertices=24)
    w.box('Charging_handle',(0,.143,.145),(.061,.012,.008),mat='steel_dark',bevel=.001,part='bolt')
    loft_z(w,'STANAG_magazine',[(.044,-.102,.013,.032),(.007,-.102,.013,.032),(-.045,-.102,.013,.032),(-.082,-.108,.013,.033),(-.119,-.119,.013,.033)],'magazine_gray','magazine')
    groove_mag(w,[(.02,-.131,-.075),(-.038,-.131,-.075),(-.075,-.137,-.080),(-.110,-.148,-.090)],.026,'steel_dark',3)
    w.profile('Magazine_floorplate',[(-.155,-.117),(-.083,-.125),(-.083,-.131),(-.156,-.123)],.030,mat='steel_dark',bevel=.001,part='magazine')
    trigger(w,.026,.052,[(.068,.05),(-.026,.05),(-.034,.013),(-.025,.003),(.045,.003),(.063,.015)])
    screws(w,[(.101,.081),(-.14,.086),(.052,.067),(.015,.071)],x=.022,r=.0037)
    w.box('Magazine_release_button',(.022,-.045,.073),(.004,.018,.010),mat='steel_dark',bevel=.002)
    w.line('Magazine_release_fence',[(.022,-.064,.060),(.023,-.064,.085),(.023,-.031,.085),(.022,-.027,.063)],.0018,mat='steel_dark')
    w.profile('Bolt_catch',[(-.040,.074),(-.026,.074),(-.022,.099),(-.036,.101)],.004,x=-.023,mat='steel_dark',bevel=.001)
    w.cylinder('Selector',(-.023,.071,.076),(-.028,.071,.076),.0055,mat='steel_dark')
    w.profile('Selector_lever',[(.072,.08),(.091,.067),(.087,.062),(.068,.072)],.003,x=-.029,mat='steel_dark',bevel=.001)
    return finish(w,'Approx. overall length 1.004 m. Colt RO901-style M16A4: full fixed stock, installed carry handle iron sights and round two-piece handguards; no optics or accessory alternatives.',mag=(0,-.103,.04),bolt=(0,.143,.143))



def build_uzi(api):
    w=_ExternalEnvelope(api.weapon('Uzi','Uzi','Submachine Gun'),0.7)
    pocket_profile(w,'Folded_sheet_receiver',[(-.198,.075),(-.198,.143),(-.185,.155),(.125,.155),(.144,.141),(.144,.076),(.083,.063),(-.169,.063)],.052,[(-.104,.148),(-.024,.148),(-.024,.126),(-.104,.126)],anchors=(2,3,6,7),depth=.008,mat='blued')
    loft_y(w,'Rounded_top_cover',[(-.187,.149,.026,.012),(-.175,.153,.027,.014),(.126,.153,.027,.014),(.139,.147,.025,.010)],'steel_dark')
    loft_y(w,'Fixed_wood_stock',[(.134,.113,.024,.032),(.177,.091,.022,.026),(.237,.077,.026,.046),(.345,.062,.028,.065),(.395,.056,.028,.069)],'wood')
    loft_y(w,'Buttplate',[(.393,.056,.029,.069),(.402,.056,.029,.070)],'steel_dark')
    loft_y(w,'Polymer_foregrip',[(-.185,.064,.030,.025),(-.163,.056,.032,.026),(-.101,.055,.032,.025),(-.080,.064,.029,.023)],'polymer')
    for i in range(6):
        y=-.173+i*.014
        for s in (-1,1): w.line('Foregrip_rib',[(s*.031,y,.040),(s*.033,y,.055),(s*.030,y,.074)],.0017,mat='rubber')
    loft_z(w,'Grip_housing',[(.081,.035,.024,.030),(.035,.033,.023,.030),(-.022,.041,.021,.029),(-.090,.050,.021,.029)],'steel_dark')
    for s in (-1,1):
        w.profile('Grip_panel',[(.006,.032),(.018,-.079),(.075,-.079),(.062,.032)],.004,x=s*.022,mat='polymer',bevel=.0010)
        for i in range(8):
            z=.017-i*.011; yc=.034+(-z)*.15
            w.line('Grip_panel_groove',[(s*.0245,yc-.020,z),(s*.0245,yc+.020,z)],.00075,mat='rubber')
    w.profile('Grip_safety',[(-.001,.032),(.009,-.075),(.014,-.080),(.008,.030)],.031,mat='steel',bevel=.001)
    w.cylinder('Barrel_nut',(0,-.196,.116),(0,-.219,.116),.023,mat='steel_dark',vertices=32)
    for i in range(16):
        a=i*math.pi/8; x=.022*math.cos(a); z=.116+.022*math.sin(a)
        w.line('Barrel_nut_knurl',[(x,-.199,z),(x,-.216,z)],.001,mat='steel')
    w.cylinder('Exposed_barrel',(0,-.217,.116),(0,-.253,.116),.009,mat='steel',vertices=32)
    muzzle(w,-.247,-.263,.116,.010)
    for y in (-.176,.116):
        w.box('Iron_sight_base',(0,y,.168),(.038,.026,.009),mat='steel_dark',bevel=.001)
        for s in (-1,1):
            w.profile('Protective_sight_ear',[(y-.014,.164),(y+.014,.164),(y+.009,.192),(y-.007,.192)],.004,x=s*.018,mat='steel_dark',bevel=.001)
    w.box('Front_sight_post',(0,-.176,.184),(.0035,.004,.018),mat='steel',bevel=.0004)
    aperture(w,'Flip_rear_aperture',.116,.185,.009)
    w.box('Top_charging_track',(0,-.030,.167),(.012,.152,.003),mat='steel_dark',bevel=.001)
    w.cylinder('Top_charging_stem',(0,-.052,.164),(0,-.052,.178),.005,mat='steel',vertices=24,part='bolt')
    w.box('Top_charging_handle',(0,-.052,.179),(.037,.024,.009),mat='steel_dark',bevel=.004,part='bolt')
    w.line('Charging_handle_sight_channel',[(0,-.063,.184),(0,-.041,.184)],.002,mat='rubber',part='bolt')
    for s in (-1,1):
        w.profile('Pressed_receiver_recess',[(-.169,.098),(.112,.098),(.119,.105),(.109,.119),(-.167,.119)],.002,x=s*.0267,mat='steel_dark',bevel=.0010)
        w.line('Receiver_side_stamping',[(s*.0279,-.154,.103),(s*.0279,.097,.103)],.001,mat='steel')
    w.profile('Ejection_window',[(-.102,.128),(-.030,.128),(-.027,.146),(-.102,.146)],.001,x=.0185,mat='rubber',bevel=.002)
    w.box('Visible_bolt',(.020,-.063,.136),(.001,.061,.012),mat='steel',bevel=.001,part='bolt')
    loft_z(w,'Straight_magazine',[(-.056,.045,.014,.020),(-.114,.045,.014,.020),(-.185,.045,.014,.020)],'steel','magazine')
    for s in (-1,1):
        for y in (.030,.060): w.line('Magazine_flute',[(s*.0145,y,-.095),(s*.0145,y,-.177)],.0009,mat='steel_dark',part='magazine')
        for z in (-.113,-.139,-.165):
            w.cylinder('Magazine_witness_dimple',(s*.014,z*0+.044,z),(s*.015,.044,z),.0018,mat='steel_dark',vertices=12,part='magazine')
    w.box('Magazine_floorplate',(0,.045,-.189),(.033,.045,.008),mat='steel_dark',bevel=.001,part='magazine')
    trigger(w,-.032,.052,[(-.073,.061),(.006,.061),(.003,.005),(-.008,-.007),(-.059,-.007),(-.074,.006)])
    w.box('Magazine_catch',(-.027,.075,-.066),(.009,.012,.021),mat='steel_dark',bevel=.002)
    w.box('Selector_slide',(-.029,.063,.064),(.006,.027,.009),mat='steel',bevel=.002)
    screws(w,[(-.171,.074),(.119,.089),(.032,-.012)],x=.027,r=.0038)
    return finish(w,'Approx. overall length 0.665 m. Full-size classic Uzi with fixed wooden stock, ribbed polymer grip, top charger and protected iron sights.',mag=(0,.045,-.057),bolt=(0,-.052,.17))


def build_mac10(api):
    w=_ExternalEnvelope(api.weapon('MAC10','MAC-10','Submachine Gun'),0.65)
    pocket_profile(w,'Welded_upper_receiver',[(-.142,.071),(-.142,.153),(-.132,.161),(.106,.161),(.116,.151),(.116,.071)],.057,[(-.102,.143),(-.013,.143),(-.013,.108),(-.102,.108)],anchors=(2,3,5,0),depth=.008,mat='steel_dark')
    w.profile('Lower_receiver',[(-.131,.075),(.117,.075),(.117,.038),(.094,.026),(.003,.026),(-.018,.043),(-.126,.043)],.049,mat='blued',bevel=.0015)
    w.box('Top_sheet_lip',(0,-.013,.162),(.060,.244,.004),mat='blued',bevel=.001)
    for s in (-1,1):
        w.line('Receiver_fold_seam',[(s*.029,-.134,.080),(s*.029,.107,.080)],.0008,mat='steel')
        w.line('Receiver_weld',[(s*.029,.110,.083),(s*.029,.110,.149)],.0006,mat='steel')
    loft_z(w,'Grip_magazine_well',[(.053,.049,.023,.027),(.005,.053,.023,.028),(-.053,.060,.022,.028),(-.085,.063,.021,.027)],'steel_dark')
    for s in (-1,1):
        w.profile('Grip_panel',[(.027,.018),(.038,-.074),(.086,-.074),(.077,.018)],.003,x=s*.023,mat='polymer',bevel=.002)
        for j in range(8):
            z=.007-j*.010; y=.052+(-z)*.15
            w.line('Grip_panel_rib',[(s*.0247,y-.018,z),(s*.0247,y+.017,z)],.0007,mat='rubber')
    # Wire shoulder stock is a single locked-extended default, no alternate parts.
    for s in (-1,1):
        w.cylinder('Wire_stock_slide',(s*.033,.067,.093),(s*.033,.334,.093),.0045,mat='steel',vertices=24)
        w.line('Wire_stock_shoulder',[(s*.033,.326,.093),(s*.037,.366,.083),(s*.037,.377,-.032),(s*.025,.368,-.047)],.005,mat='steel')
        w.box('Stock_rail_collar',(s*.031,.104,.094),(.013,.027,.015),mat='steel_dark',bevel=.002)
    w.line('Stock_butt_bottom',[(-.025,.368,-.047),(.025,.368,-.047)],.005,mat='steel')
    w.line('Stock_butt_top',[(-.037,.366,.083),(.037,.366,.083)],.005,mat='steel')
    w.cylinder('Barrel_shoulder',(0,-.140,.113),(0,-.153,.113),.017,mat='steel',vertices=32)
    w.cylinder('Short_exposed_barrel',(0,-.153,.113),(0,-.182,.113),.011,mat='steel_dark',vertices=32)
    for i in range(7):
        w.tube('External_muzzle_thread_ridge',(0,-.158-i*.003,.113),(0,-.159-i*.003,.113),.0118,.0104,mat='steel',vertices=24)
    muzzle(w,-.181,-.186,.113,.0115)
    w.box('Top_charger_slot',(0,-.040,.165),(.008,.114,.003),mat='rubber',bevel=.0005)
    w.cylinder('Top_charger_stem',(0,-.048,.163),(0,-.048,.175),.005,mat='steel',part='bolt')
    w.cylinder('Top_charger_disc',(0,-.048,.175),(0,-.048,.186),.014,mat='steel_dark',vertices=32,part='bolt')
    w.line('Charger_sight_groove',[(0,-.062,.186),(0,-.034,.186)],.002,mat='rubber',part='bolt')
    w.box('Front_sight_plate',(0,-.124,.181),(.031,.006,.036),mat='steel_dark',bevel=.001)
    w.box('Front_sight_blade',(0,-.123,.202),(.004,.005,.011),mat='steel',bevel=.0004)
    w.profile('Rear_sight_pedestal',[(.087,.161),(.112,.161),(.108,.189),(.091,.189)],.025,mat='steel_dark',bevel=.001)
    aperture(w,'Rear_aperture',.100,.198,.009)
    w.profile('Ejection_recess',[(-.100,.110),(-.015,.110),(-.015,.141),(-.100,.141)],.001,x=.021,mat='rubber',bevel=.002)
    w.profile('Visible_bolt',[(-.098,.114),(-.018,.114),(-.018,.138),(-.098,.138)],.001,x=.0225,mat='steel',bevel=.001,part='bolt')
    loft_z(w,'Straight_steel_magazine',[(-.061,.060,.014,.021),(-.130,.060,.014,.021),(-.220,.060,.014,.021)],'steel','magazine')
    for s in (-1,1):
        for y in (.045,.075): w.line('Magazine_stamp',[(s*.0145,y,-.091),(s*.0145,y,-.207)],.001,mat='steel_dark',part='magazine')
        for z in (-.12,-.16,-.20): w.cylinder('Witness_dimple',(s*.014,.059,z),(s*.015,.059,z),.0018,mat='steel_dark',vertices=12,part='magazine')
    w.box('Magazine_floorplate',(0,.060,-.224),(.033,.047,.008),mat='steel_dark',bevel=.001,part='magazine')
    trigger(w,-.020,.044,[(-.077,.049),(.017,.049),(.017,-.005),(.004,-.017),(-.060,-.017),(-.077,-.001)])
    w.profile('Heel_magazine_catch',[(.085,-.061),(.096,-.061),(.098,-.086),(.086,-.089)],.018,mat='steel',bevel=.001)
    pin(w,'Receiver_crosspin',-.116,.058,width=.062,r=.006,mat='steel')
    screws(w,[(.065,.039),(.058,-.027),(.098,.057)],x=.029,r=.0035)
    return finish(w,'Approx. overall length 0.568 m. MAC-10 with short unsuppressed barrel and locked-extended wire stock; no foregrip accessory.',mag=(0,.06,-.06),bolt=(0,-.048,.17))


def build_fal(api):
    w=_ExternalEnvelope(api.weapon('FAL','FAL','Rifle'),0.85)
    w.profile('Forged_receiver',[(-.198,.14),(.133,.14),(.147,.111),(.139,.063),(.087,.045),(-.165,.044),(-.194,.067)],.042,mat='blued',bevel=.0015)
    loft_y(w,'Smooth_receiver_top_cover',[(-.185,.141,.023,.022),(-.161,.146,.025,.023),(-.132,.146,.025,.023),(-.032,.146,.025,.023),(.097,.146,.025,.023),(.124,.14,.023,.019)],'steel_dark',pocket=((-0.132,-0.032),[0,1,2],.008))
    loft_y(w,'Fixed_swept_stock',[(.130,.099,.019,.027),(.169,.087,.023,.030),(.218,.078,.027,.046),(.358,.051,.030,.070),(.425,.044,.030,.074)],'polymer')
    loft_y(w,'Rubber_buttpad',[(.424,.044,.031,.075),(.438,.043,.031,.075)],'rubber')
    loft_z(w,'Angled_pistol_grip',[(.053,.104,.019,.023),(.016,.116,.020,.023),(-.035,.137,.020,.025),(-.097,.162,.019,.024),(-.106,.158,.018,.025)],'polymer')
    for s in (-1,1):
        for i in range(8):
            z=-.016-i*.010; y=.12+(-z)*.38
            w.line('Grip_texture',[(s*.0201,y-.017,z),(s*.0201,y+.016,z)],.0007,mat='rubber')
    loft_y(w,'Tapered_handguard',[(-.192,.111,.027,.031),(-.220,.107,.032,.033),(-.326,.109,.030,.032),(-.429,.112,.026,.030),(-.474,.119,.022,.026)],'polymer')
    for s in (-1,1):
        # Visible recessed vent impressions are deliberately exterior-only.
        for i in range(7):
            y=-.237-i*.031; x=s*(.031-i*.0009)
            w.profile('Handguard_vent',[(y-.010,.119),(y+.010,.119),(y+.010,.133),(y-.010,.133)],.0014,x=x,mat='rubber',bevel=.0010)
        w.line('Handguard_half_seam',[(s*.030,-.221,.096),(s*.027,-.440,.100)],.0008,mat='steel_dark')
    w.cylinder('Barrel',(0,-.466,.128),(0,-.628,.128),.0095,mat='steel_dark',vertices=32)
    w.cylinder('Gas_block',(0,-.470,.139),(0,-.493,.139),.021,mat='steel',vertices=32)
    w.cylinder('Gas_regulator',(0,-.462,.164),(0,-.488,.164),.014,mat='steel_dark',vertices=32)
    for i in range(5): w.tube('Regulator_ridge',(0,-.466-i*.004,.164),(0,-.468-i*.004,.164),.0145,.0128,mat='steel',vertices=24)
    w.profile('Front_sight_tower',[(-.486,.144),(-.468,.145),(-.468,.185),(-.486,.185)],.016,mat='steel_dark',bevel=.001)
    for x in (-.011,.011): w.profile('Front_sight_ear',[(-.491,.178),(-.464,.178),(-.469,.202),(-.487,.202)],.004,x=x,mat='steel_dark',bevel=.001)
    w.box('Front_sight_post',(0,-.477,.196),(.0035,.004,.015),mat='steel',bevel=.0005)
    w.tube('Flash_hider_rear',(0,-.627,.128),(0,-.638,.128),.013,.004,mat='steel_dark',vertices=32)
    w.tube('Flash_hider_muzzle',(0,-.653,.128),(0,-.662,.128),.013,.0045,mat='steel_dark',vertices=32)
    for i in range(6):
        a=i*math.pi/3; x=.0115*math.cos(a); z=.128+.0115*math.sin(a)
        w.cylinder('Flash_hider_bridge',(x,-.637,z),(x,-.654,z),.0027,mat='steel_dark',vertices=16)
    w.box('Rear_sight_slide',(0,.102,.166),(.028,.066,.011),mat='steel_dark',bevel=.001)
    w.profile('Rear_sight_ramp',[(.071,.17),(.127,.17),(.116,.196),(.104,.196)],.018,mat='steel_dark',bevel=.001)
    aperture(w,'Rear_aperture',.112,.200,.008)
    pin(w,'Sight_adjuster',.110,.178,width=.041,r=.006,mat='steel')
    for s in (-1,1):
        w.profile('Receiver_lightening_panel',[(-.157,.077),(.098,.077),(.098,.11),(-.134,.116),(-.166,.098)],.002,x=s*.0217,mat='steel_dark',bevel=.0010)
    w.profile('Ejection_port',[(-.130,.147),(-.034,.147),(-.034,.162),(-.130,.162)],.001,x=.015,mat='rubber',bevel=.002)
    w.profile('Visible_bolt',[(-.126,.148),(-.037,.148),(-.037,.159),(-.126,.159)],.001,x=.0165,mat='steel',bevel=.001,part='bolt')
    w.box('Charging_rail',(-.024,-.042,.114),(.008,.206,.009),mat='steel_dark',bevel=.001)
    w.cylinder('Charging_stem',(-.023,-.091,.117),(-.048,-.091,.117),.005,mat='steel',part='bolt')
    w.cylinder('Charging_knob',(-.045,-.091,.117),(-.055,-.091,.117),.012,mat='polymer',vertices=24,part='bolt')
    # Integral carry handle folded alongside the receiver in the single default.
    w.line('Folded_carry_handle',[(.027,-.163,.155),(.038,-.155,.158),(.043,-.035,.160),(.035,-.025,.155)],.004,mat='steel_dark')
    w.line('Carry_handle_grip',[(.043,-.128,.160),(.043,-.047,.160)],.008,mat='polymer')
    loft_z(w,'Twenty_round_magazine',[(.064,-.087,.014,.037),(.016,-.091,.015,.038),(-.051,-.100,.015,.039),(-.114,-.114,.015,.039)],'steel_dark','magazine')
    groove_mag(w,[(.036,-.124,-.056),(-.03,-.133,-.065),(-.10,-.150,-.079)],.030,'blued',2)
    w.profile('Magazine_floorplate',[(-.157,-.112),(-.074,-.120),(-.073,-.127),(-.158,-.119)],.034,mat='steel',bevel=.001,part='magazine')
    trigger(w,.035,.051,[(.087,.049),(-.028,.049),(-.030,.014),(-.017,-.005),(.058,-.005),(.076,.009)])
    w.profile('Magazine_release',[(-.041,.047),(-.025,.040),(-.027,.015),(-.043,.023)],.015,mat='steel',bevel=.001)
    screws(w,[(.126,.076),(.076,.066),(-.177,.090),(-.471,.108)],x=.024,r=.004)
    w.cylinder('Selector_hub',(-.024,.078,.087),(-.029,.078,.087),.006,mat='steel_dark')
    w.profile('Selector_lever',[(.079,.092),(.054,.077),(.056,.071),(.083,.083)],.003,x=-.030,mat='steel_dark',bevel=.001)
    return finish(w,'Approx. overall length 1.100 m. Classic full-length metric FAL, fixed synthetic stock, slim ventilated handguard, folded integral carry handle and aperture irons.',mag=(0,-.087,.06),bolt=(-.04,-.091,.117))


def build_g36(api):
    w=_ExternalEnvelope(api.weapon('G36','G36','Rifle'),0.73)
    pocket_profile(w,'Molded_polymer_receiver',[(-.231,.094),(-.231,.155),(-.204,.182),(.127,.182),(.160,.150),(.160,.085),(.096,.055),(-.144,.055),(-.171,.084)],.055,[(-.148,.157),(-.042,.157),(-.042,.130),(-.148,.130)],anchors=(2,3,6,7),depth=.008,mat='polymer')
    loft_y(w,'Upper_receiver_spine',[(-.217,.167,.024,.020),(-.196,.177,.026,.021),(.123,.177,.026,.021),(.148,.157,.026,.018)],'polymer')
    w.profile('Lower_trigger_housing',[(-.135,.080),(.122,.079),(.128,.041),(.081,.022),(-.021,.022),(-.048,.042),(-.134,.043)],.043,mat='polymer',bevel=.002)
    loft_z(w,'Canted_polymer_grip',[(.048,.092,.022,.025),(.012,.101,.022,.025),(-.041,.123,.021,.027),(-.092,.145,.021,.027),(-.103,.143,.021,.027)],'polymer')
    for s in (-1,1):
        w.profile('Grip_molded_inset',[(.083,.007),(.117,-.086),(.159,-.086),(.123,.009)],.0015,x=s*.0215,mat='rubber',bevel=.0010)
        for i in range(9):
            z=-.014-i*.008; y=.105+(-z)*.40
            w.line('Grip_texture_strip',[(s*.0225,y-.015,z),(s*.0225,y+.017,z)],.0007,mat='polymer')
    # Open triangular original stock, locked extended (not an alternate attachment).
    w.cylinder('Stock_hinge',(0,.146,.080),(0,.146,.155),.017,mat='steel_dark',vertices=24)
    loft_y(w,'Stock_upper_rail',[(.145,.143,.022,.019),(.192,.139,.024,.018),(.301,.121,.025,.018),(.395,.105,.026,.020)],'polymer')
    loft_y(w,'Stock_lower_rail',[(.155,.070,.019,.014),(.188,.044,.020,.014),(.296,.004,.021,.016),(.397,-.022,.024,.019)],'polymer')
    loft_y(w,'Stock_butt_spine',[(.388,.041,.025,.078),(.419,.040,.026,.078)],'polymer')
    loft_y(w,'Stock_rubber_buttpad',[(.416,.040,.027,.079),(.429,.040,.027,.079)],'rubber')
    for z in (-.017,.001,.019,.037,.055,.073,.091):
        w.line('Stock_pad_rib',[(-.021,.430,z),(.021,.430,z)],.0011,mat='polymer')
    loft_y(w,'Long_polymer_handguard',[(-.226,.119,.029,.040),(-.245,.112,.036,.039),(-.337,.112,.034,.038),(-.434,.116,.030,.035),(-.471,.122,.025,.030)],'polymer')
    for s in (-1,1):
        for i in range(6):
            y=-.260-i*.034; x=s*(.035-i*.0012)
            w.profile('Handguard_vent',[(y-.011,.123),(y+.011,.123),(y+.012,.147),(y-.010,.147)],.0018,x=x,mat='rubber',bevel=.0012)
        w.line('Molded_handguard_lower_rib',[(s*.029,-.246,.088),(s*.026,-.446,.093)],.0015,mat='steel_dark')
    w.cylinder('Exposed_barrel',(0,-.467,.132),(0,-.550,.132),.0095,mat='steel_dark',vertices=32)
    w.tube('Flash_hider_collar',(0,-.546,.132),(0,-.556,.132),.012,.004,mat='steel',vertices=32)
    w.tube('Flash_hider_muzzle',(0,-.579,.132),(0,-.586,.132),.012,.004,mat='steel_dark',vertices=32)
    for i in range(5):
        a=i*math.tau/5; x=.0105*math.cos(a); z=.132+.0105*math.sin(a)
        w.cylinder('Flash_hider_cage',(x,-.554,z),(x,-.581,z),.0025,mat='steel_dark',vertices=16)
    # H&K iron-sight bridge configuration: no integrated telescope or reflex optic.
    w.box('Fixed_sight_bridge',(0,-.035,.208),(.035,.326,.010),mat='polymer',bevel=.0015)
    for y in (-.179,.104):
        w.profile('Sight_bridge_support',[(y-.013,.177),(y+.013,.177),(y+.011,.209),(y-.010,.209)],.030,mat='polymer',bevel=.002)
    w.box('Natural_bridge_rail_base',(0,-.035,.216),(.034,.328,.008),mat='steel_dark',bevel=.0008)
    for i in range(26):
        y=-.190+i*.0124
        w.box('Fixed_bridge_rail_tooth',(0,y,.222),(.038,.0075,.006),mat='steel_dark',bevel=.0007)
    aperture(w,'Rear_iron_aperture',.106,.240,.009)
    w.box('Rear_iron_base',(0,.104,.226),(.027,.024,.011),mat='steel',bevel=.001)
    w.box('Front_iron_post',(0,-.181,.239),(.0035,.005,.020),mat='steel_dark',bevel=.0005)
    for s in (-1,1):
        w.profile('Front_iron_ear',[(-.194,.221),(-.169,.221),(-.173,.249),(-.190,.249)],.004,x=s*.012,mat='steel_dark',bevel=.001)
    for s in (-1,1):
        if s<0: w.profile('Receiver_molded_side_panel',[(-.170,.097),(.099,.097),(.122,.121),(.104,.152),(-.177,.152),(-.191,.131)],.0015,x=s*.028,mat='steel_dark',bevel=.0010)
        else: w.profile('Receiver_rear_side_panel',[(-.028,.098),(.099,.098),(.122,.121),(.104,.152),(-.028,.152)],.0015,x=s*.028,mat='steel_dark',bevel=.0010)
        w.line('Receiver_mold_seam',[(s*.026,.122,.171),(s*.026,-.183,.171)],.00065,mat='rubber')
    w.profile('Ejection_port',[(-.146,.132),(-.044,.132),(-.044,.155),(-.146,.155)],.001,x=.020,mat='rubber',bevel=.002)
    w.box('Visible_bolt',(.0215,-.096,.143),(.001,.094,.017),mat='steel',bevel=.001,part='bolt')
    w.profile('Case_deflector',[(-.034,.123),(-.007,.130),(-.010,.157),(-.034,.157)],.013,x=.034,mat='polymer',bevel=.002)
    w.box('Top_charging_track',(0,-.023,.195),(.009,.179,.004),mat='rubber',bevel=.001)
    w.profile('Top_charging_handle',[(-.075,.196),(-.022,.196),(-.022,.204),(-.073,.205)],.013,mat='steel',bevel=.001,part='bolt')
    w.box('Charging_tab',(-.023,-.071,.201),(.042,.014,.010),mat='polymer',bevel=.002,part='bolt')
    loft_z(w,'Polymer_curved_magazine',[(.072,-.096,.017,.038),(.016,-.101,.018,.040),(-.039,-.117,.018,.042),(-.093,-.142,.018,.043),(-.137,-.171,.018,.043)],'polymer','magazine')
    groove_mag(w,[(.04,-.132,-.063),(-.017,-.146,-.074),(-.073,-.170,-.094),(-.125,-.207,-.132)],.036,'steel_dark',3)
    for s in (-1,1):
        for z,y in [(-.014,-.089),(-.087,-.124)]:
            w.box('Magazine_molded_coupler',(s*.020,y,z),(.008,.019,.014),mat='polymer',bevel=.002,part='magazine')
    w.profile('Magazine_floorplate',[(-.219,-.134),(-.126,-.145),(-.125,-.153),(-.221,-.142)],.042,mat='polymer',bevel=.0015,part='magazine')
    trigger(w,.031,.044,[(.078,.043),(-.039,.043),(-.043,.002),(-.029,-.012),(.054,-.012),(.073,.003)],mat='polymer')
    w.profile('Magazine_release_paddle',[(-.049,.040),(-.036,.034),(-.044,.011),(-.058,.015)],.023,mat='polymer',bevel=.001)
    screws(w,[(.132,.102),(.072,.060),(-.137,.063),(-.224,.105)],x=.030,r=.004)
    for s in (-1,1):
        w.cylinder('Ambi_selector',(s*.023,.070,.076),(s*.030,.070,.076),.007,mat='steel_dark')
        w.profile('Selector_lever',[(.071,.079),(.045,.070),(.047,.062),(.077,.069)],.003,x=s*.032,mat='polymer',bevel=.001)
    return finish(w,'Approx. overall length 1.015 m. Full-length G36 with original open-frame stock locked extended, long six-vent handguard and manufacturer-style low sight bridge with mechanical irons only; no optical carry-handle unit.',mag=(0,-.096,.065),bolt=(0,-.07,.198))


def build_m14(api):
    w=_ExternalEnvelope(api.weapon('M14Rifle','M14 Rifle','Rifle'),0.86)
    # Continuous sectional walnut stock with a narrow wrist and broadened comb.
    loft_y(w,'Walnut_stock',[(.493,.033,.027,.074),(.462,.037,.030,.075),(.360,.050,.029,.071),(.261,.071,.024,.050),(.204,.088,.021,.028),(.151,.086,.022,.031),(.071,.070,.028,.039),(-.076,.066,.031,.037),(-.220,.075,.029,.029),(-.367,.086,.023,.025),(-.399,.090,.020,.021)],'wood')
    loft_y(w,'Steel_buttplate',[(.490,.033,.028,.075),(.500,.032,.028,.075)],'steel_dark')
    w.profile('Buttplate_shoulder_flap',[(.497,.105),(.473,.111),(.449,.107),(.450,.100),(.492,.096)],.046,mat='steel',bevel=.001)
    loft_y(w,'Walnut_comb',[(.248,.099,.021,.016),(.282,.119,.024,.013),(.398,.111,.026,.013),(.451,.102,.026,.013)],'wood')
    w.profile('Receiver_bed',[(-.177,.109),(.132,.108),(.158,.129),(.144,.153),(.102,.161),(-.154,.157),(-.180,.143)],.041,mat='steel_dark',bevel=.002)
    loft_y(w,'Rounded_receiver_heel',[(.114,.140,.022,.018),(.144,.142,.022,.020),(.156,.136,.021,.017)],'steel')
    w.box('Receiver_ejection_recess',(0,-.030,.157),(.032,.117,.003),mat='rubber',bevel=.002)
    w.profile('External_bolt_top',[(-.095,.151),(.017,.151),(.029,.165),(-.084,.165)],.033,mat='steel',bevel=.001,part='bolt')
    loft_y(w,'Brown_handguard',[(-.174,.122,.025,.022),(-.193,.127,.027,.025),(-.283,.130,.025,.024),(-.377,.132,.020,.020)],'wood_dark')
    for s in (-1,1):
        w.line('Handguard_side_seam',[(s*.023,-.195,.113),(s*.020,-.367,.117)],.0007,mat='steel_dark')
    w.cylinder('Long_exposed_barrel',(0,-.372,.131),(0,-.565,.131),.0095,mat='steel_dark',vertices=32)
    w.cylinder('Forward_gas_cylinder',(0,-.350,.101),(0,-.494,.101),.011,mat='steel',vertices=32)
    w.cylinder('Gas_cylinder_plug',(0,-.490,.101),(0,-.510,.101),.010,mat='steel_dark',vertices=24)
    w.profile('Gas_cylinder_link',[(-.497,.091),(-.477,.091),(-.475,.137),(-.494,.137)],.016,mat='steel',bevel=.001)
    w.cylinder('Handguard_front_band',(0,-.377,.117),(0,-.386,.117),.025,mat='steel_dark',vertices=32)
    w.cylinder('Front_sight_barrel_band',(0,-.553,.131),(0,-.568,.131),.014,mat='steel_dark',vertices=32)
    w.profile('Front_sight_base',[(-.571,.136),(-.547,.136),(-.547,.164),(-.569,.164)],.024,mat='steel_dark',bevel=.001)
    w.box('Front_sight_blade',(0,-.558,.176),(.0035,.004,.024),mat='steel',bevel=.0005)
    for s in (-1,1):
        w.profile('Front_sight_protective_ear',[(-.572,.157),(-.546,.157),(-.550,.184),(-.566,.184)],.004,x=s*.012,mat='steel_dark',bevel=.001)
    w.tube('Long_flash_hider_rear',(0,-.566,.131),(0,-.575,.131),.012,.0045,mat='steel_dark',vertices=32)
    w.tube('Long_flash_hider_muzzle',(0,-.619,.131),(0,-.626,.131),.012,.0045,mat='steel_dark',vertices=32)
    for i in range(5):
        a=i*math.tau/5; x=.0104*math.cos(a); z=.131+.0104*math.sin(a)
        w.cylinder('Long_flash_hider_bridge',(x,-.574,z),(x,-.620,z),.0026,mat='steel_dark',vertices=16)
    w.box('Rear_sight_base',(0,.108,.162),(.042,.046,.015),mat='steel_dark',bevel=.001)
    aperture(w,'Rear_aperture',.111,.191,.009)
    w.profile('Rear_sight_stem',[(.104,.162),(.120,.162),(.117,.189),(.107,.189)],.011,mat='steel',bevel=.001)
    pin(w,'Rear_sight_adjustment',.108,.170,width=.062,r=.012,mat='steel')
    for s in (-1,1):
        for i in range(16):
            a=i*math.tau/16; y=.108+.011*math.cos(a); z=.170+.011*math.sin(a)
            w.line('Sight_dial_knurl',[(s*.027,y,z),(s*.033,y,z)],.0006,mat='steel_dark')
    w.profile('Operating_rod',[(-.357,.098),(.052,.098),(.083,.114),(.082,.128),(.067,.131),(.049,.114),(-.355,.110)],.009,x=.027,mat='steel',bevel=.001,part='bolt')
    w.cylinder('Charging_handle',(.025,.047,.123),(.055,.047,.130),.0055,mat='steel',part='bolt')
    w.sphere('Charging_handle_grasp',(.057,.047,.132),(.008,.015,.008),mat='steel_dark',part='bolt')
    loft_z(w,'Twenty_round_box_magazine',[(.064,-.070,.015,.036),(.012,-.071,.015,.037),(-.056,-.077,.015,.038),(-.108,-.085,.015,.038)],'steel_dark','magazine')
    for s in (-1,1):
        w.profile('Magazine_pressed_panel',[(-.110,.024),(-.038,.024),(-.039,-.090),(-.122,-.094)],.001,x=s*.0156,mat='blued',bevel=.002,part='magazine')
        for y in (-.101,-.061): w.line('Magazine_stamp',[(s*.0162,y,.015),(s*.0162,y-.006,-.087)],.0008,mat='steel',part='magazine')
    w.profile('Magazine_floorplate',[(-.127,-.106),(-.043,-.113),(-.043,-.120),(-.127,-.113)],.035,mat='steel',bevel=.001,part='magazine')
    trigger(w,.072,.045,[(.142,.050),(.012,.045),(.006,.012),(.019,-.009),(.112,-.009),(.136,.013)])
    w.profile('Magazine_release',[(-.025,.039),(-.007,.034),(-.009,.013),(-.024,.015)],.016,mat='steel',bevel=.001)
    w.line('Safety_tab',[(0,.018,.030),(0,.018,.006)],.003,mat='steel_dark')
    screws(w,[(.121,.089),(-.368,.09)],x=.027,r=.0035)
    w.line('Front_sling_loop',[(-.016,-.383,.078),(-.017,-.383,.061),(.017,-.383,.061),(.016,-.383,.078)],.0022,mat='steel',closed=True)
    w.line('Rear_sling_loop',[(-.014,.390,-.021),(-.014,.390,-.036),(.014,.390,-.036),(.014,.390,-.021)],.0022,mat='steel',closed=True)
    return finish(w,'Approx. overall length 1.126 m. M14 service-rifle walnut stock, solid brown handguard, box magazine, external operating-rod handle and aperture iron sights; no scope.',mag=(0,-.070,.06),bolt=(.03,.047,.126))

# Keep this final definition after all constructors so partial builds remain usable.
def build_all(api, only=None):
    out=[]
    builders=[('MP5',build_mp5),('AKM',build_akm),('M16A4',build_m16),('Uzi',build_uzi),('MAC10',build_mac10),('FAL',build_fal),('G36',build_g36),('M14Rifle',build_m14)]
    for asset_id,builder in builders:
        if only is None or asset_id in only: out.append(builder(_ArtAPI(api)))
    if only is None or {'DragunovSVD','AWMSniperRifle'}.intersection(only):
        from military_sniper_realism import build_snipers
        out.extend(build_snipers(api,only))
    return out
