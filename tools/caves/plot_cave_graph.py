#!/usr/bin/env python3
"""Render the native cave graph export as lightweight SVG inspection views."""
import json, sys, math
from pathlib import Path
from xml.sax.saxutils import escape

source, out = map(Path, sys.argv[1:3])
data = json.loads(source.read_text())
regions = [r for r in data["regions"] if r.get("valid")]
edges = [(e["points"], e.get("entrance", False), False) for r in regions for e in r["edges"]]
edges += [(e["points"], False, True) for e in data["cross_region_connections"]]
shafts = [(s["start"],s["end"]) for r in regions for s in r.get("shafts", [])]
volumes = [(v["a"],v["b"],v["radius_m"]) for r in regions for v in r.get("geological_volumes",[])]
nodes = [n for r in regions for n in r["nodes"]]
points = [p for path,_,_ in edges for p in path] + [n["point"] for n in nodes]
if not points:
    raise SystemExit("No generated cave graph to plot")
min_y,max_y = min(p[1] for p in points),max(p[1] for p in points)
views = [("top",lambda p:(p[0],p[2])),("side",lambda p:(p[0],-p[1])),
         ("isometric",lambda p:((p[0]-p[2])*.866,(p[0]+p[2])*.5-p[1]*.85))]
out.mkdir(parents=True, exist_ok=True)
for name,project in views:
    xy = [project(p) for p in points]
    x0,x1=min(p[0] for p in xy),max(p[0] for p in xy)
    y0,y1=min(p[1] for p in xy),max(p[1] for p in xy)
    k=min(1370/max(1,x1-x0),770/max(1,y1-y0))
    def pos(p):
        x,y=project(p)
        return 35+(x-x0)*k,90+(y-y0)*k
    def color(y):
        t=max(0,min(1,(y-min_y)/max(1,max_y-min_y)))
        return f"hsl({int(195+115*t)},72%,{int(44+20*t)}%)"
    def line(a,b,stroke,width=1.1,opacity=0.8):
        x,y=pos(a); u,v=pos(b)
        return f'<line x1="{x:.1f}" y1="{y:.1f}" x2="{u:.1f}" y2="{v:.1f}" stroke="{stroke}" stroke-width="{width}" opacity="{opacity}" stroke-linecap="round"/>'
    result=['<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1440 900"><rect width="1440" height="900" fill="#11151b"/>',
      f'<text x="35" y="40" fill="#fff" font-family="sans-serif" font-size="24">Predator Isle · native cave graph · {name}</text>',
      f'<text x="35" y="66" fill="#b7c2d0" font-family="sans-serif" font-size="15">{len(regions)} admitted regions · Y {min_y:.0f} to {max_y:.0f} · cyan/purple: elevation; yellow: entrances; pale: cross-region links</text>']
    for a,b,r in volumes:
        result.append(line(a,b,color((a[1]+b[1])/2),max(2,min(12,2*r*k)),.25))
    for path,entrance,cross in edges:
        for a,b in zip(path,path[1:]):
            result.append(line(a,b,"#f8ce65" if entrance else "#c8d4e3" if cross else color((a[1]+b[1])/2),1.5 if entrance else .9))
    for a,b in shafts:
        result.append(line(a,b,"#e3a066",1.4))
    for n in nodes:
        x,y=pos(n["point"]); mouth=n["surface_entrance"]
        r=3.5 if mouth else max(1.5,min(7,n["radius_m"]*k))
        result.append(f'<circle cx="{x:.1f}" cy="{y:.1f}" r="{r:.1f}" fill="{"#f8ce65" if mouth else color(n["point"][1])}" opacity=".78"/>')
    result.append('</svg>')
    (out/f"cave-{name}.svg").write_text("\n".join(result))
print(f"Rendered {len(edges)} actual graph edges, {len(nodes)} nodes, {len(volumes)} erosion sweeps into three SVG views.")
