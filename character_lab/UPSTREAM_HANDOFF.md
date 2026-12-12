# Character Lab — Codex handoff (v0.81)

## Open/build
- Godot **4.6.3**, Compatibility renderer. Open `project.godot`; entry scene `main.tscn`, editor controller `scripts/studio.gd`.
- Windows executable is exported with an embedded pack. Run it directly; **do not use `--main-pack` against the exported EXE** (its template disallows path overrides).
- Source is based on exact published v0.80 / Source Library version86, not an older workspace snapshot. v0.81 changes only removal/disablement of scalp/facial-hair UI and construction, restoration of the missing Clothing sidebar entry, plus release documentation/version.

## Requested state
- No active scalp Hair or Facial Hair menus/default generated hair/beards. Their raw saved configuration and source remain for future development; do not wipe legacy fields on load/save.
- Preserve eyebrows, eyelashes and body hair. Some legacy hair material/quality values are shared defaults for these remaining groom parts.
- Existing Clothing: tops/pants/shoes/gloves;16 styles,8 fabrics; per-item Drawing/Image layers, image import and transforms, materials and fit controls. Garment artwork is separate from skin artwork.

## Relevant source
- `scripts/studio.gd`: categories, controls, shape preview, completion/transition queue, grooming requests.
- `scripts/grooming/`: legacy grooming construction and attachment code (retain for investigation; scalp/beard generation disabled).
- `scripts/clothing/`: wardrobe, fitting, geometry and compact display.
- `scripts/clothing/garment_paint_panel.gd`: garment artwork UI.
- `tools/` and `docs/recovery/`: scoped validation scripts and receipts. Historical receipts describe their exact source cohort, not universal acceptance.

## Known remaining issues — do not call these solved
- Broad body/outfit edits are not instant. Headless CPU timings are not native frame latency.
- Existing body/clothing pose contacts and some accessory fits remain open. v0.81 does not promote the unfinished Rings reconstruction or offline pose targets.
- Skin/body visual quality and all outfit combinations have not received universal native acceptance.
- Body-hair fine-sculpt following has limitations; this release preserves existing behavior.
- No experimental native C++, GPU deformation, draft body display, or garment-worker scheduler is enabled.
- The replacement hair foundation was **visually rejected** in the first Windows capture. A second corrected standalone fixture exists, but corrected appearance and realtime editing are unaccepted. It is deliberately NOT copied into this app.

## Separate preserved experiments (optional reference only)
- `HairRestartSourceDelta_Foundation.zip` in Space/Library: unintegrated replacement-hair source and evidence, version1; apply only to its specified v0.80 base in a separate project.
- `HairRestartNativeFixture.zip` version2: standalone diagnostic, not the app. No further capture is requested for this handoff.
- Do not merge those experiments merely because compilation or numerical tests passed.

## Acceptance boundaries
This release receives purpose-bound import, runtime-script compilation, disabled-hair/legacy-save and clothing-panel/artwork checks, plus export/package integrity. Exact receipts are in `docs/recovery/v081_*`. Native visual quality, complete style coverage and realtime performance are not inferred from those checks.
