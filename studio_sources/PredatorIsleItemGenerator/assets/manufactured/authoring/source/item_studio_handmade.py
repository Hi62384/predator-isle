"""Six original exterior-only survival/historical game props, candidate revision.
No functional internals, construction dimensions or operational simulation.
Existing animation roots are preserved; source builders are loaded in isolated namespaces.
"""
import importlib.util, math
from pathlib import Path
import bpy
from mathutils import Vector
SRC=Path(__file__).resolve().parent
IDS={'PipePistol','ScrapRevolver','SingleShotSurvivalRifle','ScrapShotgun','Musket','Blunderbuss'}

def isolated(name):
    spec=importlib.util.spec_from_file_location('_handmade_candidate_'+name,SRC/(name+'.py'))
    m=importlib.util.module_from_spec(spec);spec.loader.exec_module(m);return m

def surface_materials(api):
    photo=SRC.parents[2]/'materials'/'photographic'
    out={}
    for key in ['wood','wood_dark','walnut','steel','steel_dark','steel_light','blued','blued_matte','blued_polished','stainless','brass','improvised_steel','shotgun_oxidized','faded_binding','shotgun_cloth']:
        wood=key in ['wood','wood_dark','walnut'];brass=key=='brass';cloth=key in ['faded_binding','shotgun_cloth']
        m=bpy.data.materials.new('Handmade_'+('wood_' if wood else '')+key);m.use_nodes=True;m.use_backface_culling=True
        bs=m.node_tree.nodes.get('Principled BSDF')
        rgb=(.12,.073,.039) if wood else ((.25,.18,.075) if brass else ((.055,.058,.045) if cloth else ((.09,.105,.115) if key in ('steel_dark','blued','blued_matte','blued_polished') else (.16,.175,.18))))
        bs.inputs['Base Color'].default_value=(*rgb,1);m.diffuse_color=(*rgb,1)
        bs.inputs['Metallic'].default_value=0 if wood or cloth else .82
        bs.inputs['Roughness'].default_value=.64 if wood else (.9 if cloth else (.47 if brass else .48))
        if wood:
            for suffix,socket,space in [('col','Base Color','sRGB'),('nor_gl','Normal','Non-Color')]:
                p=photo/('fine_grained_wood_'+suffix+'_1k.png');assert p.exists(),p
                n=m.node_tree.nodes.new('ShaderNodeTexImage');n.image=bpy.data.images.load(str(p),check_existing=True);n.image.colorspace_settings.name=space;n.image.pack()
                if socket=='Normal':
                    nm=m.node_tree.nodes.new('ShaderNodeNormalMap');nm.inputs['Strength'].default_value=.1;m.node_tree.links.new(n.outputs['Color'],nm.inputs['Color']);m.node_tree.links.new(nm.outputs['Normal'],bs.inputs[socket])
                else:m.node_tree.links.new(n.outputs['Color'],bs.inputs[socket])
        else:
            # Existing original microfinish, low strength. No giant cloud/noise bumps.
            p=SRC/'textures'/('brass_roughness.png' if brass else 'steel_roughness.png')
            if False and p.exists() and not cloth:
                n=m.node_tree.nodes.new('ShaderNodeTexImage');n.image=bpy.data.images.load(str(p),check_existing=True);n.image.colorspace_settings.name='Non-Color';n.image.pack();m.node_tree.links.new(n.outputs['Color'],bs.inputs['Roughness'])
        if key in ('improvised_steel','shotgun_oxidized'):
            for filename,socket,space in [('salvaged_steel_albedo.png','Base Color','sRGB'),('salvaged_steel_roughness.png','Roughness','Non-Color')]:
                tx=m.node_tree.nodes.new('ShaderNodeTexImage');tx.image=bpy.data.images.load(str(SRC/'textures_handmade_candidate'/filename),check_existing=True);tx.image.colorspace_settings.name=space;tx.image.pack();m.node_tree.links.new(tx.outputs['Color'],bs.inputs[socket])
        out[key]=m
    api.materials.update(out)

def rounded_loft(stations,sides=32,steps=4,power=.82):
    # Closed contour surface with bounded interpolation, deliberately no pointed cap poles.
    sec=[]
    for a,b in zip(stations,stations[1:]):
        for j in range(steps):
            t=j/steps;t=t*t*(3-2*t);sec.append(tuple(a[k]*(1-t)+b[k]*t for k in range(4)))
    sec.append(stations[-1]);vs=[];fs=[]
    for y,w,bot,top in sec:
        for k in range(sides):
            a=math.tau*k/sides;c=math.cos(a);s=math.sin(a)
            vs.append((w*math.copysign(abs(c)**power,c),y,(top+bot)/2+(top-bot)/2*math.copysign(abs(s)**power,s)))
    for j in range(len(sec)-1):
        for k in range(sides):
            a=j*sides+k;b=j*sides+(k+1)%sides;fs.append((a,b,b+sides,a+sides))
    fs += [tuple(reversed(range(sides))),tuple((len(sec)-1)*sides+k for k in range(sides))]
    return vs,fs

class CandidateAPI:
    def __init__(self,api):self.api=api;self.materials=api.materials
    def __getattr__(self,key):return getattr(self.api,key)
    def weapon(self,*args):
        w=self.api.weapon(*args);finish=w.finish;mesh=w.mesh
        def candidate_mesh(name,vertices,faces,**kw):
            # Replace log-like forearm with an elliptical, shouldered piece seated under receiver.
            if name=='Long trigger guard rear tang':
                poly=[(.197,-.047),(.078,-.035),(.060,-.037),(.188,-.050)]
                n=len(poly);vertices=[(x,y,z) for x in [-.0065,.0065] for y,z in poly]
                faces=[tuple(reversed(range(n))),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
                kw.update(weighted=False,smooth=False,bevel=.0004)
            elif name=='Short uneven foregrip':
                vertices,faces=rounded_loft([(-.065,.018,-.027,.027),(-.105,.022,-.032,.033),(-.185,.021,-.027,.033),(-.235,.018,-.016,.032),(-.255,.013,.001,.027)])
                kw.update(weighted=False,smooth=True)
            elif name=='Hand bent retaining strap':
                cy=sum(v[1] for v in vertices)/len(vertices)
                stations=[(-.065,.018,-.027,.027),(-.105,.022,-.032,.033),(-.185,.021,-.027,.033),(-.235,.018,-.016,.032),(-.255,.013,.001,.027)]
                rows=[]
                for y in [cy+.006,cy-.006]:
                    a,b=next((a,b) for a,b in zip(stations,stations[1:]) if b[0]<=y<=a[0])
                    t=(y-a[0])/(b[0]-a[0]);t=t*t*(3-2*t)
                    w0,bot,top=[a[k]*(1-t)+b[k]*t for k in range(1,4)]
                    rows.append((y,w0+.0012,bot-.0012,top+.0012))
                vertices,faces=rounded_loft(rows,steps=1)
                kw.update(weighted=False,smooth=True)
            elif name=='rough_shaped_reclaimed_stock':
                vertices,faces=rounded_loft([(.032,.021,.001,.051),(.075,.020,-.023,.047),(.115,.019,-.049,.033),(.16,.021,-.055,.026),(.205,.024,-.069,.029),(.28,.027,-.094,.031),(.332,.026,-.101,.031)])
                kw.update(weighted=False,smooth=True)
            elif name=='frayed_wrist_binding':
                cy=sum(v[1] for v in vertices)/len(vertices)
                stations=[(.032,.021,.001,.051),(.075,.020,-.023,.047),(.115,.019,-.049,.033),(.16,.021,-.055,.026),(.205,.024,-.069,.029),(.28,.027,-.094,.031),(.332,.026,-.101,.031)]
                rows=[]
                for y in [cy-.003,cy+.003]:
                    a,b=next((a,b) for a,b in zip(stations,stations[1:]) if a[0]<=y<=b[0])
                    t=(y-a[0])/(b[0]-a[0]);t=t*t*(3-2*t)
                    w0,bot,top=[a[k]*(1-t)+b[k]*t for k in range(1,4)]
                    rows.append((y,w0+.0008,bot-.0008,top+.0008))
                vertices,faces=rounded_loft(rows,steps=1)
                kw.update(weighted=False,smooth=True)
            elif name=='rough_wood_forearm':
                vertices,faces=rounded_loft([(-.327,.014,.011,.033),(-.31,.021,-.002,.038),(-.22,.023,-.003,.039),(-.172,.019,.005,.037)])
                kw.update(weighted=False,smooth=True)
            ob=mesh(name,vertices,faces,**kw)
            if w.id=='ScrapShotgun' and name=='formed_trigger_guard':
                # Closed guard has planar top caps; smoothing through the acute rim
                # inverted two exported vertex normals despite correct face winding.
                for face in ob.data.polygons:
                    z=[ob.data.vertices[i].co.z for i in face.vertices]
                    if max(z)-min(z)<1e-7:face.use_smooth=False
                ob.data.normals_split_custom_set([(0.,0.,0.)]*len(ob.data.loops));ob.data.update()
            return ob
        w.mesh=candidate_mesh
        def candidate_finish(notes=''):
            for part,objects in list(w.parts.items()):
                for ob in list(objects):
                    name=ob.name
                    if 'splintered_left_stock_patch' in name:
                        objects.remove(ob);bpy.data.objects.remove(ob,do_unlink=True);continue
                    mat=ob.matrix_world.copy();inv=mat.inverted()
                    for v in ob.data.vertices:
                        p=mat@v.co
                        if any(s in name for s in ['Bent_flat_guard','Thin_bent_guard']):
                            # Retain attached upper ends while reducing oversized hoop depth.
                            if p.z<0:p.z*=.77
                        if w.id in ('PipePistol','ScrapRevolver') and part=='trigger' and p.z<0:p.z*=.73
                        if w.id=='PipePistol' and 'Exposed_backstrap' in name:
                            t=max(0,min(1,-p.z/.07));p.y-=.003*math.sin(math.pi*t)
                        if w.id=='PipePistol' and 'Salvaged_wood_grip' in name:
                            t=max(0,min(1,(-p.z)/.07));p.x*=.95+.12*math.sin(math.pi*t);p.y-=.003*math.sin(math.pi*t)
                        if w.id=='ScrapRevolver' and 'Worn_wood_grip' in name:
                            t=max(0,min(1,-p.z/.07));p.x*=.9+.16*math.sin(math.pi*t)
                        v.co=inv@p
                    ob.data.update()
            rec=finish(notes+' Candidate exterior repair: shaped contact surfaces, restrained satin metal and fine directional timber; no operational internals.')
            rec['candidate_art_status']='Pending strict export and actual multi-angle review'
            return rec
        w.finish=candidate_finish
        return w

def finish_uv(api):
    for col in bpy.data.collections:
        if col.name not in IDS:continue
        pistol=col.name in ('PipePistol','ScrapRevolver')
        for ob in col.objects:
            if ob.type!='MESH':continue
            uv=ob.data.uv_layers.active
            for p in ob.data.polygons:
                if not any(t in ob.data.materials[p.material_index].name.lower() for t in ('wood','walnut')):continue
                for li in p.loop_indices:
                    v=ob.matrix_world@ob.data.vertices[ob.data.loops[li].vertex_index].co;n=p.normal
                    if abs(n.x)>=max(abs(n.y),abs(n.z)):
                        uv.data[li].uv=((v.y+.3*v.z)/.15,v.z/.36) if pistol else (v.z/.16,-v.y/.75)
                    elif abs(n.z)>=abs(n.y):uv.data[li].uv=(v.x/.16,-v.y/.75)
                    else:uv.data[li].uv=(v.x/.16,v.z/.16)

def build_all(api,only=None):
    selected=IDS if only is None else set(only)&IDS;result=[]
    for ident in sorted(selected):
        surface_materials(api);wrapped=CandidateAPI(api)
        if ident in ('PipePistol','ScrapRevolver'):
            mod=isolated('lane_pipe_realism_fix' if ident=='PipePistol' else 'lane_scrap_revolver_fix')
            mod.material=lambda _:None
        elif ident=='ScrapShotgun':
            mod=isolated('lane_shotguns_realism');mod._scrap_finish=lambda _:None
        else:mod=isolated('final_historical_corrections')
        result += mod.build_all(wrapped,only={ident})
    finish_uv(api)
    return result
