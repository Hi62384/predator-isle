"""Build review sheets from actual captured Godot viewport PNGs."""
import json
import sys
from pathlib import Path
from PIL import Image, ImageOps, ImageDraw

root = Path(sys.argv[1])
manifest = root / "manifest.json"
if not manifest.exists():
    raise SystemExit("No native capture manifest; no review sheet was fabricated.")
data = json.loads(manifest.read_text(encoding="utf-8"))
rows = data.get("captures", [])
entries = [row for row in rows if row.get("error") == 0 and row.get("capture") and (root / row["capture"]).is_file()]
if not entries:
    raise SystemExit("No successful native captures.")
sheets = root / "review_sheets"
sheets.mkdir(exist_ok=True)
cols, count = 4, 16
cell_w, cell_h = 320, 285
for page, start in enumerate(range(0, len(entries), count), 1):
    subset = entries[start:start+count]
    height = ((len(subset) + cols - 1) // cols) * cell_h
    sheet = Image.new("RGB", (cols * cell_w, height), "#131b20")
    draw = ImageDraw.Draw(sheet)
    for i, row in enumerate(subset):
        x, y = (i % cols)*cell_w, (i // cols)*cell_h
        with Image.open(root / row["capture"]) as source:
            thumb = ImageOps.contain(source.convert("RGB"), (cell_w - 12, cell_h - 44))
            sheet.paste(thumb, (x + (cell_w-thumb.width)//2, y+5))
        label = row["item"]
        for line, part in enumerate([label[:45], label[45:90]]):
            draw.text((x+7, y+cell_h-36+line*13), part, fill="#e0e6eb")
    sheet.save(sheets / f"native_catalog_{page:03}.jpg", quality=90, optimize=True)
print(f"Built {(len(entries)+count-1)//count} review sheets from {len(entries)} actual viewport captures.")
