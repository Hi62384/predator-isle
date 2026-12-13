#!/usr/bin/env python3
"""Original periodic granite mineral fabric, authored once, never runtime noise.
Interlocking feldspar/quartz/biotite populations, fine inclusions, differential
mineral relief and roughness. No external photographs copied into the asset.
"""
from pathlib import Path
import json, hashlib
import numpy as np
from PIL import Image
from author_surfaces import noise, fbm, cells, smoothstep, normal_map, quantize
ROOT=Path(__file__).resolve().parent

def granite(u,v):
 broad=fbm(u,v,4301,4,octaves=4)
 # Domain deformation makes interlocking grains, not a repeated square grid.
 x=u+(noise(u,v,11,13,4302)-.5)*.016
 y=v+(noise(u,v,13,11,4303)-.5)*.016
 f1,f2,identity=cells(x,y,77,seed=4310)
 _,_,inclusion=cells(x,y,159,seed=4320)
 grain_edge=1-smoothstep(.003,.025,f2-f1)
 micro=fbm(x,y,4330,126,octaves=2)
 feldspar=smoothstep(.40,.47,identity)
 quartz=smoothstep(.15,.21,identity)*(1-feldspar)
 mica=1-smoothstep(.12,.18,identity)
 # Smoky translucent quartz reads differently from warmer opaque feldspar.
 rgb=np.empty((*u.shape,3))
 for channel,(matrix,q,f,m) in enumerate(zip([.66,.65,.61],[.58,.60,.60],[.78,.75,.69],[.42,.43,.41])):
  rgb[...,channel]=matrix*(1-feldspar-quartz-mica)+q*quartz+f*feldspar+m*mica
 fine_mica=(1-smoothstep(.035,.065,inclusion))*(.2+.8*feldspar)
 tint=(broad-.5)*.30+(micro-.5)*.055+(identity-.5)*.05
 rgb+=tint[...,None]
 rgb-=fine_mica[...,None]*.08
 # Weathered outcrop, not polished countertop: broad iron/clay film softens
 # mineral contrast while leaving feldspar/quartz/biotite identity visible.
 film=smoothstep(.38,.68,noise(u,v,3,4,4381))*.35
 rgb=rgb*(1-film[...,None])+np.array([.57,.54,.46])*film[...,None]
 # Grain contacts are subtle weathered relief; no artificial large-cell web.
 rgb-=grain_edge[...,None]*.018
 height=.5+(micro-.5)*.085+(identity-.5)*.035-grain_edge*.026-fine_mica*.022
 rough=np.clip(.88-quartz*.105-mica*.07+(micro-.5)*.06, .72,.96)
 return rgb,height,rough

def main():
 v,u=np.mgrid[0:512,0:512].astype(float)/512
 color,height,rough=granite(u,v)
 maps={'albedo':quantize(color),'normal':quantize(normal_map(height,1.6)),'roughness':quantize(rough)}
 records={}
 for kind,pixels in maps.items():
  path=ROOT/f'granite_{kind}.png';Image.fromarray(pixels).save(path,optimize=True)
  records[kind]={'file':path.name,'sha256':hashlib.sha256(path.read_bytes()).hexdigest(),'bytes':path.stat().st_size}
 manifest=json.loads((ROOT/'surfaces.json').read_text())
 for row in manifest['surfaces']:
  if row['surface']=='granite':row['maps']=records;row['authoring_revision']='weathered-mineral-fabric-096b'
 (ROOT/'surfaces.json').write_text(json.dumps(manifest,indent=2)+'\n')
 (ROOT/'geology_revision.json').write_text(json.dumps({'version':'0.9.6-dev mineral-fabric-2','source':Path(__file__).name,'provenance':'Original periodic mathematical mineral fabric; no third-party pixel inputs.','anatomy':['feldspar grains','smoky quartz grains','dark biotite inclusions','subtle mineral-contact relief'],'maps':records,'reference_scope':'Mineral identity/ordinary copper occurrence informed by museum descriptions, not photo-matched reconstruction.'},indent=2)+'\n')
if __name__=='__main__':main()
