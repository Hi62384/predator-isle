"""Malformed/historical release gates must fail before touching any artifacts."""
import json, subprocess, sys, tempfile
from pathlib import Path
root=Path(__file__).resolve().parents[1]
with tempfile.TemporaryDirectory(prefix='item_package_gate_') as directory:
 d=Path(directory)
 for value in [None,2,3.5,'3',True,4]:
  gate={'package_authorized':True}
  if value is not None:gate['release_schema']=value
  p=d/'gate.json';p.write_text(json.dumps(gate))
  result=subprocess.run([sys.executable,str(root/'tools/package_release.py'),'--gate',str(p),'--output',str(d/'out')],capture_output=True,text=True)
  assert result.returncode != 0 and 'explicit release_schema 3' in result.stderr,(value,result.stdout,result.stderr)
  assert not (d/'out').exists(),'Bad gate wrote output'
print('SCHEMA3_PACKAGE_GATE 6 passed')
