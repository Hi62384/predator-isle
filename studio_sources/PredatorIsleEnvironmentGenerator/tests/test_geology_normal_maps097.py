"""Validate narrow CC0 geology runtime RG correction; no threshold relaxation."""
import hashlib,json
from pathlib import Path
import numpy as np
from PIL import Image
r=Path(__file__).resolve().parents[1];p=r/'assets/geology_surfaces'
a=np.asarray(Image.open(p/'source/rock_boulder_cracked_nor_gl_1k.jpg').convert('RGB'))
b=np.asarray(Image.open(p/'rock_boulder_cracked_normal.png').convert('RGB'))
source_rg=a[...,:2].astype(float)/127.5-1;invalid=np.sum(source_rg*source_rg,axis=-1)>1
signed=b.astype(float)/127.5-1
length_error=float(np.abs(np.linalg.norm(signed,axis=-1)-1).max())
blue_expected=.5+.5*np.sqrt(np.clip(1-np.sum(signed[...,:2]**2,axis=-1),0,1))
blue_error=float(np.abs(b[...,2]/255-blue_expected).max())
changed=int(np.any(a[...,:2]!=b[...,:2],axis=-1).sum())
checks={'exactly_six_invalid_source_pixels':int(invalid.sum())==6,'exactly_six_changed_rg_pixels':changed==6,'valid_source_rg_exact':np.array_equal(a[~invalid,:2],b[~invalid,:2]),'all_runtime_rg_in_unit_disk':bool(np.all(np.sum(signed[...,:2]**2,axis=-1)<=1)),'length_contract':length_error<.018,'blue_contract':blue_error<=1.6/255}
report={'passed':all(checks.values()),'checks':checks,'changed_rg_pixels':changed,'total_pixels':int(invalid.size),'max_length_error':length_error,'max_blue_error':blue_error,'source_sha256':hashlib.sha256((p/'source/rock_boulder_cracked_nor_gl_1k.jpg').read_bytes()).hexdigest(),'runtime_sha256':hashlib.sha256((p/'rock_boulder_cracked_normal.png').read_bytes()).hexdigest()}
(r/'reports/geology_realism097/normal_map_repair.json').write_text(json.dumps(report,indent=2)+'\n')
print(json.dumps(report));assert report['passed']
