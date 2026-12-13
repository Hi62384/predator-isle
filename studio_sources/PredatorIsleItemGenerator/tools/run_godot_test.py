#!/usr/bin/env python3
"""Run one Godot script and reject engine/script errors even if SceneTree quits 0.
Use inside run_guarded.py; this does not replace resource limits or locking.
"""
import argparse, subprocess, sys
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('script');p.add_argument('--project',default=str(Path(__file__).resolve().parents[1]));p.add_argument('--godot',default='godot');a=p.parse_args()
process=subprocess.Popen([a.godot,'--headless','--path',a.project,'--script',a.script],stdout=subprocess.PIPE,stderr=subprocess.STDOUT,text=True,bufsize=1)
errors=[]
for line in process.stdout:
 print(line,end='',flush=True)
 if any(token in line for token in ['SCRIPT ERROR:','Parse Error:','ERROR: Failed to load','ERROR: Failed to create','ERROR: Condition ','ERROR:']):
  errors.append(line.rstrip())
  process.terminate()
  try:
   tail,_=process.communicate(timeout=10)
   if tail:print(tail,end='',flush=True)
  except subprocess.TimeoutExpired:
   process.kill();process.wait()
  break
code=process.wait()
if errors:
 print('STRICT_ENGINE_GATE: engine/script diagnostics fail this test regardless of its own exit status.',flush=True)
 sys.exit(code or 2)
sys.exit(code)
