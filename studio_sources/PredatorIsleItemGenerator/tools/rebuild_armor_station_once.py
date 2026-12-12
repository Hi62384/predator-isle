"""Narrow guarded armor-station repair; verify every other authored file unchanged."""
from pathlib import Path
import hashlib,json,subprocess,sys,argparse
parser=argparse.ArgumentParser();parser.add_argument("--target",choices=["armor_assembly_bench","anvil_station"],default="armor_assembly_bench");target=parser.parse_args().target
R=Path(__file__).resolve().parents[1]
files=[p for folder in ['stations','utility'] for p in (R/'assets'/folder).glob('*') if p.suffix in ['.glb','.blend','.json'] and p.stem not in [target,'build_manifest']]
hashfile=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
before={str(p.relative_to(R)):hashfile(p) for p in files}
cmd=['blender','-b','--threads','2','--python-exit-code','1','--python',str(R/'tools/build_station_assets.py'),'--','--ids',target]
result=subprocess.run(cmd,cwd=R,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,text=True)
print(result.stdout,flush=True)
after={str(p.relative_to(R)):hashfile(p) for p in files}
changed=[p for p in before if before[p]!=after[p]]
record={'command':cmd,'exit_code':result.returncode,'non_target_files_checked':len(files),'unintended_changes':changed,'before':before,'after':after}
(R/'reports/revision'/('armor_station_narrow_rebuild_audit.json' if target=='armor_assembly_bench' else 'anvil_station_narrow_rebuild_audit.json')).write_text(json.dumps(record,indent=2))
assert result.returncode==0 and changed==[],record
assert [line.split()[1] for line in result.stdout.splitlines() if line.startswith('AUTHORED ')]==[target]
print('NARROW_STATION_BUILD_PASS',target,len(files),'non-target hashes unchanged',flush=True)
