#!/usr/bin/env python3
"""Original periodic quartz surface. Authored once, never generated per seed.
Cloudy mineral inclusions, subdued growth zoning, fine transverse striations.
Portable surface approximation, not volumetric transmission or refraction.
"""
import sys,json,hashlib
from pathlib import Path
import numpy as np
from PIL import Image
ROOT=Path(__file__).resolve().parent
sys.path.insert(0,str(ROOT.parent/'material_surfaces'))
from author_surfaces import noise,fbm,smoothstep,normal_map,quantize
v,u=np.mgrid[:256,:256].astype(float)/256
cloud=fbm(u,v,8192,4,7,4)
frost=smoothstep(.42,.68,cloud)
warp=noise(u,v,4,5,8197)
zone=(.5+.5*np.sin(2*np.pi*(v*11+warp*.35)))
striae=(.5+.5*np.sin(2*np.pi*(v*97+noise(u,v,3,13,8200)*.7)))**12
base=.91+(cloud-.5)*.11+frost*.035-(zone-.5)*.015
rgb=np.clip(np.stack([base*1.01,base,base*.99],axis=-1),.78,.97)
height=.5+striae*.002+noise(u,v,19,23,8202)*.001
rough=np.clip(.68+frost*.27+striae*.035, .64,.98)
records={}
for kind,data in {'albedo':rgb,'normal':normal_map(height,.35),'roughness':rough}.items():
 path=ROOT/f'quartz_{kind}.png';Image.fromarray(quantize(data)).save(path,optimize=True)
 records[kind]={'file':path.name,'sha256':hashlib.sha256(path.read_bytes()).hexdigest(),'bytes':path.stat().st_size}
(ROOT/'manifest.json').write_text(json.dumps({'version':'096-mineral-growth-1','size':256,'tileable':True,'provenance':'Original mathematical PBR maps, no external pixel inputs.','limits':'Surface-only cloudy mineral approximation; no refraction or volumetric transmission.','maps':records},indent=2)+'\n')
