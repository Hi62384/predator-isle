from pathlib import Path
import zipfile,json,hashlib
R=Path(__file__).resolve().parents[1];D=R.parent/'item_revision_checkpoints';D.mkdir(exist_ok=True)
archive=D/'schema3_core_20261028_checkpoint.zip'
with zipfile.ZipFile(archive,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=3) as z:
 for folder in ['scripts','definitions','scenes','tests','tools','docs','assets/modules','assets/materials/wear']:
  for f in (R/folder).rglob('*'):
   if f.is_file() and '__pycache__' not in f.parts and not f.name.endswith(('.import','.pyc')):z.write(f,str(f.relative_to(R)))
 for name in ['project.godot','export_presets.cfg','README.md','RELEASE_REPORT.md','BRIEF_OVERHAUL.md','API_CONTRACT.md']:
  z.write(R/name,name)
h=hashlib.sha256(archive.read_bytes()).hexdigest()
(D/'schema3_core_20261028_checkpoint.json').write_text(json.dumps({'archive':str(archive),'sha256':h,'bytes':archive.stat().st_size,'scope':'Source/config/tests/docs plus new authored modules and generated wear masks. Unchanged large assets remain in preserved project/pre-schema3 archive; not a standalone deliverable.'},indent=2)+'\n')
print(archive,h,archive.stat().st_size)
