# Close-up tissue refinement — December 13 feedback

Reference: five user-supplied close-up and 40-specimen images. This is a first
implementation checkpoint, not an assertion of reference fidelity.

- Constrain the exposed side of seated tube caps to their buried support
  tangent plane and ease into the full collar. The published centerline, seat
  and deformation binding are unchanged. This removes one geometric cause of
  exposed cut ends; a tangent plane test does not prove arbitrary curved
  surface intersection clearance.
- Increase clear dielectric mucus coverage, vary the pooled film lobe, and
  leave relief below that film. Avoid a duplicate transparent body shell,
  which can create more intersections and transparency sorting artifacts.
- Reserve capacity for up to 12 draft or 16 detailed permanent liquid strands,
  with wider variation of lengths and more candidates on exposed sheet and
  arch surfaces. The existing overall network piece/triangle caps remain.
  Some additional branches can carry supported membrane webs. Generated
  counts depend on seating, validity and remaining allocation.
- Select live drip sites from the real low portions of sheets and supported
  spans, prioritize distributed surface sources, enlarge and accelerate
  droplets and embed their filament origins. No new emitters or per-blob
  or global effect allocations; the existing multimesh pools are retained.
- Validate every seated network tube ring against its support tangent plane,
  and update the bounded fringe-count assertion.

Still to verify: the exact Godot build, geometry and renderer fixtures,
close-up/animated renders across representative seeds (including seed 22),
and performance on the target GPU. The new geometry and shaders need visual
review before merge. More natural primary mass fusion, fully resolved module
intersections, and dense webbing matching the reference remain review goals.
