# Blade profile exterior revision

Reviewed actual native screenshots `native_family_blades_page1.jpg` and `native_family_blades_page2.jpg`. They showed symmetric spear-like knife outlines, shared axe-style swollen grips, thin sword silhouettes and periodic metal-face shading bands.

Changes concern visual game assets only:
- Separate spine and edge contours for single-edge profiles; shorter practical knife proportions and broad rounded machete belly.
- Sustained sword width, clearer crossguards and distinct grip proportions.
- Profile-specific smooth handle sampling shared by fittings and wraps, rather than an axe haft shape.
- Smooth metal faces without sinusoidal depth corrugation.
- Thicker stone blade bodies with controlled flake-like facets, rather than metal forms recolored with stone texture.

Exterior-reference context: [Morakniv outdoor knife](https://www.morakniv.com/en-eu/products/companion-s), [Tramontina machete catalog](https://www.tramontina.co.za/wp-content/uploads/2025/02/2025-Tramontina-Catalogue.pdf), [Wallace Collection sword record](https://wallacelive.wallacecollection.org/eMP/eMuseumPlus?module=collection&objectId=60970&service=ExternalInterface). References inform broad silhouette and visual proportions only; no fabrication or functional mechanisms are modeled.

Technical gate: 245 profile/material/LOD/seed/extreme configurations including every exposed numeric bound and discrete option, 1,736 mesh/contact checks, zero failures. Shared shaft behavior with no blade hook is source-equivalent to the prior frozen gallery. This does not constitute native appearance approval; the revised models still require actual front, oblique, reverse and close-up review.

## Current renderer parity and constraints

The final four GLBs are generated through `GenerationBackend.generate`, including the same workmanship/metric-material postpass used by the public app. Ground-blade finish metadata is retained and asserted before export. Twelve unaltered studio PNGs are saved as `reports/revision/blade_realism_{knife,machete,longsword,stone_knife}_{front,oblique,reverse}.png`; the successful receipt is `blade_public_render_final_receipt.json`. Earlier helper-only renders were diagnostic and not final material parity evidence.

Curvature bounds now depend on the shortest supported profile length: practical knife up to 10%, machete 8%, straight daggers/swords 2%; deliberate curved sword up to 24%. This prevents an extremely short selected blade inheriting a large generic bend limit. Exact bounds are recorded in `reports/revision/blade_curvature_constraints.json`. No dimensions or ranges are manufacturing guidance; these are external game-art controls.

Remaining visual review: tip pinching and surface response across native viewing angles. No broad realism certification is claimed.
