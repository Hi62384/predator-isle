"""Original small low-poly botanical components, authored for this application.
No downloaded assets. Local +Y runs from petiole to tip; blade is in XY, cupped in Z.
This reproducible authoring source is intentionally retained with the OBJ meshes.
"""
from pathlib import Path
import math, json
ROOT=Path(__file__).parent

def write(name, strips):
    verts=[]; uvs=[]; faces=[]
    for rows in strips:
        base=len(verts)
        for i,row in enumerate(rows):
            for j,v in enumerate(row):
                verts.append(v); uvs.append((j/2, i/(len(rows)-1)))
        for i in range(len(rows)-1):
            for j in range(2):
                a=base+i*3+j+1; b=a+3
                faces.extend([(a,b,b+1),(a,b+1,a+1)])
    lines=['# Original Predator Isle botanical component; authored mathematically, no external source.','o '+name]
    for v in verts: lines.append('v '+' '.join(f'{x:.6f}' for x in v))
    for uv in uvs: lines.append('vt '+' '.join(f'{x:.6f}' for x in uv))
    lines.append('s 1')
    for f in faces: lines.append('f '+' '.join(f'{x}/{x}' for x in f))
    (ROOT/(name+'.obj')).write_text('\n'.join(lines)+'\n')

def blade(widths, bend=.13, curl=.06):
    rows=[]
    for i,w in enumerate(widths):
        t=i/(len(widths)-1); z=bend*t*t
        rows.append([(-w,t,z-curl*w), (0,t,z+curl*w), (w,t,z-curl*w)])
    return rows

write('leaf_ovate',[blade([.004,.17,.29,.30,.23,.13,.002])])
write('leaf_lance',[blade([.003,.07,.12,.125,.09,.045,.001],.24)])
oak=blade([.003,.10,.21,.15,.29,.21,.27,.16,.12,.001],.18,.18)
for i,row in enumerate(oak):
    t=i/(len(oak)-1)
    for j,(x,y,z) in enumerate(row):
        oak[i][j]=(x+.025*math.sin(math.pi*t),y+(j-1)*.018*math.sin(t*math.pi*3),z+(j-1)*.045*math.sin(t*math.pi*2))
write('leaf_lobed',[oak])
write('leaf_fan',[blade([.003,.06,.25,.48,.59,.53,.25,.001],.05,.10)])
write('petal',[blade([.004,.08,.21,.30,.34,.26,.09,.001],.23,.18)])
# Pinnate frond consists of an authored rachis and attached tapered leaflets.
strips=[blade([.01]*12,.22)]
for i in range(1,11):
    t=i/12; length=.45*math.sin(math.pi*t)**.45
    for side in (-1,1):
        rows=[]
        for j,w in enumerate([.005,.035,.045,.033,.001]):
            s=j/4
            x,y,z=side*length*s,t+s*.20,.22*t*t+.12*s*s
            norm=math.hypot(length,.20); nx,ny=-.20/norm,side*length/norm
            rows.append([(x-nx*w,y-ny*w,z),(x,y,z+.015),(x+nx*w,y+ny*w,z)])
        strips.append(rows)
write('leaf_palm',strips)
strips=[blade([.006]*8,.03)]
for i in range(1,8):
    t=i/9
    for side in (-1,1):
        length=.27*(1-t*.55); rows=[]
        for j,w in enumerate([.003,.012,.001]):
            s=j/2
            x,y,z=side*length*s,t+s*.16,.04*s
            norm=math.hypot(length,.16); nx,ny=-.16/norm,side*length/norm
            rows.append([(x-nx*w,y-ny*w,z),(x,y,z+.004),(x+nx*w,y+ny*w,z)])
        strips.append(rows)
write('leaf_needle',strips)
# Fern pinna: paired tapering pinnules attached to a fine curved central rib.
strips=[blade([.005]*3,.08)]
for i in range(1,6):
    t=i/7
    reach=.31*math.sin(math.pi*t)**.65
    for side in (-1,1):
        rows=[]
        for j,w in enumerate([.004,.073,.001]):
            u=j/2
            x=side*reach*u
            y=t+u*.115
            z=.08*t*t+.035*u*u
            norm=math.hypot(reach,.115); nx,ny=-.115/norm,side*reach/norm
            rows.append([(x-nx*w,y-ny*w,z),(x,y,z+.008),(x+nx*w,y+ny*w,z)])
        strips.append(rows)
write('leaf_fern_pinna',strips)
# Twelve-triangle curved whole-pinna silhouette for dense-scene medium/low LOD.
write('leaf_fern_simple',[blade([.005,.25,.14,.001],.08)])
(ROOT/'components.json').write_text(json.dumps({n:'res://assets/hybrid_components/'+n+'.obj' for n in ['leaf_ovate','leaf_lance','leaf_lobed','leaf_fan','leaf_palm','leaf_needle','leaf_fern_pinna','leaf_fern_simple','petal']},indent=2)+'\n')
(ROOT/'README.md').write_text('''# Original botanical components\n\nThese eleven small UV-mapped OBJ components are original meshes authored for this application using the retained `author_components.py` source. They are **not externally supplied Blender assets**, scanned plants, or anatomically exact species. The generator assembles these reusable templates with procedural trunks, stems and branches. They are intentionally modest low-poly leaves, fronds and petals. Replace a manifest path with an improved licensed GLB/OBJ without changing the generator. No third-party model packs were downloaded.\n''')

def card_component(name, crosses=1, width=.78):
    verts=[];uv=[];faces=[]
    for side in range(crosses):
        angle=side*math.pi/crosses; base=len(verts)
        for row in range(3):
            t=row/2
            for col in range(2):
                x=(col-.5)*width;z=.12*t*t
                verts.append((x*math.cos(angle)+z*math.sin(angle),t,-x*math.sin(angle)+z*math.cos(angle)))
                uv.append((float(col),1-t))
        for row in range(2):
            a=base+row*2+1;faces.extend([(a,a+2,a+3),(a,a+3,a+1)])
    lines=['# Original curved foliage alpha-cluster mesh; see author_foliage_textures.py','o '+name]
    lines += ['v '+' '.join(f'{x:.6f}' for x in v) for v in verts]
    lines += ['vt '+' '.join(f'{x:.6f}' for x in v) for v in uv]
    lines += ['s 1']+['f '+' '.join(f'{x}/{x}' for x in f) for f in faces]
    (ROOT/(name+'.obj')).write_text('\n'.join(lines)+'\n')
card_component('leaf_needle_cluster',3,.70)
card_component('leaf_fern_card',1,.78)
manifest=json.loads((ROOT/'components.json').read_text())
for name in ['leaf_needle_cluster','leaf_fern_card']:manifest[name]='res://assets/hybrid_components/'+name+'.obj'
(ROOT/'components.json').write_text(json.dumps(manifest,indent=2)+'\n')
