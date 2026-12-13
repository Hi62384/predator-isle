#!/usr/bin/env python3
"""Tiny real Godot PCK fixture; validates extraction, corruption rejection and mount.
Run through run_guarded.py. The MZ prefix is deliberately not an executable build.
"""
import importlib.util,json,struct,subprocess,tempfile
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
spec=importlib.util.spec_from_file_location('bundle',ROOT/'tools/verify_schema3_bundle.py');m=importlib.util.module_from_spec(spec);spec.loader.exec_module(m)
def godot(root,script):
 (root/'test.gd').write_text(script)
 r=subprocess.run(['godot','--headless','--path',str(root),'--script','res://test.gd'],text=True,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
 assert r.returncode==0 and 'ERROR:' not in r.stdout,r.stdout
with tempfile.TemporaryDirectory(prefix='item_pck_fixture_',dir='/tmp') as td:
 d=Path(td);(d/'project.godot').write_text('config_version=5\n');(d/'payload.txt').write_text('exact fixture bytes\n')
 godot(d,'extends SceneTree\nfunc _init():\n var p=PCKPacker.new()\n assert(p.pck_start("'+str(d/'fixture.pck')+'") == OK)\n assert(p.add_file("res://packed_only.txt","'+str(d/'payload.txt')+'") == OK)\n assert(p.flush() == OK)\n quit()\n')
 data=(d/'fixture.pck').read_bytes();exe=d/'fixture.exe';exe.write_bytes(b'MZ'+bytes(126)+data+struct.pack('<Q',len(data))+b'GDPC');info=m.extract(exe,d/'extracted.pck');assert (d/'extracted.pck').read_bytes()==data;entries=m.verify_pack_entries(d/'extracted.pck');assert entries['packed_only.txt']['bytes']==20
 corrupted=bytearray(data);index=corrupted.find(b'exact fixture bytes');assert index>=0;corrupted[index]^=1;(d/'corrupt.pck').write_bytes(corrupted)
 try:m.verify_pack_entries(d/'corrupt.pck')
 except ValueError:pass
 else:raise AssertionError('Corrupt payload accepted')
 (d/'fixture.pck').unlink();(d/'payload.txt').unlink()
 godot(d,'extends SceneTree\nfunc _init():\n assert(not FileAccess.file_exists("res://packed_only.txt"))\n assert(ProjectSettings.load_resource_pack("'+str(d/'extracted.pck')+'"))\n assert(FileAccess.get_file_as_string("res://packed_only.txt")=="exact fixture bytes\\n")\n quit()\n')
 failures=0
 for raw in [b'MZ'+bytes(150),b'XX'+exe.read_bytes()[2:],exe.read_bytes()[:-12]+struct.pack('<Q',2**63)+b'GDPC',exe.read_bytes()[:-12]+struct.pack('<Q',len(data)-4)+b'GDPC']:
  exe.write_bytes(raw)
  try:m.extract(exe,d/'bad.pck')
  except ValueError:failures+=1
 assert failures==4
 print(json.dumps({'real_pck_roundtrip':True,'corrupt_inputs_rejected':failures,'corrupt_payload_rejected':True,'pack':info,'native_windows_tested':False}))
