from pathlib import Path
import subprocess,sys,json
R=Path(__file__).resolve().parents[1]
p=R/'reports/revision/device_polish_defensive_fix_receipt.json'
if not p.exists() or json.loads(p.read_text()).get('exit_code')!=0:raise SystemExit('Current selective authoring prerequisite has not passed')
for cmd in [['godot','--headless','--editor','--path',str(R),'--import','--quit'],[sys.executable,'tools/run_godot_test.py','tests/AuthoredDeviceProfilesTest.gd']]:
 r=subprocess.run(cmd,cwd=R)
 if r.returncode:sys.exit(r.returncode)
