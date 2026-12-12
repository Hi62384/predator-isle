# 0.9.7 visual repair checkpoint

This revision addresses the reported oak spikes, sparse supporting wood, shared shadow banding, prickly-pear form, and artificial-looking rocks/ore. The curated catalog and overall triangle budgets are unchanged.

## Changes
- Oak trunks and limbs retain supporting volume into the crown, with gradual taper and short rounded twig tips. Some foliage geometry was reassigned to the wood rather than raising the total budget.
- Hollow oak openings are recessed rounded cavities with coherent rim/inner-wall geometry, including young-tree spacing corrections.
- Prickly pear uses fuller rounded pads, narrower living necks, smaller upper growth and dedicated epidermis/roughness/normal maps. Columnar and barrel cactus output is intentionally unchanged.
- Rocks have coherent non-coplanar relief, less manufactured silhouettes, and restrained photographic CC0 PBR surfaces. Metallic ore follows embedded seams/crusts rather than oversized attached prisms. Mineral identity and default budgets remain tested constraints. A final sulfur-cluster winding regression was traced to a skinny bent basalt host face; basalt is now excluded from that edge-bending path, with expanded shared-host regression coverage.
- Preview directional-light bias reduces common self-shadow bands; preview lighting is not exported into generated props.

## Review and evidence
The coordinating assistant reviewed actual native Godot screenshots of the repaired families. This establishes bounded visual improvement, not perfect realism or final user approval. Exact validation coverage, source hashes, native evidence hashes and shipped EXE parity are recorded in `reports/repair097_acceptance.json` and `docs/CHECKPOINT_STATUS.json` when final packaging completes. Historical 0.9.6 receipts remain historical; they are not relabelled as current tests.

## Remaining limits
- Old hollow oak seed6 at High has14 fine terminal-twig contacts in its structural diagnostic; this is not a zero-contact guarantee. Reviewed cavity and large-limb geometry passed their checks.
- Species and geology variations share procedural families; not every seed/preset has been individually art-reviewed.
- Native Windows launch remains unverified until run on Windows. Cloud generation timings exclude claims about an average computer, GPU frame rate, startup and export latency.
- Existing Predator Isle game source integration has not been performed.

## Materials and source
Photographic geology maps are from Poly Haven under CC0-1.0. Exact source URLs, authors, transformations and SHA256 hashes are in `assets/geology_surfaces/PROVENANCE.json`; the original1K JPG inputs and preparation script are included in the editable project. Standalone notices repeat this provenance. Runtime material maps are included, not downloaded on launch. Optional older high-resolution botanical authoring masters remain a separate existing artifact and are not needed to run or export.
