# Powered light / electronic device schema3 construction

Work in progress: exact public validation and native appearance review are separate.

These eleven profiles reuse original project exterior designs, rebuilt into actual
individually named mesh components under `assets/modules/devices/`. This does not
reuse the old empty part markers from the batched GLBs as pretend components.
The previous equipment and crystal asset packs are not overwritten.

Housing surfaces accept compatible engineered metal/polymer/composite materials.
These compatible fixed shell forms deliberately share geometry; the system does
not promise a different shape for every alloy. Optical surfaces, controls, rubber
seals, labels and screens retain their authored meanings. Crystal appearance is
configurable; no canonical powers or real electrical performance are invented.

Supported controls are complete assembly scale and visible emitter glow (lights).
Optional reflector/auxiliary emitter parts and attached antenna/head strap/rear
mounts are actual mesh assemblies. External battery/sensor attachments remain
unavailable until compatible authored modules are implemented. Arbitrary electrical
capacity, emitter count, beam performance and display resizing are not exposed as
inert sliders. Fixed engineered designs use seeds for finish/wear, not shape.

Authored module sources: `tools/build_authored_device_modules.py`, original
`tools/build_equipment_assets.py` / `tools/build_crystal_assets.py` read-only helpers.
Current role/component shader routing: `scripts/equipment/AuthoredDeviceProfiles.gd`.
