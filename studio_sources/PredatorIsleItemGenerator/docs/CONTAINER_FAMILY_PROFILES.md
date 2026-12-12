# Container family construction

These are original visual game assets, not certified fluid-tight, food-safe or load-bearing equipment.

## Implemented profiles
- Storage: woven basket, paneled open box, slatted crate, arched-lid chest, coopered/formed barrel, rounded equipment case.
- Water: sewn flexible waterskin, bottle, flattened canteen, narrow flask, handled jug, large carrier.
- Cooking: open bowl, two-handled pot, shallow handled pan, spouted kettle, large cooking vessel.

Each uses a real hollow/open interior or separately closed panel construction. Lids, handles and applicable secondary construction are optional components, not removable accessory aliases. Materials remain component-specific; continuous spouts/secondary handles inherit their parent construction material rather than expose inert independent selectors. Water closures are separate meshes; no thread mechanism or fluid simulation is implemented.

Wood storage uses actual boards or curved staves. Manufactured rigid bodies use formed shells. A waterskin is a flattened, sewn bladder with bound seams rather than a bottle recolor. The woven basket and barrel bands reuse repaired original project algorithms with metric UV conversion. Material appearance is processed through the application's shared material/wear stage. Original photographic surface bytes and provenance remain unchanged.

Capacity is derived from interior geometry/dimensions, not an editable stat slider. It is a simplified gameplay estimate. Mesh origins/hierarchy are static; no lid animation clips or skinning are claimed.

## Honest limits
The removable lock, filter, drinking cup, carrying case and similar accessories are registered unavailable until separately authored. Additional optional insulation/protective-casing modules are not exposed as working controls. Nonstandard materials may be rendered for experimentation but are not a viability or safety certification. Material-family exterior refinement and native visual review remain required; topology tests alone are not artistic acceptance.

## Verification
`ContainerFamilyProfilesTest.gd` checks every profile with default/min/max parameter combinations and alternate material/LOD configurations. It checks directed manifold edge pairs, finite/negative signed volume, CW normal agreement, degeneracy, triangle budget and explicit component endpoint-to-mesh contacts. `ContainerFamilyVisualExport.gd` exports actual generated models through the shared material postpass; `render_container_profiles.py` renders those GLBs, not concept images.

The fragment's `visually_verified` flags remain false. Follow the latest dated receipt rather than older failed/cancelled runs.

## Current actual-render inspection
All 17 default exported models were inspected as actual 800 px GLB renders on 2026-10-28. Dense flattened basket weave, separate crate boards, bulged barrel staves, continuous vessel walls and connected carrying handles are visible. The pan grip was subsequently refined from a rectangular blank to an oval tapered handle. This is an implementation inspection, not native artistic approval. Surfaces remain clean/simple; no photorealism certification is made.

The render export uses the profile builder and the actual shared MaterialLibrary workmanship postpass. Public ItemGenerator parity subsequently passed after the lead merged the fragment. No fallback models are used by this helper.

Current builder matrix: 102 configurations / 1,670 mesh audits / zero failures in `container_review_v4_receipt.json` (exit 0). Separate additional passes:495 component-material configurations /8,997 mesh audits; canonical public schema-3 validation of every exposed material choice plus34 generated default/equipped cases. `container_material_options_receipt.json` and `container_public_v2_receipt.json` both exited0. All17 current GLBs/renders now come from the public ItemGenerator pipeline; manifest records their hashes. All17 rendered defaults were visually inspected after this export. Native artistic review remains pending.
