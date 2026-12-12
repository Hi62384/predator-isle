#!/usr/bin/env python3
"""Create a read-only-source snapshot for actual native multi-asset review."""
from pathlib import Path
import shutil, json, hashlib, argparse
ROOT=Path(__file__).resolve().parents[1]
parser=argparse.ArgumentParser()
parser.add_argument('--destination',type=Path,default=ROOT.parent/'item_universal_review_gallery')
mode=parser.add_mutually_exclusive_group()
mode.add_argument('--revision',action='store_true')
mode.add_argument('--families',action='store_true')
args=parser.parse_args()
if args.families:
 report_path=ROOT/'reports/revision/family_gallery_validation.json'
 if not report_path.exists():raise SystemExit('Run FamilyGalleryValidation.gd before freezing family review.')
 report=json.loads(report_path.read_text())
 case_hash=hashlib.sha256((ROOT/'tools/family_review_cases.json').read_bytes()).hexdigest()
 if report.get('errors') or report.get('cases_sha256')!=case_hash:raise SystemExit('Family gallery has failed/stale case validation; snapshot was not modified.')
DEST=args.destination.resolve()
if DEST==ROOT:raise SystemExit('Review destination must not overwrite production project')
# Preserve the prior registered snapshot's exact code and case manifest before refresh.
if DEST.exists() and (DEST/'snapshot_manifest.json').exists():
 from datetime import datetime, timezone
 backup=ROOT.parent/'item_revision_checkpoints'/('gallery_'+datetime.now(timezone.utc).strftime('%Y%m%dT%H%M%S%fZ'))
 backup.mkdir(parents=True)
 for name in ['scripts','definitions','Gallery.gd','review_cases.json','project.godot','Main.tscn','snapshot_manifest.json']:
  source=DEST/name
  if source.is_dir():shutil.copytree(source,backup/name)
  elif source.exists():shutil.copy2(source,backup/name)
DEST.mkdir(exist_ok=True)
for folder in ['scripts','definitions','scenes']:
 shutil.copytree(ROOT/folder,DEST/folder,dirs_exist_ok=True,ignore=shutil.ignore_patterns('__pycache__','*.py'))
for p in (ROOT/'assets').rglob('*'):
 if 'authoring' in p.relative_to(ROOT/'assets').parts:continue
 if p.is_file() and p.suffix.lower() in ['.glb','.png','.jpg','.jpeg','.json','.txt','.md','.import','.uid','.tscn','.tres','.res','.gdshader']:
  target=DEST/p.relative_to(ROOT);target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(p,target)
if (ROOT/'.godot/imported').exists():shutil.copytree(ROOT/'.godot/imported',DEST/'.godot/imported',dirs_exist_ok=True)
shutil.copy2(ROOT/('tools/FamilyGallery.gd' if args.families else 'tools/RevisionGallery.gd' if args.revision else 'tools/ReviewGallery.gd'),DEST/'Gallery.gd')
if args.revision or args.families:shutil.copy2(ROOT/('tools/family_review_cases.json' if args.families else 'tools/revision_review_cases.json'),DEST/'review_cases.json')
(DEST/'Main.tscn').write_text('[gd_scene load_steps=2 format=3]\n[ext_resource type="Script" path="res://Gallery.gd" id="1"]\n[node name="Gallery" type="Control"]\nlayout_mode=3\nanchors_preset=15\nanchor_right=1.0\nanchor_bottom=1.0\ngrow_horizontal=2\ngrow_vertical=2\nscript=ExtResource("1")\n')
(DEST/'project.godot').write_text('''config_version=5
[application]
config/name="Predator Isle Universal Runtime Review"
run/main_scene="res://Main.tscn"
config/features=PackedStringArray("4.6","GL Compatibility")
[display]
window/size/viewport_width=1280
window/size/viewport_height=900
window/size/window_width_override=1280
window/size/window_height_override=900
window/stretch/mode="canvas_items"
[rendering]
renderer/rendering_method="gl_compatibility"
[editor]
import/use_multiple_threads=false
[filesystem]
import/blender/enabled=false
''')
manifest={}
for folder in ['scripts','definitions','scenes','assets']:
 for p in (DEST/folder).rglob('*'):
  if not p.is_file() or 'authoring' in p.relative_to(DEST).parts:continue
  digest=hashlib.sha256()
  with p.open('rb') as stream:
   for chunk in iter(lambda:stream.read(1024*1024),b''):digest.update(chunk)
  manifest[str(p.relative_to(DEST))]=digest.hexdigest()
for name in ['Gallery.gd','review_cases.json','project.godot','Main.tscn']:
 if (DEST/name).exists():manifest[name]=hashlib.sha256((DEST/name).read_bytes()).hexdigest()
(DEST/'snapshot_manifest.json').write_text(json.dumps(manifest,indent=2,sort_keys=True))
print(DEST/'project.godot')
print('Snapshot manifest SHA256:',hashlib.sha256((DEST/'snapshot_manifest.json').read_bytes()).hexdigest())
