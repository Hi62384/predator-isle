# v0.81 — clothing and Codex handoff

Scalp Hair and Facial Hair options and generation are disabled by request. Eyebrows, eyelashes and body hair remain. Existing saved hair settings are retained as data but do not generate scalp hair or beards; their implementation source is preserved for future Codex work.

## Clothing
The missing **Clothing** sidebar entry is restored. Open **Clothing** and select a top, pants, shoes or gloves. The existing wardrobe includes **16 styles and 8 fabrics**, with fit/material controls. Use **Draw / add images on this garment** for that item’s **Drawing** and **Image** layers. Import PNG/JPG/WebP, adjust the image, or draw on the garment. Existing saved garments and artwork are retained.

This is a narrow revision of accepted v0.80, not a new clothing engine or a claim that all fits/poses are perfect. Broad body edits can still be slow. See **CODEX_HANDOFF.md** for project entry points, checks and remaining limitations. The experimental replacement-hair prototype is not integrated into this app.

---
The following sections describe historical releases; prior scalp/facial-hair feature descriptions are not active in v0.81.

# v0.80 — current authoring and retained transitions

Validated scope: 149 bounded currentness/transition/groom-overlap gates, separate stale-rig component/pose-input proofs, and 153 runtime-script checks passed. Native appearance remains unverified.

This checkpoint is based on published v0.79, with three runtime files changed. It corrects completion of the latest requested body edit before tool/save/export transitions and refreshes gloves when the skeleton rest/bind state changes even if their local surface dirty set is empty.

Save/load/render/image-import, scene/GLB export, explicit category/tool changes and Clothing Artwork entry can retain a bounded pending intent while updates settle. A newer explicit action replaces the older pending action; Escape cancels it. Artwork and image imports retain their intended target identity. Export preparation checks for newer character changes and cancellation before writing. Failed finalization preserves current edits, reports that the pending action was not executed/written, and avoids repeatedly retrying the same failed revision automatically.

Undo/Redo, skin-layer/text/capture and reset/randomize actions are not all queued: busy operations safely refuse and require retry. Undo/Redo also cancel an older pending intent. Export computation and encoding can still block; this is not a general asynchronous export rewrite or an instant-editing claim.

Retains v0.79 grooming, fitted nose pads, clothing/artwork and exact CPU optimization work. No experimental native C++, GPU display backend, garment-worker scheduler or unaccepted ordinary-Rings reconstruction is included. Broad editing latency, existing posed body/cloth intersections and accessory-fitting limitations remain open. Windows native acceleration and native graphical appearance remain unverified; the Compatibility renderer and portable CPU path are unchanged.

# v0.79 — current grooming and attachment repairs

Retains v0.78 wardrobe/artwork, anatomy, compact-preview and fitting work. This checkpoint adds fitted glasses/sunglasses/monocle nose pads and connected stems, exact no-fine dense-update and glove-corridor memo optimizations, and grooming cache currentness: only the live tier is deformed during a shape edit; discarded cached tiers rebuild from current shape when selected. Identical lash/scalp roots share exact initial binding work. Procedural body-hair fibers now carry their existing surface-root metadata into live shape updates, including incremental replacements. Nonmaterial grooming edits queued during a body-shape solve rebuild the latest requested geometry once, rather than leaving stale visible hair.

Scoped functional checks cover current-shape grooming and the tested fine-scalp attachment path, undo/load/cancellation/export, independent material/partial updates, actual pad/eye/skin contact fixtures, and unchanged garment/sculpt authoring data. Deferred tier reconstruction may cost time at a later quality switch; these repairs do not establish instant editing. Broad outfit changes, existing posed body/cloth intersections, and some ring/neck/accessory fit cases remain open. Fine-sculpt following for procedural body hair remains unsupported by this patch. Native graphical appearance and universal combinations remain unverified.

Experimental native C++ and GPU preview work is NOT enabled or included as a runtime dependency. Windows native acceleration is unvalidated; Compatibility rendering remains unchanged. Existing exact CPU authoring/export paths are retained.

# Historical v0.70 — independent Nose Tip Height

See IMPLEMENTATION_V070.md in docs. Prior release headings below are historical. Native visual/interaction acceptance remains pending.

# Historical v0.69 — textured curly and gathered hairstyle volumes

See [implementation notes](docs/IMPLEMENTATION_V069.md) (or IMPLEMENTATION_V069.md within docs). All preceding release sections below are historical scope records, not current completion claims. Native appearance and complete reference coverage remain unaccepted.

# Historical v0.68 — preset hair; hair sculpt removed

See docs/IMPLEMENTATION_V068.md for actual changes and remaining limitations.

# Historical v0.67 — local sculpt attachment updates

See docs/IMPLEMENTATION_V067.md for the consolidated overnight implementation and remaining runtime/visual acceptance gaps.

# Historical v0.66 — authored anatomy and paired beard materials

See docs/IMPLEMENTATION_V066.md. Source authoring and compilation do not establish native visual acceptance.

# Historical v0.65 — accessory reference constructions

See docs/IMPLEMENTATION_V065.md and ACCESSORY_REFERENCE_COVERAGE.md. Functional accessory evidence is not native visual acceptance.

# Historical v0.64 — head contours and rooted hair construction

See docs/IMPLEMENTATION_V064.md and the head/scalp/facial-hair coverage matrices. Compiled/exported is not native visual acceptance.

# Historical v0.63 — eye types and deliberate solid emissive eyes

See docs/IMPLEMENTATION_V063.md and EYE_REFERENCE_COVERAGE.md. Compiled/exported functionality is not native visual acceptance.

# Historical v0.62 — facial detail and mouth-profile controls

See docs/IMPLEMENTATION_V062.md and the two reference coverage documents. Implemented source coverage is not native visual acceptance.

# Historical v0.61 — regional quality and editing-data corrections

See docs/IMPLEMENTATION_V061.md for source-grounded fixes and honest validation limits. Native visual/performance acceptance remains open.

# Historical v0.60 — accessory construction and workflows

See docs/IMPLEMENTATION_V060.md for actual implemented modules, scoped accessory checks and remaining limitations. Native visual/performance acceptance and full character realism remain open.

# Historical v0.59 — accessory authoring workflows

See [implementation notes](docs/IMPLEMENTATION_V059.md) for custom outlines, engraving, keeper loops, independent randomization and scoped checks. Full brief completion, native appearance and character performance acceptance remain open.

# Historical v0.58 — eyewear construction and shell LODs

See [implementation notes](docs/IMPLEMENTATION_V058.md) for exact scope, accessory-only evidence and remaining gaps. Native appearance, animation and real-time performance acceptance remain open.

# Historical v0.57 — fitted accessory details

See [implementation notes](docs/IMPLEMENTATION_V057.md) for implemented scope, new accessory-only checks and remaining limitations. 27 constructor families do not mean full brief completion or realistic-character acceptance. Older headings are historical.

# Historical v0.52: body and leg accessory paths

See [implementation notes](docs/IMPLEMENTATION_V052.md) for actual scope, accessory-only evidence and limitations. 25 implemented families do not mean full brief completion or realistic-character acceptance. Older headings below are historical.

# Historical v0.51: fitted neckwear and hand chains

See [implementation notes](docs/IMPLEMENTATION_V051.md) for actual current scope and limitations. There are 23 implemented accessory families; full brief and realistic-character acceptance remain incomplete. Older version headings below are retained historical notes, not claims about the current release.

## Historical: v0.39 accessory families
See [implementation notes](docs/IMPLEMENTATION_V039.md) for actual scope and remaining limitations.

# Historical revision: v0.38 — procedural accessory core checkpoint

See `docs/IMPLEMENTATION_V038.md` for implemented families, accessory-only headless checks and substantial remaining scope. Not a full realism or full accessory-overhaul acceptance. Earlier entries below are historical.

# Historical revision: v0.36 — eye shape controls

Adds distinct lid crease/hood/inner fold, upper/lower contour and orbital depth, plus editable illustrated starting recipes. Includes v0.35 regional performance changes. See IMPLEMENTATION_V036.md in docs. Build gates only; runtime and visual quality unverified. Earlier entries are historical.

# Historical revision: v0.35 — regional dependency caches

Retained release geometry plus cached unchanged body fields, local face support and background fitted attachment expressions. See IMPLEMENTATION_V035.md in docs. Explicit compile/export only; runtime performance and realism unverified. Earlier entries are historical.

# Historical revision: v0.34 — retained shape release

The slider-release full rebuild is replaced with background expression preparation while current full-resolution geometry and attachments remain displayed. Local attachment vertex/normal uploads and adjacent eye-angle controls included. See IMPLEMENTATION_V034.md in docs. Explicit compilation/export only; latency and runtime behavior unverified. Earlier entries are historical.

# Historical revision: v0.33 — authored chest and prosthetic designs

See `docs/IMPLEMENTATION_V033.md` (or `IMPLEMENTATION_V033.md` from this folder). Five fitted prosthetic designs; actual authored breast size/firmness grid. Includes v0.32 sparse regional preview and anatomy/eye/lash repairs. Explicit compilation/export only, runtime and realism unverified. Earlier entries below are historical.

# Historical revision: v0.31 — middle-button pan and export fidelity

Right-drag orbit; Shift+right or middle-drag pan. Includes pending absolute roughness/outward-normal export work. See `docs/IMPLEMENTATION_V031.md`. Explicit compilation/export only; current graphics unavailable, runtime untested. Earlier entries are historical.

# v0.30 — navigation-only hotfix

Based on the saved v0.29 release. The only runtime code change is navigation routing and its visible hints in scripts/studio.gd. Pending export-material changes are NOT included.

- Right-button drag orbits the character/focus, not camera turn/look.
- Hold Shift during right drag to pan.
- Hold the middle button during right drag to pan. Middle is a modifier, not a competing gesture owner.
- Modifiers are evaluated on every mouse movement, so they can change during a drag. Releasing middle or Shift returns the same right drag to orbit; releasing right ends navigation. Middle alone does not initiate navigation.
- Left remains the active viewport tool. Starting right navigation releases an active tool through its ordinary commit path; left cannot start a stroke during navigation.
- All current visible navigation hints use this mapping. Wheel zoom remains.

Explicit GDScript compilation and Windows export only; no runtime tests or benchmark. Current cloud graphics are unavailable because socket creation is restricted and the elevated environment launch fails. No claim of runtime verification. Earlier visual/realism limitations remain unchanged.

---

# Historical revision: v0.29 — skin normal strength and paint continuity

See `docs/IMPLEMENTATION_V029.md`. Source-grounded skin-normal hemisphere, centered mirror fallback and curved-scar phase corrections. Explicit compilation/export only; current composed graphics unavailable and runtime behavior untested. Earlier entries are historical.

# Historical revision: v0.28 — gesture and expression reference repair

See `docs/IMPLEMENTATION_V028.md`. Initiating-button capture, focus/lost-release cleanup, disconnected stroke handling, and contact-independent expression derivatives. Explicit compilation/export only; runtime untested. Earlier entries are historical.

# v0.27.2 — expression frame arithmetic repair

Includes all v0.27.1 parse fixes. Additionally replaces unsupported Basis + Basis operations with explicit column-wise Vector3 addition in expression transport covariance construction. The attempted source-mesh authoring export exposed this dynamic runtime type error after parsing succeeded. v0.27.1 was superseded before delivery. The operation was introduced with expression transport in v0.20; static compilation alone cannot establish dynamic operator validity.

Explicit check-only compilation covers all 66 scripts. Windows export only, no runtime acceptance or test suites. Source authoring is not application validation. Existing artistic and realtime limitations remain open.

---

# v0.27.1 — blocking script compilation repair

Fixes three dynamically loaded script parse errors: animation time explicitly typed as float; beard helper indentation normalized to tabs; option schematic region dictionary declared locally.

Historical build-process defect: editor import and Windows export did not compile every dynamically loaded runtime script. Prior statements of full compilation based on those logs were incorrect. Source snapshots contain the grooming error from v0.14, UI error from v0.16, animation error from v0.23, through v0.27. Those releases are superseded. This is source-history evidence, not runtime testing.

`tools/compile_scripts.py` now explicitly invokes Godot --check-only for every script under scripts/ and fails on any compiler error. Run this before every export. Compiler results are included in docs/SCRIPT_COMPILATION.json. No runtime verification, native Windows execution, benchmark or visual acceptance was performed. Existing appearance, performance and reference-match limitations remain open. All v0.27 authored surface changes are retained. Unfinished source-mesh authoring tools under authoring/ are excluded from runtime imports and are not a finished smile correction.

---

# Historical revision: v0.27 — authored surface refinement

See `docs/IMPLEMENTATION_V027.md`. Licensed palm/knuckle contours, oral response maps, actual Nose Height range, and shared rooted-expression preparation. Compile/export only; runtime untested. Overall realism/reference and performance limitations remain open. Earlier entries are historical.

# Historical revision: v0.26 — expression surface integration

See `docs/IMPLEMENTATION_V026.md`. Actual local body expression normals, complete affecting-action rooted attachments, fine-sculpt attachment motion/normal transport, and explicit eye material routing that preserves tear film. Compile/export only; runtime untested. Existing expression artistry, collisions, production realism/reference likeness and universal realtime remain unfinished. Earlier entries are historical.

# v0.25 — local scalp/facial grooming interaction

See `docs/IMPLEMENTATION_V025.md` for this compiled/exported, runtime-untested increment and its limits. Earlier release notes below are historical.

# v0.24 — consistent proportions, editing and body LOD

See `docs/IMPLEMENTATION_V024.md` for this compiled/exported, runtime-untested increment and its limits. Earlier release notes below are historical.

# v0.23 — facial aging and sculpt-expression continuity

See `docs/IMPLEMENTATION_V023.md` for this compiled/exported, runtime-untested increment and its limits. Earlier release notes below are historical.

# Predator Isle Character Lab

Standalone Godot character editor. Current packaged revision: **v0.21**. This is an implementation milestone, not a completed photorealistic generator.

## Run or edit
- Windows: extract `Predator_Isle_Character_Lab_Windows.zip`, then run `PredatorIsleCharacterLab.exe`. The executable is unsigned. Windows-native execution has not been performed here.
- Source: extract `Predator_Isle_Character_Lab_Source.zip` and import `CharacterCreatorRebuild/project.godot` in Godot 4.6.x. No .NET runtime is required. Install Godot Windows export templates to rebuild the EXE.
- Choose Male, Female or Custom at the top. Template selection is a starting anatomy, not a restriction on later edits. Underwear remains fitted; female templates also include a bra. No outer clothing is included.

## Navigate
- **Right-drag:** turn the camera in place.
- **Shift + right-drag or middle-drag:** orbit the focus point.
- **Alt + right/middle-drag:** pan.
- **Wheel:** zoom. Frame/View and Reset view are in the viewport toolbar.
- **Left mouse:** active viewport tool. UI controls consume their own gestures.

## Shape
Height uses measured meters; breadth uses centimeters. Normal limits and optional expanded limits are distinct. Head/face controls are regional and bilateral. Arms/legs have Both/Left/Right targeting; local tissue controls distinguish soft volume from muscle definition. Chest, Back, Torso and Hips are separate sections. Old profile shapes in existing JSON remain underneath the new controls; use the region reset if you want to remove them.

## Sculpt, paint and hair
- Sculpt: select a layer, choose Outward or Inward (Ctrl temporarily reverses), set radius/strength and drag. Mirror applies across the character centerline. Smooth and Erase operate on the active layer. Dense detail and coarse shape edits are retained separately.
- Paint has **Scar, Drawing and Image** layers. Image uses an attached RGBA file with hover placement and size/X/Y/rotation controls. Mirror applies to strokes or images. Scar color is restricted to reddish tones; relief is material-based, not physical wound geometry.
- Hair uses editable authored preset-mesh layers. Length, volume, sweep, curl, part, hairline and thinning shape each layer. Hair Edit supports scalp layers and facial regions, including local Expand/Contract/Move/Smooth/Thin/Fill. These controls do not imply support for every hairstyle.
- Body hair is grouped into Chest, Abdomen, Back, Arms and Legs, with regional fade profiles.
- Accessories include fitted eyewear, earrings, necklaces, wrist/finger jewelry, facial piercings and hair accessories. Extreme geometry can still intersect.

## Optional lower-leg prosthesis
In **Legs**, choose None, Left, Right or Both under Lower-leg replacement. Socket and pylon colors are independent. None is the default; ordinary randomization does not enable it. Reference study A10 enables the right replacement. Original underlying leg shapes/sculpt/paint are retained when switching back to None. The replacement is not a sculptable biological surface.

## Save and export
Save character JSON to retain editing parameters and layers. Export Godot scene or GLB for the current rigged character; these are not substitutes for the editable appearance JSON and source. Save Render PNG captures the actual app view. Save/export can wait for queued refinement and material baking.

## Current limits
New v0.10–v0.22 changes were compiled/exported without runtime verification, following the requested implementation-first workflow. There is no new benchmark, native Windows test or visual acceptance claim. Body/face reference matching, natural expressions, realistic skin/hair art, extreme anatomy/skinning and universal real-time responsiveness remain unfinished. An optional lower-leg prosthesis is now implemented, but its runtime fit/animation and reference likeness are unverified. No multiplayer transport or main-game integration is included.

See `docs/IMPLEMENTATION_V022.md` and `docs/IMPLEMENTATION_V021.md` and `docs/IMPLEMENTATION_V020.md` and `docs/IMPLEMENTATION_V019.md` and `docs/IMPLEMENTATION_V018.md` and `docs/IMPLEMENTATION_V017.md` and `docs/IMPLEMENTATION_V016.md` and `docs/FEATURE_STATUS.md` for exact scope. `docs/RELEASE_HISTORY.md` retains historical implementation/validation notes; they do not validate later revisions. Asset licenses and provenance are included beside assets. Previous releases remain in Library version history.

## v0.16 changes
Distinct face width/height/profile controls, Face→Eyebrows and Eye Texture, grouped property panels and schematic option pictures, curved tapered lash profiles, hover/layer lifecycle recovery, triangle-owned paint rasterization, shared layer material channels, fibrous/suture scar relief, and R/S/X/Y image placement. See implementation notes for exact untested scope and remaining limitations.

## v0.17 changes
- Source-derived eye micro-normal and separate iris/sclera roughness; continuous color masks and pupil/iris sampling, with portable export maps.
- Orientation-aware candidate bounds for rotated image/square painting and oblique skin.
- Live numeric image-transform synchronization, real paint/image layer thumbnails and explicitly schematic reference previews.
- Grouped property search and scalp/body/facial-hair panels.

These are compiled implementation changes, not runtime-verified visual or performance guarantees.

## v0.18 changes
- Long-hair diffuse de-lighting and source-derived roughness; restored useful roughness range with no added hair triangles.
- Licensed authored arm contours follow the existing regional muscle amount and side targeting, with no contribution at soft=0.
- One Nostril definition control for authored cavity/rim detail, separate from nose width/size. Earlier saved files retain zero contribution until edited.
- CC0 source targets, maps and derivation provenance included.

These remain implementation changes, not visually accepted realism or verified extreme-shape corrections.

## v0.20 changes
Existing facial actions now use bounded local deformation frames from the customized rest surface, instead of only a few fixed axis multipliers. Existing expression controls and shapes are retained; this is not a new artistic smile sculpt or guaranteed lip-contact solver. Facial hair adds source-aligned fiber response maps, smooth skin-following undercoat normals and a material-only Beard Roughness property. Prosthesis exclusions use a deterministic mask for the actual authored body topology. Compile/export only; runtime behavior remains unverified.

## v0.21 limb correction
Corrected a raw-GLB versus imported-vertex-order mismatch in the limb-envelope compiler. The intended continuous mass/soft-muscle isolation now covers the actual arm and leg source vertices instead of a few incorrectly mapped vertices. Existing slider values are retained but their resulting limb shapes can change. The authored arm detail subset is regenerated against the corrected support. No runtime or visual verification was performed.

## v0.22 anatomy and surface details
Modern muscle controls use smooth anatomical support weights instead of treating every sparse boundary vertex as full muscle. Existing authored anatomy now transitions between regions through weighted support. Eyes gain small, fitted wet lid margins; ears gain restrained authored cartilage/canal details. No new controls. These changes retain rig/shape/edit/export paths but are compiled/exported without runtime or visual verification.
