"""Isolated M1911A1-style exterior study, reference-led rebuild after rejected pack.
Visual game prop only. No functional interiors or manufacturing precision.
Reference: official Springfield Mil-Spec product photos (local study-only reference copies).
Original mesh authoring. No logos, source-image textures, or third-party 3D models.
"""
from math import sin, cos, pi, sqrt


from item_studio_m1911_integrity import CleanStudyWeapon
class M1911ArtWeapon(CleanStudyWeapon):
    def finish(self,notes=''):
        record=super().finish(notes)
        for obj in self.collection.objects:
            if obj.type!='MESH':continue
            uv=obj.data.uv_layers.active
            for poly in obj.data.polygons:
                if 'walnut' not in obj.data.materials[poly.material_index].name.lower():continue
                for li in poly.loop_indices:
                    v=obj.matrix_world@obj.data.vertices[obj.data.loops[li].vertex_index].co
                    # Grip grain follows its angled long axis; no long-rifle UV swap.
                    uv.data[li].uv=((-v.y-v.z*.27)/.08,v.z/.18)
        record['wood_uv_revision']='Grip-aligned grain/checkering, not inherited horizontal long-stock projection.'
        return record

ASSET_ID='M1911'
REF_URL='https://www.springfield-armory.com/1911-series-handguns/1911-mil-spec-handguns/1911-mil-spec-45-acp-handgun-california-compliant/'


def mm(p): return tuple(x*.001 for x in p)
def photo(x,z): return ((300-x)*.252,(310-z)*.252)
def trace(points): return [photo(x,z) for x,z in points]


def catmull(ps,steps=3,closed=True):
    """Curve through measured visual landmarks (unlike shrink-wrapped corner cutting)."""
    out=[]; n=len(ps)
    for i in range(n if closed else n-1):
        a=ps[(i-1)%n] if closed or i else ps[0]
        b=ps[i]; c=ps[(i+1)%n]; d=ps[(i+2)%n] if closed or i+2<n else ps[-1]
        for j in range(steps):
            t=j/steps; t2=t*t; t3=t2*t
            out.append(tuple(.5*((2*b[k])+(-a[k]+c[k])*t+(2*a[k]-5*b[k]+4*c[k]-d[k])*t2+(-a[k]+3*b[k]-3*c[k]+d[k])*t3) for k in range(2)))
    if not closed:out.append(ps[-1])
    return out

def bounded_frame_nose(ps,steps=2):
    """One local cap correction: retain every traced landmark and all other curve tangents."""
    n=len(ps); limited={4,5,6,7,8,9}; tangents=[]
    for i,b in enumerate(ps):
        a=ps[(i-1)%n];c=ps[(i+1)%n]
        t=((c[0]-a[0])*.5,(c[1]-a[1])*.5)
        if i in limited:
            length=sqrt(t[0]*t[0]+t[1]*t[1])
            prev=sqrt((b[0]-a[0])**2+(b[1]-a[1])**2)
            nxt=sqrt((c[0]-b[0])**2+(c[1]-b[1])**2)
            cap=.6*min(prev,nxt)
            if length>cap and length>0:t=(t[0]*cap/length,t[1]*cap/length)
        tangents.append(t)
    out=[]
    for i,b in enumerate(ps):
        c=ps[(i+1)%n];m0=tangents[i];m1=tangents[(i+1)%n]
        for j in range(steps):
            t=j/steps;t2=t*t;t3=t2*t
            out.append(tuple((2*t3-3*t2+1)*b[k]+(t3-2*t2+t)*m0[k]+(-2*t3+3*t2)*c[k]+(t3-t2)*m1[k] for k in range(2)))
    return out


class S:
    def __init__(self,w):self.w=w
    def mesh(self,n,vs,fs,mat='blued',part='fixed',bevel=0,smooth=True,weighted=False):
        return self.w.mesh(n,[mm(v) for v in vs],fs,mat=mat,part=part,bevel=bevel*.001,smooth=smooth,weighted=weighted)
    def profile(self,n,ps,width,mat='blued',part='fixed',x=0,bevel=.2):
        return self.w.profile(n,[(y*.001,z*.001) for y,z in ps],width*.001,x=x*.001,mat=mat,part=part,bevel=bevel*.001)
    def box(self,n,c,size,mat='blued',part='fixed',bevel=.15):
        return self.w.box(n,mm(c),mm(size),mat=mat,part=part,bevel=bevel*.001)
    def cyl(self,n,a,b,r,mat='blued',part='fixed',v=48):
        return self.w.cylinder(n,mm(a),mm(b),r*.001,mat=mat,part=part,vertices=v)
    def tube(self,n,a,b,r,ri,mat='blued',part='fixed',v=48):
        return self.w.tube(n,mm(a),mm(b),r*.001,ri*.001,mat=mat,part=part,vertices=v)
    def line(self,n,ps,r,mat='black_oxide',part='fixed'):
        return self.w.line(n,[mm(p) for p in ps],r*.001,mat=mat,part=part)
    def pivot(self,p,pos,axis,motion):self.w.pivot(p,mm(pos),axis=axis,motion=motion)


def set_face_materials(obj,s,mats,selector):
    # Material assignment only; native execution remains with the assembler.
    obj.data.materials.clear()
    for key in mats:obj.data.materials.append(s.w.api.materials[key])
    for p in obj.data.polygons:p.material_index=selector(p)


def cut_profile(s,obj,name,ps,xmin,xmax):
    """Bounded exterior recess only. The temporary closed cutter is removed immediately."""
    import bpy,bmesh
    N=len(ps); vs=[mm((x,y,z)) for x in (xmin,xmax) for y,z in ps]
    fs=[tuple(reversed(range(N))),tuple(range(N,2*N))]+[(i,(i+1)%N,(i+1)%N+N,i+N) for i in range(N)]
    me=bpy.data.meshes.new(name+'_temporary');me.from_pydata(vs,[],fs);me.update()
    bm=bmesh.new();bm.from_mesh(me);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(me);bm.free()
    cutter=bpy.data.objects.new(name+'_temporary',me);s.w.collection.objects.link(cutter)
    bpy.ops.object.select_all(action='DESELECT');obj.select_set(True);bpy.context.view_layer.objects.active=obj
    mod=obj.modifiers.new(name,'BOOLEAN');mod.operation='DIFFERENCE';mod.solver='EXACT';mod.object=cutter
    bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.data.objects.remove(cutter,do_unlink=True)
    if me.users==0:bpy.data.meshes.remove(me)
    obj.select_set(False)


def cleanup_native(obj):
    """Remove only sub-micrometre modifier remnants; never broad cosmetic decimation."""
    import bmesh
    bm=bmesh.new();bm.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=1e-7)
    bmesh.ops.dissolve_degenerate(bm,dist=1e-7,edges=list(bm.edges))
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(obj.data);bm.free();obj.data.update()


def subtle_bevel(obj,width=.12,segments=2):
    import bpy
    bpy.ops.object.select_all(action='DESELECT');obj.select_set(True);bpy.context.view_layer.objects.active=obj
    m=obj.modifiers.new('Small machined edge breaks','BEVEL');m.width=width*.001;m.segments=segments;m.limit_method='ANGLE';m.angle_limit=.6
    bpy.ops.object.modifier_apply(modifier=m.name)
    cleanup_native(obj)
    for p in obj.data.polygons:p.use_smooth=abs(p.normal.y)<.9
    obj.select_set(False)


def union_frame_guard(s,frame_obj,guard_obj):
    import bpy
    bpy.ops.object.select_all(action='DESELECT');frame_obj.select_set(True);bpy.context.view_layer.objects.active=frame_obj
    mod=frame_obj.modifiers.new('Continuous forged guard junction','BOOLEAN');mod.operation='UNION';mod.solver='EXACT';mod.object=guard_obj
    bpy.ops.object.modifier_apply(modifier=mod.name)
    s.w.parts['fixed'].remove(guard_obj)
    bpy.data.objects.remove(guard_obj,do_unlink=True)
    subtle_bevel(frame_obj,.12,2)
    for p in frame_obj.data.polygons:
        # Preserve the true machined side planes; rounded perimeter remains smoothly shaded.
        p.use_smooth=not(abs(p.normal.x)>.9995 and len(p.vertices)>4)
    frame_obj.select_set(False)
    return frame_obj


def slide(s):
    # One continuous flat/crown skin. Incised serrations are vertex recesses, not glued ribs.
    sidez=31.9; r=12.45
    section=[(-r,10.1),(-r,17),(-r,sidez)]
    section += [(-r*cos(a),sidez+8.35*sin(a)) for a in [i*pi/24 for i in range(1,24)]]
    section += [(r,sidez),(r,17),(r,10.1)]
    # Front quarter's lower cheek rises to expose the lower cylindrical exterior housing.
    stations=[(-159.0,0),(-157.8,0),(-146,0),(-132,0),(-125,0),(-118,0),(-112,0),(-100,0),(-78,0),(-65.5,0),(-63,0),(-35,0),(-29,0)]
    for i in range(22):
        y=-23+i*1.55
        stations += [(y-.52,0),(y-.30,1),(y+.20,1),(y+.43,0)]
    stations += [(12,0),(20,0),(28,0),(34,0)]
    stations=sorted(set(stations));vs=[]
    for y,groove in stations:
        for x,z in section:
            yy=y
            # Skew mesh lines to the photograph's slanted serrations, without skewing the silhouette.
            if -24<y<12:yy-=.19*max(0,z-10.1)
            if y==34:yy-=max(0,z-25)*.46
            lower=10.1
            if y < -112:
                t=min(1,max(0,(-112-y)/18));lower=10.1+6.4*(t*t*(3-2*t))
            zz=lower if z==10.1 else max(lower+.3,z)
            fade=min(1,max(0,(31-z)/2.2))
            xx=x-(1 if x>0 else -1)*.33*groove*fade
            vs.append((xx,yy,zz))
    N=len(section);fs=[]
    for j in range(len(stations)-1):
        for i in range(N):fs.append((j*N+i,j*N+(i+1)%N,(j+1)*N+(i+1)%N,(j+1)*N+i))
    fs += [tuple(reversed(range(N))),tuple((len(stations)-1)*N+i for i in range(N))]
    ob=s.mesh('Continuous_machined_slide',vs,fs,'blued_polished','slide',smooth=True)
    port=catmull([(-65,44),(-32,44),(-32,27),(-33,24),(-35.5,22.1),(-60.8,22.1),(-63.6,24.2),(-65,27)],3)
    cut_profile(s,ob,'Bounded_right_ejection_port',port,-8.2,17)
    # Boolean port edge is retained clean; no bevel across its tiny intersection remnants.
    # Keep machined cheeks planar; only the crown and nose transition are smooth.
    for polygon in ob.data.polygons:
        if abs(polygon.normal.x)>.995:polygon.use_smooth=False
    set_face_materials(ob,s,['blued_polished','blued_matte','black_oxide'],lambda p:1 if p.center.z>.0280 else 0)
    # Lower rounded exterior, visible only beyond the frame's dust-cover end.
    s.cyl('Rounded_recoil_housing_exterior',(0,-158.8,10.0),(0,-105,10.0),7.5,'blued_matte','slide',64)
    # Curved, close-fitting bright exterior hood in the bounded recess, not a silver brick.
    s.profile('Visible_seated_barrel_hood',[(-65.1,23),(-31.9,23),(-31.9,36.8),(-33.2,38.2),(-63.8,38.2),(-65.1,36.8)],16.2,'steel_light','fixed',bevel=.55)
    s.pivot('slide',(0,-25,25),'Y','translation')


def frame(s):
    # Reference perimeter with explicitly constrained nose corners (no spline overshoot).
    pixels=[(171,273),(250,273),(430,272),(600,271),(742,270),(748,270),(750,272),
      (750,299),(748,304),(742,305),(594,305),(572,309),(554,315),(455,315),
      (431,322),(413,337),(402,357),(395,390),(380,414),(363,430),(351,450),
      (333,516),(310,620),(301,663),(286,675),(128,658),(109,650),(103,635),
      (109,609),(136,515),(165,432),(179,392),(175,367),(163,348),(145,338),
      (123,334),(96,334),(74,324),(77,315),(98,291),(118,284),(145,280)]
    ps=bounded_frame_nose(trace(pixels),2)
    # One closed frame loft, not a profile plus an overlapping frontstrap strip.
    # At the centerline the frontstrap is gently convex; the side caps remain genuine flat planes.
    xs=[-10.9,-10.4,-9.5,-7.7,-5,0,5,7.7,9.5,10.4,10.9]
    vs=[]
    for x in xs:
        q=x/10.9
        for y,z in ps:
            yy=y;zz=z
            # Only the forward grip edge receives the smooth wraparound bulge.
            expected=-13.0+(max(0,-z-35))*0.25
            forward_weight=0.0
            if -90<z<-30 and abs(y-expected)<5.0:
                forward_weight=min(1,(-z-30)/7,(90+z)/4)
            yy-=2.6*max(0,1-q*q)**.72*max(0,forward_weight)
            # The underside of the dustcover is forged/rounded as part of this same surface.
            if -114<y<-70 and z<3.4:
                fade=min(1,(-y-70)/9)
                zz+=2.0*q*q*fade
            vs.append((x,yy,zz))
    N=len(ps);fs=[]
    for j in range(len(xs)-1):
        for i in range(N):fs.append((j*N+i,j*N+(i+1)%N,(j+1)*N+(i+1)%N,(j+1)*N+i))
    fs += [tuple(reversed(range(N))),tuple((len(xs)-1)*N+i for i in range(N))]
    ob=s.mesh('Continuous_forged_frame',vs,fs,'blued_matte',bevel=.12,smooth=True)
    for p in ob.data.polygons:
        if abs(p.normal.x)>.9995 and len(p.vertices)>4:p.use_smooth=False
    return ob


def guard(s):
    # Thin variable-radius guard: photograph-derived 27 mm-high oval opening, not oversized U-section.
    outer=catmull(trace([(424,313),(551,313),(553,353),(549,383),(531,410),(507,422),(430,424),(404,418),(390,395),(391,359),(404,332)]),4)
    inner=catmull(trace([(434,321),(542,321),(543,354),(540,378),(525,401),(505,413),(431,415),(413,408),(402,390),(402,362),(414,339)]),4)
    N=len(outer);vs=[]
    for x,p in ((-5.45,outer),(5.45,outer),(-5.45,inner),(5.45,inner)):vs.extend((x,y,z) for y,z in p)
    fs=[]
    for i in range(N):
        j=(i+1)%N;fs += [(i,j,N+j,N+i),(2*N+i,3*N+i,3*N+j,2*N+j),(i,2*N+i,2*N+j,j),(N+i,N+j,3*N+j,3*N+i)]
    return s.mesh('Integrated_thin_rounded_guard',vs,fs,'blued_matte',bevel=.30,smooth=True)


def grip_point(u,v,side=1):
    width=12.3+2.4*v
    if v<.08:width-=4.3*(1-v/.08)**2
    if v>.94:width-=3.0*((v-.94)/.06)**2
    y=1.3+24.5*v+u*width;z=2.3-90*v+u*3.0
    end=min(1,.3+v/.025,.3+(1-v)/.025)
    x=11.25+(.7+3.6*max(0,1-u*u)**.7)*end
    return(side*x,y,z)


def grips(s):
    # One crowned shell per side, with flush material regions for screw diamonds and edge border.
    nu=12;nv=28
    for side in (-1,1):
        vs=[grip_point(-1+2*i/nu,j/nv,side) for j in range(nv+1) for i in range(nu+1)]
        fs=[];uvcenters=[]
        for j in range(nv):
            for i in range(nu):
                a=j*(nu+1)+i;fs.append((a,a+1,a+nu+2,a+nu+1));uvcenters.append((-1+2*(i+.5)/nu,(j+.5)/nv))
        perimeter=list(range(nu+1))+[j*(nu+1)+nu for j in range(1,nv+1)]+list(reversed(range(nv*(nu+1),nv*(nu+1)+nu)))+[j*(nu+1) for j in reversed(range(1,nv))]
        base=len(vs)
        for i in perimeter: x,y,z=vs[i];vs.append((side*10.95,y,z))
        for j,a in enumerate(perimeter):b=perimeter[(j+1)%len(perimeter)];fs.append((a,b,base+(j+1)%len(perimeter),base+j));uvcenters.append((2,2))
        fs.append(tuple(reversed(range(base,len(vs)))));uvcenters.append((2,2))
        ob=s.mesh('Crowned_walnut_grip_'+str(side),vs,fs,'walnut_checkered',smooth=True)
        ob.data.materials.append(s.w.api.materials['walnut'])
        for p,(u,v) in zip(ob.data.polygons,uvcenters):
            plain=abs(u)>.91 or v<.025 or v>.975
            for center in (.13,.88): plain |= abs(u/.54)+abs((v-center)/.115)<1
            p.material_index=1 if plain else 0
        for k,v in enumerate((.13,.88)):
            x,y,z=grip_point(0,v,side); screw(s,'Grip_screw_%d_%d'%(side,k),(x,y,z),side)


def screw(s,name,pos,side,r=2.25):
    x,y,z=pos
    s.cyl(name+'_recess',(x-side*.25,y,z),(x+side*.02,y,z),r+.35,'black_oxide',v=40)
    # Split cap halves create an actual shallow slot, not a white stripe painted on a button.
    gap=.32
    for top in (-1,1):
        a0=__import__('math').asin(gap/r)
        angles=[a0+(pi-2*a0)*i/18 for i in range(19)]
        pts=[(y+r*cos(a),z+top*r*sin(a)) for a in angles]
        s.profile(name+'_cap_'+str(top),pts,.50,'steel_dark',x=x+side*.12,bevel=.07)


def trigger_hammer(s):
    trigger=catmull(trace([(391,329),(432,329),(428,343),(427,358),(431,376),(440,394),(443,400),(391,403)]),3)
    s.profile('Short_curved_trigger_shoe',trigger,8.0,'steel_dark','trigger',bevel=.16)
    # Fine dark grooves on the curved shoe face, visually recessed rather than protruding ribs.
    tr=trace([(431,331),(428,343),(428,358),(431,374),(437,389),(442,398)])
    for j in range(7):s.line('Trigger_face_groove_'+str(j),[(-3+j,y-.08,z) for y,z in tr],.07,'black_oxide','trigger')
    s.pivot('trigger',(0,-31,-16),'Y','translation')
    hp=catmull(trace([(173,221),(163,214),(142,198),(117,186),(114,180),(118,174),(126,174),(145,181),(158,179),(172,170),(183,165),(187,181),(183,204)]),2)
    s.profile('Proportionate_spur_hammer',hp,7.1,'blued','hammer',bevel=.18)
    for i in range(7):
        y,z=photo(119+i*3,175+i*.6)
        s.box('Hammer_spur_cut_'+str(i),(0,y,z),(6.9,.35,.25),'black_oxide','hammer',bevel=0)
    s.pivot('hammer',(0,31,17),'X','rotation')


def grip_safety_housing(s):
    ps=catmull(trace([(151,283),(126,287),(101,296),(84,315),(88,326),(109,331),(136,338),(156,351),(169,370),(173,392),(166,419),(153,452),(147,458),(146,450),(157,416),(162,391),(157,373),(147,359),(128,349),(104,342),(84,336),(76,325),(79,313),(98,291),(124,280)]),2)
    s.profile('Flush_grip_safety_tang',ps,13.5,'blued_matte',bevel=.22)
    # Arched lower housing, enclosed, with longitudinal machined grooves.
    path=[(39.3,-39.3),(42.0,-49),(46,-63),(49.7,-77),(48.5,-84)]
    xs=[-6.5+i*.5 for i in range(27)];vs=[]
    for y,z in path:
        for x in xs:
            outward=1.7*sqrt(max(0,1-(x/6.6)**2))
            groove=.17 if abs((x+6.5)%1.5-.75)<.26 else 0
            vs.append((x,y+outward-groove,z))
    n=len(xs);N=len(vs);vs += [(x,y-1.0,z) for x,y,z in vs];fs=[]
    for offset in (0,N):
        for j in range(len(path)-1):
            for i in range(n-1):
                q=(offset+j*n+i,offset+j*n+i+1,offset+(j+1)*n+i+1,offset+(j+1)*n+i);fs.append(q if not offset else tuple(reversed(q)))
    per=list(range(n))+[j*n+n-1 for j in range(1,len(path))]+list(reversed(range((len(path)-1)*n,(len(path)-1)*n+n-1)))+[j*n for j in reversed(range(1,len(path)-1))]
    for a,b in zip(per,per[1:]+per[:1]):fs.append((a,b,b+N,a+N))
    s.mesh('Arched_serrated_backstrap',vs,fs,'blued_matte',smooth=True)


def muzzle_sights(s):
    # Shallow exterior crown and bushing. No continuous bore, rifling, or functional interior.
    s.tube('Barrel_crown',(0,-162,28.8),(0,-158.5,28.8),8.0,5.6,'steel_light',v=64)
    s.cyl('Dark_capped_muzzle_recess',(0,-159,28.8),(0,-158.6,28.8),5.55,'black_oxide',v=48)
    s.tube('Close_fit_barrel_bushing',(0,-161.2,28.8),(0,-159.2,28.8),11.4,8.1,'stainless','slide',64)
    s.profile('Bushing_lower_tab',[(-161.1,25),(-159,25),(-159,1.5),(-161.1,1.7)],14,'steel_dark','slide',bevel=.3)
    s.cyl('Recoil_plug_face',(0,-161.4,9.7),(0,-159.2,9.7),6.65,'black_oxide','slide',48)
    # Small fixed blade and notched rear sight, with proper width and no stacked toy blocks.
    s.profile('Low_front_sight',trace([(868,149),(917,148),(914,136),(905,129),(873,129)]),3.0,'black_oxide','slide',bevel=.15)
    s.profile('Rear_sight_base',trace([(220,148),(255,148),(251,137),(229,133)]),17,'black_oxide','slide',bevel=.15)
    for side in (-1,1):
        s.profile('Rear_sight_wing_'+str(side),trace([(223,139),(254,139),(249,125),(233,123)]),6.4,'black_oxide','slide',x=side*5.2,bevel=.12)


def controls_magazine(s):
    # Flush pin faces on the right, small actual-shaped control silhouettes on the left.
    for i,(px,pz,r) in enumerate([(487,290,2.5),(186,293,1.8),(151,316,1.7),(225,319,1.25),(130,646,1.7)]):
        y,z=photo(px,pz)
        for side in (-1,1):s.cyl('Flush_frame_pin_%d_%d'%(i,side),(side*10.85,y,z),(side*11.3,y,z),r,'steel_dark',v=32)
    lever=catmull(trace([(484,282),(488,289),(484,297),(427,298),(410,294),(367,295),(359,289),(363,282),(410,283),(426,279)]),2)
    s.profile('Left_slide_stop_lever',lever,1.8,'blued_polished',x=-12.0,bevel=.17)
    safety=catmull(trace([(184,287),(216,286),(228,292),(229,300),(218,305),(188,303),(178,298)]),2)
    s.profile('Small_thumb_safety',safety,2.1,'blued',x=-12.2,bevel=.18)
    y,z=photo(375,402)
    s.cyl('Left_magazine_release_button',(-10.7,y,z),(-11.7,y,z),3,'steel_dark',v=32)
    for i in range(5):s.line('Left_release_face_groove_'+str(i),[(-11.75,y-2+i,z-1.8),(-11.75,y-2+i,z+1.8)],.06,'black_oxide')
    # Right side is the flush slotted end, not a second knurled button.
    screw(s,'Right_slotted_mag_release_end',(11.0,y,z),1,r=2.35)
    # Solid, hidden visual magazine envelope and a thin blued floorplate, not a polymer shoe.
    s.profile('Magazine_visual_envelope',trace([(248,320),(332,333),(276,664),(146,648)]),15,'steel_dark','magazine',bevel=.2)
    floor=trace([(123,653),(277,674),(305,667),(309,671),(299,677),(277,680),(122,659)])
    s.profile('Thin_steel_magazine_floor',catmull(floor,2),22,'black_oxide','magazine',bevel=.15)
    s.pivot('magazine',(0,24,-89),'Z','translation')


def build_all(api,only=None):
    from item_studio_distinct_revolvers import install_reference_wood
    install_reference_wood(api)
    from item_studio_m1911_integrity import CleanStudyWeapon
    api.weapon=lambda ident,label,category:M1911ArtWeapon(api,ident,label,category)
    if only is not None and ASSET_ID not in only:return []
    w=api.weapon(ASSET_ID,'M1911A1-style — isolated realism study','Pistol');s=S(w)
    frame_obj=frame(s);guard_obj=guard(s);union_frame_guard(s,frame_obj,guard_obj)
    slide(s);grips(s);trigger_hammer(s);grip_safety_housing(s);muzzle_sights(s);controls_magazine(s)
    return [w.finish(notes='Reference-led M1911A1-style fixed exterior, roughly 0.218 m overall. One iron-sight configuration; no modular components, logos or functional interiors. Right-side outline, continuous flat/radiused slide, bounded port, thin guard and full-height crowned wood panels derived visually from '+REF_URL+' . Original reference pixels used for private study only, not as textures. Separate slide, translation trigger, spur hammer and inserted magazine. Rebuild after explicitly rejected prototype; visual acceptance remains pending.')]
