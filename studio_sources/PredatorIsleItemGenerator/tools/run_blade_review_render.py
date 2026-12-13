import subprocess,sys
from pathlib import Path
p=Path(__file__).resolve().parents[1]
for cmd in [[sys.executable,str(p/'tools/run_godot_test.py'),'res://tests/BladeRealismExport.gd'],['blender','-b','--threads','2','--python-exit-code','1','--python',str(p/'tools/render_blade_realism.py')]]:
 r=subprocess.run(cmd,cwd=p)
 if r.returncode:sys.exit(r.returncode)
print('BLADE_REVIEW_EXPORT_RENDER_COMPLETE')
