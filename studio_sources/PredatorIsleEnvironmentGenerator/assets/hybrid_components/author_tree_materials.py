#!/usr/bin/env python3
"""Build small reusable runtime tree atlases from original generated sources.

The source bitmaps were created specifically for Prop Studio with built-in
imagegen, not downloaded/scanned/licensed photographs. This build step only
packs/downsamples texture data, produces conservative approximate material maps,
and authors original curved mesh UVs. It does not run at prop generation time.
"""
from pathlib import Path
import hashlib, json, math
import numpy as np
from PIL import Image, ImageFilter
ROOT=Path(__file__).resolve().parent
OUT=ROOT/'textures';SRC=ROOT/'texture_sources'


def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()
def q(a):return np.rint(np.clip(a,0,1)*255).astype(np.uint8)
def periodic(a):
    # Periodic-plus-smooth decomposition: remove only the low-frequency boundary
    # mismatch, preserving the coarse fissures and photographic microstructure.
    h,w=a.shape;v=np.zeros_like(a)
    v[0,:]=a[-1,:]-a[0,:];v[-1,:]=-v[0,:]
    v[:,0]+=a[:,-1]-a[:,0];v[:,-1]-=a[:,-1]-a[:,0]
    yy,xx=np.mgrid[0:h,0:w]
    denom=2*np.cos(2*np.pi*xx/w)+2*np.cos(2*np.pi*yy/h)-4
    denom[0,0]=1;s=np.fft.fft2(v)/denom;s[0,0]=0
    return a-np.fft.ifft2(s).real

def normal(height,strength=1.0,wrap=False):
    if wrap:
        dx=(np.roll(height,-1,1)-np.roll(height,1,1))*.5
        dy=(np.roll(height,-1,0)-np.roll(height,1,0))*.5
    else:dy,dx=np.gradient(height)
    n=np.dstack((-dx*strength,dy*strength,np.ones_like(height)))
    n/=np.linalg.norm(n,axis=2,keepdims=True)
    return q(n*.5+.5)

def write_maps(name,images):
    records={}
    for kind,image in images.items():
        path=OUT/f'{name}_{kind}.png';image.save(path,optimize=True)
        imported=Path(str(path)+'.import')
        if imported.exists():
            text=imported.read_text().replace('mipmaps/generate=false','mipmaps/generate=true')
            imported.write_text(text)
        records[kind]={'file':path.name,'sha256':sha(path),'bytes':path.stat().st_size}
    return records

def blade(name,width):
    vertices=[];uvs=[];faces=[]
    for row in range(5):
        t=row/4
        for col in range(3):
            x=(col-1)*width*.5
            z=.075*math.sin(math.pi*t)-.075*t*t
            z+=.025*math.sin(math.pi*t)*(1-abs(col-1))+x*.065*math.sin(t*4.3)
            vertices.append((x+.014*math.sin(math.pi*t),t,z))
            uvs.append((col*.25,.5166015625+t*.4833984375))
    for row in range(4):
        for col in range(2):
            a=row*3+col+1;b=a+3
            faces.extend([(a,b,b+1),(a,b+1,a+1)])
    lines=['# Original cambered blade, 16 triangles; original four-cell alpha atlas.','o '+name]
    lines+=['v '+' '.join(f'{x:.7f}' for x in p) for p in vertices]
    lines+=['vt '+' '.join(f'{x:.7f}' for x in p) for p in uvs]
    lines+=['s 1']+['f '+' '.join(f'{x}/{x}' for x in f) for f in faces]
    text='\n'.join(lines)+'\n'
    for suffix in ('.obj','.obj.txt'):(ROOT/(name+suffix)).write_text(text)
    return sha(ROOT/(name+'.obj'))

def spray_mesh(species="oak_spray"):
    vertices=[];uvs=[];faces=[]
    for card in range(2):
        angle=card*1.43;base=len(vertices)
        for row in range(3):
            t=row/2
            for col in range(2):
                x=(col*2-1)*.48
                z=.065*t*t+.035*math.sin(math.pi*t)*(1-abs(col-1))
                vertices.append((x*math.cos(angle)+z*math.sin(angle),t,-x*math.sin(angle)+z*math.cos(angle)))
                uvs.append((col*.5,.5166015625+t*.4833984375))
        for row in range(2):
            for col in range(1):
                a=base+row*2+col+1;b=a+2
                faces.extend([(a,b,b+1),(a,b+1,a+1)])
    lines=['# Original two-plane cambered oak terminal sprig; 8 total triangles.','o leaf_'+species]
    lines+=['v '+' '.join(f'{x:.7f}' for x in p) for p in vertices]
    lines+=['vt '+' '.join(f'{x:.7f}' for x in p) for p in uvs]
    lines+=['s 1']+['f '+' '.join(f'{x}/{x}' for x in f) for f in faces]
    text='\n'.join(lines)+'\n'
    for suffix in ('.obj','.obj.txt'):(ROOT/('leaf_'+species+suffix)).write_text(text)
    return sha(ROOT/('leaf_'+species+'.obj'))

def leaves(species,source_name=None):
    source_name=source_name or f'{species}_leaves_generated_original.png'
    image=Image.open(SRC/source_name).convert('RGBA')
    tile=image.width//2
    atlas=Image.new('RGBA',(512,512),(0,0,0,0))
    for index in range(4):
        x,y=(index%2)*tile,(index//2)*tile
        cell=image.crop((x,y,x+tile,y+tile))
        if species.endswith('_spray'):
            # Remove only isolated sub-percent edge fragments belonging to the
            # adjacent authoring quadrant. Never retain a floating leaf scrap.
            pixels=np.asarray(cell).copy();mask=pixels[...,3]>8;seen=np.zeros(mask.shape,bool);regions=[]
            for yy0,xx0 in zip(*np.where(mask)):
                if seen[yy0,xx0]:continue
                stack=[(int(yy0),int(xx0))];seen[yy0,xx0]=True;region=[]
                while stack:
                    yy0,xx0=stack.pop();region.append((yy0,xx0))
                    for dy,dx in ((-1,0),(1,0),(0,-1),(0,1)):
                        yy1,xx1=yy0+dy,xx0+dx
                        if 0<=yy1<mask.shape[0] and 0<=xx1<mask.shape[1] and mask[yy1,xx1] and not seen[yy1,xx1]:
                            seen[yy1,xx1]=True;stack.append((yy1,xx1))
                regions.append(region)
            minimum=max(map(len,regions))*.90
            for region in regions:
                if len(region)>=minimum:continue
                ys,xs=zip(*region);pixels[np.asarray(ys),np.asarray(xs),3]=0
            cell=Image.fromarray(pixels)
        # Anchor each actual petiole to the blade's local centerline. Centering
        # the image rectangle instead can leave a 5mm visible floating gap even
        # when the mesh transform is exact. Preserve the complete source alpha.
        coverage=np.asarray(cell)[...,3]>127
        yy,xx=np.where(coverage)
        xmin,xmax,ymin,ymax=int(xx.min()),int(xx.max()),int(yy.min()),int(yy.max())
        anchor_x=float(np.median(xx[yy>=ymax-max(3,int((ymax-ymin)*.035))]))
        if species.endswith("_spray"):
            rgba=np.asarray(cell).astype(float); stem=coverage & (rgba[:,:,0]>rgba[:,:,1]*.95) & (np.indices(coverage.shape)[0]>ymax-(ymax-ymin)*.15)
            sy,sx=np.where(stem)
            if len(sy):anchor_x=float(np.median(sx[sy>=sy.max()-2]))
        scale=min(240/max(ymax-ymin+1,1),118/max(anchor_x-xmin,xmax-anchor_x,1))
        cropped=cell.crop((xmin,ymin,xmax+1,ymax+1))
        cropped=cropped.resize((max(1,round(cropped.width*scale)),max(1,round(cropped.height*scale))),Image.Resampling.LANCZOS)
        final_alpha=np.asarray(cropped)[...,3]>127
        final_y,final_x=np.where(final_alpha)
        bottom=int(final_y.max());bottom_x=float(np.median(final_x[final_y==bottom]))
        if species.endswith("_spray"):
            rgba=np.asarray(cropped).astype(float);stem=final_alpha & (rgba[:,:,0]>rgba[:,:,1]*.95) & (np.indices(final_alpha.shape)[0]>bottom-cropped.height*.15)
            sy,sx=np.where(stem)
            if len(sy):bottom=int(sy.max());bottom_x=float(np.median(sx[sy==bottom]))
        px=round(128-bottom_x);py=247-bottom
        atlas.paste(cropped,((index%2)*256+px,(index//2)*256+py))
    a=np.asarray(atlas).astype(float)/255
    luminance=a[:,:,:3]@np.array([.2126,.7152,.0722])
    smooth=np.asarray(Image.fromarray(q(luminance)).filter(ImageFilter.GaussianBlur(1.2))).astype(float)/255
    # Deliberately tiny relief: veins are primarily color detail, never ridged
    # embossed plastic. Mesh geometry supplies the larger camber and curl.
    height=.5+(luminance-smooth)*.018
    rough=np.clip(.81+(smooth-.25)*.08,.76,.86)
    name=species if species.endswith('_spray') else f'{species}_leaf'
    maps=write_maps(name,{'albedo':atlas,'normal':Image.fromarray(normal(height,1.4)),'roughness':Image.fromarray(q(rough))})
    digest=spray_mesh(species) if species.endswith('_spray') else blade('leaf_'+species,.83 if species=='oak' else 1.05)
    return {'maps':maps,'source':source_name,'source_sha256':sha(SRC/source_name),'mesh_sha256':digest,'size':512,'cells':4,'triangles_per_component':8 if species.endswith('_spray') else 16}

def bark():
    source=SRC/'oak_bark_generated_original.png'
    rgb=np.asarray(Image.open(source).convert('RGB').resize((512,512),Image.Resampling.LANCZOS)).astype(float)/255
    rgb=np.stack([periodic(rgb[:,:,i]) for i in range(3)],axis=-1)
    gray=rgb@np.array([.2126,.7152,.0722])
    smooth=np.asarray(Image.fromarray(q(gray)).filter(ImageFilter.GaussianBlur(1.0))).astype(float)/255
    height=periodic(smooth)
    maps=write_maps('oak_bark',{'albedo':Image.fromarray(q(rgb)),'normal':Image.fromarray(normal(height,2.4,True)),'roughness':Image.fromarray(q(np.clip(.91+(gray-.4)*.06,.86,.96)))})
    return {'maps':maps,'source':source.name,'source_sha256':sha(source),'size':512,'tile_metres':1/1.65,'height_note':'Conservative approximate relief from original generated bark structure; not measured/scanned PBR.'}

def beech_bark():
    source=SRC/'beech_bark_generated_original.png'
    rgb=np.asarray(Image.open(source).convert('RGB').resize((512,512),Image.Resampling.LANCZOS)).astype(float)/255
    rgb=np.stack([periodic(rgb[:,:,i]) for i in range(3)],axis=-1)
    gray=rgb@np.array([.2126,.7152,.0722])
    maps=write_maps('beech_bark',{'albedo':Image.fromarray(q(rgb)),'normal':Image.fromarray(normal(gray,.35,True)),'roughness':Image.fromarray(q(np.clip(.86+(gray-.5)*.04,.82,.90)))})
    return {'maps':maps,'source':source.name,'source_sha256':sha(source),'size':512,'tile_metres':1.0,'height_note':'Smooth gray beech, conservative approximate shallow relief from original generated source.'}

def pine():
    source=SRC/'pine_dense_bough_generated_original.png'
    image=Image.open(source).convert('RGBA').resize((496,496),Image.Resampling.LANCZOS)
    atlas=Image.new('RGBA',(512,512));atlas.paste(image,(8,8))
    path=OUT/'pine_spray.png';atlas.save(path,optimize=True)
    imported=Path(str(path)+'.import')
    if imported.exists():imported.write_text(imported.read_text().replace('mipmaps/generate=false','mipmaps/generate=true'))
    return {'source':source.name,'source_sha256':sha(source),'file':path.name,'sha256':sha(path),'bytes':path.stat().st_size,'size':512,'whole_shoot_metres':.35}

def conifer_species():
    source=SRC/'conifer_species_dense_source.png'
    image=Image.open(source).convert('RGBA');tile=image.width//2;records={}
    for index,species in enumerate(('spruce','fir','cypress')):
        cell=image.crop(((index%2)*tile,(index//2)*tile,(index%2+1)*tile,(index//2+1)*tile))
        a=np.asarray(cell);yy,xx=np.where(a[:,:,3]>127)
        xmin,xmax,ymin,ymax=int(xx.min()),int(xx.max()),int(yy.min()),int(yy.max())
        anchor=float(np.median(xx[yy>=ymax-2]))
        scale=min(494/max(ymax-ymin+1,1),242/max(anchor-xmin,xmax-anchor,1))
        cropped=cell.crop((xmin,ymin,xmax+1,ymax+1));cropped=cropped.resize((max(1,round(cropped.width*scale)),max(1,round(cropped.height*scale))),Image.Resampling.LANCZOS)
        atlas=Image.new('RGBA',(512,512));atlas.paste(cropped,(round(256-(anchor-xmin)*scale),504-cropped.height))
        path=OUT/(species+'_spray.png');atlas.save(path,optimize=True)
        records[species+'_spray']={'source':source.name,'source_sha256':sha(source),'source_quadrant':index,'file':path.name,'sha256':sha(path),'bytes':path.stat().st_size,'size':512,'whole_shoot_metres':.95}
    return records

def main():
    OUT.mkdir(exist_ok=True)
    records={'oak_leaf':leaves('oak'),'maple_leaf':leaves('maple'),'oak_bark':bark(),'pine_spray':pine(),'oak_spray':leaves('oak_spray','oak_dense_spray_source.png')}
    for species in ('maple','birch','beech','willow','acacia','mangrove'):records[species+'_spray']=leaves(species+'_spray',species+'_dense_spray_source.png')
    records.update(conifer_species())
    records['beech_bark']=beech_bark()
    manifest={'version':'original-tree-surface-2','provenance':'Original built-in imagegen bitmap sources and original authored curved meshes; no external photographic pixels reused. Prompts retained in texture_sources/PROVENANCE.md.','color_space':{'albedo':'sRGB RGBA/RGB','normal':'linear tangent OpenGL +Y','roughness':'linear red channel absolute value'},'assets':records}
    (OUT/'tree_materials_manifest.json').write_text(json.dumps(manifest,indent=2)+'\n')
    components=json.loads((ROOT/'components.json').read_text())
    for species in ('oak','maple','oak_spray','maple_spray','birch_spray','beech_spray','willow_spray','acacia_spray','mangrove_spray'):components['leaf_'+species]='res://assets/hybrid_components/leaf_'+species+'.obj'
    (ROOT/'components.json').write_text(json.dumps(components,indent=2)+'\n')
    p=ROOT.parents[1]/'scripts/geometry/BotanicalGeometry.gd';text=p.read_text()
    import re
    for species in ('oak','maple','oak_spray','maple_spray','birch_spray','beech_spray','willow_spray','acacia_spray','mangrove_spray'):
        digest=records[species if species.endswith('_spray') else species+'_leaf']['mesh_sha256']
        pattern='"leaf_'+species+'":"[a-zA-Z0-9_]+"'
        if re.search(pattern,text):text=re.sub(pattern,'"leaf_'+species+'":"'+digest+'"',text)
    p.write_text(text)
    print(json.dumps(manifest,indent=2))
if __name__=='__main__':main()
