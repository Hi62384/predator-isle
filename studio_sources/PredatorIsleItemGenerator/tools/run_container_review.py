from pathlib import Path
import subprocess,sys
R=Path(__file__).resolve().parents[1]
for command in [[sys.executable,str(R/'tools/run_godot_test.py'),'res://tests/ContainerFamilyProfilesTest.gd'],[sys.executable,str(R/'tools/run_godot_test.py'),'res://tests/ContainerFamilyVisualExport.gd'],['blender','-b','--threads','2','--python-exit-code','1','--python',str(R/'tools/render_container_profiles.py')]]:
 result=subprocess.run(command,cwd=R)
 if result.returncode:sys.exit(result.returncode)
print('CONTAINER_FULL_REVIEW_BATCH_COMPLETE')
