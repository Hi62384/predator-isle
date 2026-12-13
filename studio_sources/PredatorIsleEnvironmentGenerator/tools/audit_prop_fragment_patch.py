import os,subprocess,json
from pathlib import Path
root=Path.cwd();out=root/'reports';project='/tmp/prop_audit_final095';env=os.environ.copy()
for key in ['HOME','XDG_DATA_HOME','XDG_CONFIG_HOME','XDG_CACHE_HOME']:
 p=Path('/tmp/prop_audit_final095_fragment_profile')/key;p.mkdir(parents=True,exist_ok=True);env[key]=str(p)
ids='ore_iron__loose_fragment,ore_copper__loose_fragment,ore_titanium__loose_fragment,ore_nickel__loose_fragment,ore_uranium__loose_fragment,ore_loose_collectible_fragments'
for q in range(3):
 report=out/f'independent_perf_audit_final095_fragments_q{q}.json'
 subprocess.run(['godot','--headless','--path',project,'--script','res://tests/audit_prop_pipeline.gd','--','--quality',str(q),'--seeds','24681,785122,963173','--ids',ids,'--no-warm','--report',str(report)],env=env,check=True)
 print('FRAGMENT_PATCH_AUDIT_Q',q,'COMPLETE',flush=True)
