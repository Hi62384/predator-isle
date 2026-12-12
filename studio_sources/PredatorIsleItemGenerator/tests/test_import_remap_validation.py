#!/usr/bin/env python3
"""Export remap metadata may omit editor params, never alter/miss target payloads."""
import hashlib,importlib.util,json,tempfile
from pathlib import Path
spec=importlib.util.spec_from_file_location('bundle',Path(__file__).resolve().parents[1]/'tools/verify_schema3_bundle.py');m=importlib.util.module_from_spec(spec);spec.loader.exec_module(m)
with tempfile.TemporaryDirectory() as td:
 r=Path(td);(r/'assets').mkdir();(r/'.godot/imported').mkdir(parents=True)
 p='assets/model.glb.import';target='.godot/imported/model.scn';data=b'verified mesh payload'
 (r/target).write_bytes(data);entries={target:{'sha256':hashlib.sha256(data).hexdigest()}}
 raw='[remap]\nimporter="scene"\ntype="PackedScene"\npath="res://'+target+'"\n'
 (r/p).write_text(raw+'\n[params]\neditor_only=true\n')
 assert len(m.verify_import_remaps({p:raw},entries,r))==1
 rejected=0
 for text,inventory in [(raw.replace(target,'.godot/imported/other.scn'),entries),(raw,{}),(raw,{target:{'sha256':'0'*64}}),(raw.replace('path=','missing='),entries)]:
  try:m.verify_import_remaps({p:text},inventory,r)
  except ValueError:rejected+=1
  else:raise AssertionError('Invalid remap accepted')
 assert rejected==4
 print(json.dumps({'passed':True,'editor_parameter_strip_allowed':True,'invalid_remaps_rejected':rejected}))
