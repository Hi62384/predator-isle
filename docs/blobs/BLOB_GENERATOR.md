# Predator Isle organism foundry

The Blob 232 generator is integrated into the game through `scripts/blobs/blob_workshop.gd` in `main.tscn`. Original assets and notices remain under `alien_foundry/`. Generated creatures use a conditioned version of the imported implicit extractor, procedural anatomy and new deformation bindings. They do not replay the archive's bundled mesh.

## Current blob appearance

Automatic DNA version 5 builds grounded, irregular biological masses with sparse
embedded faces, distributed porous regions, spanning perforated membranes,
connected cords and localized wet film. Explicit facial, limb and body-profile
controls remain available. See [CONNECTED_TISSUE_OVERHAUL.md](CONNECTED_TISSUE_OVERHAUL.md)
for the current construction rules, budgets and validation scope. The appearance
checkpoint sections below record earlier revisions; their former default anatomy
and effect limits are historical.

## Running the game and workshop

Run the project, aim at terrain and press **B** to generate a creature. **Shift+B** advances the seed, **M** selects another suitable gait, **X** removes the creature and **Escape** cancels generation. Generation runs on a cancellable worker; render resources are created on the main thread. Version 4 caches include source fingerprints.

Open **blob_lab.tscn** and run the current scene to inspect creatures. The right panel controls seed, anatomy, quality and generation stage; generation settings apply when growing another creature. The left panel controls lighting, movement, diagnostics and playback. Creatures now actually travel across the reference grid, and the camera follows them.

Right-drag orbits, middle-drag pans, the wheel zooms, **F** frames, **R** resets, and **1–6** select orthogonal views. Feature focus follows the selected biological structure. Lighting presets include Studio, Daylight, Overcast, Low sun, Dark/rim and Clay, with manual lighting and exposure controls.

Pause, single-step, playback rate, signed speed, replay scrubbing and exact rest geometry are available. Scrubbing resets and replays the solver, yielding periodically so the interface stays responsive. Rest geometry bypasses deformation. Strain colors, contact targets, chain joints, body support points, feature selection and separate idle/gait controls help diagnose problems. The interface reports gait substitutions.

## Current architecture

The staged pipeline preserves biological metadata and adds features before final binding. Large sacs, embedded faces, porous mantles, vessels and folds are composed into the body field. Flexible limbs, tendrils, small supported webs and hollow sensory terminals receive shared curve frames. Roots are projected onto the final body and buried into their sockets. Branches, feet and terminals follow their actual parent curves.

The main body uses one smooth Cartesian deformation field shared by every tissue. Elliptic circulation, monotone muscle chambers and gravity response replace the old angle-chart/independent-patch system. Non-pulsing body motion approximately conserves volume locally; intentional sac inflation adds volume. Full circulation is allowed only for compact anatomy that passes the safety gate. Other creatures use compatible limb, vine or contraction modes.

Active limbs use persistent world-space grips, constrained curves and release/recover/reach/plant/pull phases. Planted appendages drive translation. Candidate curve poses are checked against their actual generated triangles; unsafe poses blend toward a valid pose or release the grip. A stalled gait can fall back to body contraction. Secondary appendages are explicitly identified and do not count as traction limbs.

Opaque tissue uses rest-space pigmentation and tissue-specific roughness. Membranes use closed double layers between coupled supports, including translucent perforated veils across body regions. Full cloth simulation and universal welded appendage junctions are not implemented.

## Results and evidence

The current appearance fixture writes to **data/blob-visual-validation/**. Read
**[CONNECTED_TISSUE_OVERHAUL.md](CONNECTED_TISSUE_OVERHAUL.md)** for the latest
overhaul. **[BLOB_V4_REPORT.md](BLOB_V4_REPORT.md)** records the earlier deformation
repair, reproduction commands and limitations. Earlier version 3 reports are
historical; their count/joint/total-volume checks did not establish local mesh safety.

## Blob appearance revision

The C# workshop and runtime use six seed-dependent geometric tissue profiles (soft lobes, nodules, pores, fibers, folds and crumpled tissue) plus per-region shape and pigment variation. The lab's Skin geometry selector can override the DNA choice. Faces are continuous implicit relief with distinct sockets, eyes, noses, lips and jaw profiles. Shared-edge local subdivision targets landmarks on the face first, then other high-detail regions. The extra triangle budget is capped at 14,000 (draft/detailed) or 18,000 (high), with a proportional budget for smaller meshes. Every refined mesh is checked for finite geometry, closed edge incidence and consistent winding before publication; invalid refinement falls back to the conditioned base mesh. The longest body-grid axis uses 40/60/84 cells (draft/detailed/high), down from 40/72/108; the face receives local refinement instead of raising global resolution. The lab reports triangle count and elapsed time, automatically faces the primary facial region, and can still show all orthogonal views. The worker caches typed primitive data and the body binding pass resolves feature ancestry once. These are implementation bounds, not measured visual or performance acceptance.

Focused validation: run `res://tools/csharp/blob_visual_checks.tscn -- geometry-only` headlessly with Godot .NET, or launch the same fixture with a renderer and `-- render-only` to capture fresh blob and facial close-ups in `data/blob-visual-validation/`. The CI workflow runs both modes with strict engine error checks.

## Amalgamation appearance checkpoint

Default DNA now mixes malformed faces and mismatched appendages across more profiles, while explicit zero controls and the compact roller safety case remain supported. The shader uses anatomical tissue IDs, including distinct eye and mouth masks, with charcoal/violet pigments, regional roughness, directional fibers, wrinkles, veins and wetness. Local geometry refinement prioritizes faces, cavities and attachment regions; limb/digit cross sections are selectively denser. The render fixture captures default seeds 22–32 in addition to the isolated fixtures. These are proposed implementation changes; visual parity, cold generation speed and runtime FPS require actual test evidence. This checkpoint does not implement new jaw/eye rigs, particles, sound or new LOD tiers.

### Surface organs and living effects checkpoint

Faces now author separate closed eye lenses and irregular tooth fragments with visibility/seat checks against the final mesh. The eye shader uses per-organ coordinates and deterministic playback time for independently phased gaze and a material-based blink (not a jointed eyelid or jaw rig). Biological emitters choose actual mouth/cavity vertices, use GPU particles on Forward+/Mobile and small CPU emitters on Compatibility, and are limited to three per blob and 24 globally; saliva filaments stretch between selected surface anchors and periodically break. The lab adds a Biological effects toggle and distinguishes cache-load time from original build time. Detailed shader noise is reduced at distance. The rendered fixture saves a contact sheet for seeds 23–32 and an animated seed-26 frame. Audio, full fluid/contact effects, independently rigged jaws and certified geometry/animation LOD tiers remain open. All new changes still require CI, visual inspection and real hardware performance verification.

### Facial deformation and index LODs

Four local soft-tissue face rigs are authored from the biological face graph. Smooth jaw/lip and eyelid displacement is evaluated identically by the CPU body/contact oracle and GPU shader; the seated eye and tooth surfaces follow the same field. This is localized deformable anatomy, not a fully separated hinged jaw with an open interior. The generator retains a conforming coarse shell and builds further index-only LODs using independent link-condition edge collapses with material/rig constraints and orientation/closed-edge guards. All levels reuse the same vertex attributes. Generation statistics include the medium and far triangle totals. Distant facial motion fades out; contact physics is retained. Cold generation cost and animated LOD quality require test evidence.

### Contact feedback, biological sound and runtime budgets

Nearby creatures now get bounded contact feedback from planted locomotor chains or traveled body contacts. A 12-drop MultiMesh pool simulates small wet/dust droplets with a local contact plane and an actual terrain-height check at impact. Four reusable ground-film/ripple patches per creature fade over time. Water height comes from the same biome-dependent terrain sampler; disabled water produces no water splash. At most eight creatures own contact pools and eight own positional audio players. Five deterministic synthesized PCM clips (breathing, gurgle, wet footfall, drag and splash) are triggered from actual mouth/body/contact positions and seeded pitch variation. The lab includes a separate Biological audio toggle. Distant shader/face work and visual pose uploads are reduced without lowering contact physics frequency. These are approximate biological effects, not an interacting volumetric fluid simulation. Actual sound quality, rendered frames, cold/cache performance and hardware FPS still need verification.

### Visual and generation follow-up

Earlier rendered specimens still showed too many smooth isolated masses and repeated symmetrical face masks. This follow-up mixes hanging lobes, passive mismatched arms, palms and offset finger roots, reduces automatic pure rollers (explicit compatible rolling remains), adds distorted and occasionally incomplete secondary faces, stronger anatomical folds, directional limb material coordinates and less uniformly glossy neutral-violet skin. Studio captures retain the ground and frame projected bounds. Local field projection uses ordered spatial buckets; owner selection has a conservative distance bound with exhaustive-search parity tests. Cold and cached generation timings are measured independently. These changes require rendered and runtime validation before acceptance.

### Attachment and secondary motion integrity

Topology repair now preserves membrane parameters and signed thickness/sag metadata, and curve binding uses the original per-vertex parameter instead of compacted vertex IDs. Web supports get priority in the bounded chain allocation; a missing support falls back to body deformation instead of reading an invalid shader index. Unbound flexible facial drapes and roots receive a small phase-shifted secondary deformation with a stationary root, shared by the CPU oracle and GPU shaders. The secondary toggle and distance gain apply to this field. The regression fixture validates every appendage's bound buffers and tests independent secondary motion, root attachment and actual native mesh LOD registration.

### Continuous distorted faces and effects regression

Independent left/right face fields replace a sign-based centerline switch, including incomplete eyes and the matching animated eyelid displacement. Unbound flexible child structures inherit their parent field so palms, digits and branch roots stay together. The rendered fixture now drives the actual contact observer on a grounded lab actor and checks emitted droplets, ground residue, positional audio, resource release and a separately labeled synthetic water-plane splash. It does not establish open-world water physics or hardware FPS. CI preserves a running rendered evidence job when a follow-up checkpoint is published.

### Nonhuman mouth and tissue variation

Default non-mimic creatures mix the original facial masks with two independently seeded irregular maw types. These use deep implicit bowls, raised lobed rims, darker wet interiors, crooked tapered teeth and partly submerged secondary faces. The shared face animation field follows the wider aperture. Leathery regions receive localized larger geometry folds and creased skin shading; sac, skin, membrane and eye pigments stay within a more neutral charcoal/violet family. The default seed gallery tests both new shapes and avoids below-floor camera views. This is a procedural approximation of the target reference, not a claim of artist-quality parity.
