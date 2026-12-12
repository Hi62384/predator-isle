"""Prepare 1K portable PBR albedo variants from verified Poly Haven CC0 photos.
Raw source JPGs are retained; runtime normals repair only invalid RG texels.
See assets/geology_surfaces/PROVENANCE.json for credits and transformations.
"""
from pathlib import Path
from PIL import Image
import numpy as np
import json,hashlib
root=Path(__file__).resolve().parents[1]; out=root/'assets/geology_surfaces'; src=out/'source'
for asset,target,chroma,gain in [('rock_boulder_cracked','weathered_stone',.25,1.4),('rock_boulder_cracked','weathered_sediment',.55,1.4),('cliff_side','bedded_sandstone',.35,1.75)]:
    rgb=np.array(Image.open(src/f'{asset}_diff_1k.jpg').convert('RGB'),dtype=float)/255
    lum=rgb@np.array([.2126,.7152,.0722]);color=np.clip((lum[...,None]+(rgb-lum[...,None])*chroma)*gain,0,1)
    Image.fromarray((color*255).astype('uint8')).save(out/f'{target}_albedo.png')
# Godot normal maps use signed RG and reconstruct positive Z. JPEG may push
# a handful of RG pairs outside the unit disk; blue reconstruction cannot
# make those invalid XY vectors unit length. Preserve every valid RG pair.
normal_source = src/'rock_boulder_cracked_nor_gl_1k.jpg'
pixels=np.asarray(Image.open(normal_source).convert('RGB')).copy()
rg=pixels[...,:2].astype(np.float64)/127.5-1.0
invalid=np.sum(rg*rg,axis=-1)>1.0
for y,x in np.argwhere(invalid):
    direction=rg[y,x]/np.linalg.norm(rg[y,x])
    ideal=(direction+1.0)*127.5
    center=np.rint(ideal).astype(int)
    candidates=[]
    for dr in range(-2,3):
        for dg in range(-2,3):
            value=np.clip(center+np.array([dr,dg]),0,255)
            signed=value/127.5-1.0
            if signed@signed<=1.0:
                candidates.append((float(np.sum((signed-direction)**2)),int(value[0]),int(value[1])))
    assert candidates, 'No unit-disk quantized normal candidate'
    _,r,g=min(candidates)
    pixels[y,x,:2]=[r,g]
rg=pixels[...,:2].astype(np.float64)/127.5-1.0
pixels[...,2]=np.rint((np.sqrt(np.maximum(0.0,1.0-np.sum(rg*rg,axis=-1)))+1.0)*127.5).astype(np.uint8)
runtime_normal=out/'rock_boulder_cracked_normal.png'
Image.fromarray(pixels).save(runtime_normal)
normal_repair={'source':str(normal_source.relative_to(root)),'runtime':str(runtime_normal.relative_to(root)),'changed_rg_pixels':int(invalid.sum()),'pixel_count':int(invalid.size),'operation':'Preserve all valid source RG bytes. Project only invalid RG pairs to nearest quantized unit-disk vector along original direction; reconstruct positive Z from final RG. Raw CC0 JPG unchanged.','sha256':hashlib.sha256(runtime_normal.read_bytes()).hexdigest()}
assets=[]
for name,title,authors,coverage in [('rock_boulder_cracked','Rock Boulder Cracked',{'Photography':'Dimitrios Savva','Processing':'Dario Barresi'},1.4),('cliff_side','Cliff Side',{'Photography':['Dario Barresi','James Ray Cock'],'Processing':'Jenelle van Heerden'},1.8)]:
 assets.append({'asset':title,'provider':'Poly Haven','asset_url':'https://polyhaven.com/a/'+name,'license':'CC0 1.0 Universal','license_spdx':'CC0-1.0','attribution':'Created using '+title+' from Poly Haven, licensed under CC0 1.0 Universal.','license_url':'https://polyhaven.com/license','authors':authors,'downloaded_utc':'2026-10-28','source_resolution':'1K','source_coverage_metres':coverage,'processing':'Albedo luminance/chroma adjustment for geological palette. Raw source JPGs unchanged. Rock Boulder Cracked runtime normal repairs invalid RG texels and reconstructs positive Z; Cliff Side normal and all roughness unchanged. No AI-generated imagery.','source_files':{p.name:{'sha256':hashlib.sha256(p.read_bytes()).hexdigest(),'url':'https://dl.polyhaven.org/file/ph-assets/Textures/jpg/1k/'+name+'/'+p.name} for p in src.glob(name+'*.jpg')}})
(out/'PROVENANCE.json').write_text(json.dumps({'assets':assets,'runtime_normal_repair':normal_repair},indent=2)+'\n')
