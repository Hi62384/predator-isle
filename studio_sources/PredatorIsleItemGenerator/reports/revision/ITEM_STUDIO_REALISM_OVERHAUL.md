# Item Studio realism overhaul — development checkpoint

## Implemented

- Shared in-game environment/sun/atmosphere controller and time-of-day preview.
- Canonical rendering seed at 100% quality; preserve selected seed for persistence and use a bounded structural variation pass at lower quality.
- Compact Parts and Design controls, automatic hidden rear-face state in the axe editor, and explicit independent decorative form presets for eligible static profiles.
- Material-aware geometry, raw branch handles with integrated local knots/branch scars and a separate end-grain surface, plus periodic circumference texture coordinates.
- Distinct geology materials from the embedded Environment Studio, including existing licensed Poly Haven CC0 Cliff Side and Rock Boulder Cracked textures; original composite weave and bark artwork; preserve metal base-normal information when applying workmanship.
- Smoothed exterior visual cord paths, shared rounded primitive geometry, material-family exterior contours, spatial oxide roughness/normal relief, and revised static compound-prop art. No real operating mechanisms are introduced.
- Native triplanar mapping with an explicit GLB UV fallback disclosure. Native scene exports retain the Godot projection.

## Verification and acceptance

The first CI pass on bf379bf passed the C# build, game sky, inventory/movement, terrain/cave, embedded scene smoke and three new focused realism checks. It found three cord sweep normal failures and a stale legacy seed fixture; the subsequent checkpoints repair the sweep path and exercise the supported public profile contract instead. Those changes require new test results.

The embedded-studio workflow now runs catalog default generation/contact checks, construction-quality seed parity across available public defaults, material coverage, decorative form, geometry and other regression checks, plus graphical capture using the real Godot Mono renderer. Native capture outputs a manifest and actual viewport PNGs, with unavailable profiles distinguished from failures. Capture is not human visual approval.

The local renderer was inaccessible while these changes were authored. Remaining limitations must not be misrepresented: full individual profile visual approval, new photographic asset acquisition beyond existing licensed sources, complete contact/collision auditing for every material/shape, and exact GLB triplanar baking require verification or further work. Fixed authored assets are preserved and missing exact models are not silently replaced. Decorative forms are scoped to supported static families; not every generator is reauthored. Keep the pull request unmerged until validation and visual review are satisfactory.
