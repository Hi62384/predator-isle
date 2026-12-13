#!/usr/bin/env python3
"""Godot may exit zero after a script load error; assert logs as well as receipts."""
import argparse,json,re
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('logs',nargs='+',type=Path);a=p.parse_args();issues=[]
pattern=re.compile(r'(^|\n)(?:SCRIPT ERROR:|ERROR:|FAIL(?:\s|:)|.*Parse Error:)')
for path in a.logs:
 if not path.is_file():issues.append({'file':str(path),'issue':'missing log'});continue
 text=path.read_text(errors='replace')
 for line in text.splitlines():
  if pattern.search(line):issues.append({'file':str(path),'issue':line})
print(json.dumps({'passed':not issues,'checked_logs':len(a.logs),'issues':issues},indent=2))
raise SystemExit(1 if issues else 0)
