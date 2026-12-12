# Archery family geometry — schema 3

## Implemented construction profiles

- Traditional bow: primitive self bow, longbow, flatbow, asymmetric, reflex, recurve.
- Traditional crossbow: primitive, historical, compact, heavy.
- Compound bow: compact, hunting, long.
- Compound crossbow: compact, hunting, heavy.
- Projectile: arrow, bolt.

These 18 original external game-art profiles have separate shape construction, components, materials and optional accessories. The two repeating crossbow profiles remain registered **unavailable**: no ordinary crossbow is silently substituted. Geometry availability is not native visual approval.

Bow section, tip sweep, shoulder taper, grip position and asymmetry shape the actual meshes. Bamboo adds culm-node construction; composite limbs have different sections. Leather seam geometry is not applied to rigid grips. Compound frames have open contoured risers and separate split limbs, with original fixed authored cam modules—not arbitrary resized traditional bows. Low/medium/high detail affects procedural sections; fixed authored module geometry is currently shared across detail levels.

## Built-in components versus attachments

Optional riser, backing, tip reinforcement and arrow rest are construction components. Crossbow foregrip, padding, lever reload exterior and crank reload exterior are also construction components. Lever and crank selections are mutually exclusive.

Removable modeled accessories:
- Bow sight, traditional-crossbow sight, bow stabilizer.
- Ordinary hollow quiver, kept on the opposite side from the feed module.
- Arrow-feed visual module: authored capacity presets 2 / 4 / 6.
- Bolt-feed visual module: authored capacity presets 2 / 6 / 12.

Feed modules expose capacity and a bounded vertical mounting offset. Actual module presets, visible projectile count and mounting support change accordingly. Unsupported sights/optics/lights/slings remain unavailable; they do not generate substitutes. Mass is derived from component volumes and material densities, not an editable weight slider.

## Authored module and animation scope

`assets/modules/archery` contains original fixed cam, release, feed-envelope and reload-exterior scenes. Reproducible authoring scripts are in `authoring/archery`.

Reload exterior modules contain an illustrative `visual_cycle` animation, separate pivots and named parts. This animation demonstrates external movement only. **No working mechanism, force calculation, projectile feeding, ballistics or coordinated firing/reload simulation is implemented or implied.** Cam/release/feed modules have no coordinated animation clips yet. Missing or unsupported module files cause generation to stop rather than replace the assembly.

## Technical evidence and remaining visual gate

- `archery_attachment_final_receipt.json`: 48 assembled accessory/extrema cases, 2,759 mesh audits, no finite/degenerate/normal/directed-edge/volume/contact failures.
- `projectile_final_receipt.json`: 6 projectile cases, 56 mesh audits, no failures.
- `archery_public_integration.json`: canonical registry, compiler, attachment parameter bounds and save/load integration (see current receipt for status).
- Actual GLB exports and unaltered studio renders are in `reports/revision/archery_exports` and matching `*_oblique.png` / `*_reverse.png` images.

These are technical checks, not a claim that every profile is realism-approved. Parent/native visual review remains a separate gate.

## Exterior visual references

Reference photographs are not redistributed as asset textures.
- [Metropolitan Museum, Crossbow](https://www.metmuseum.org/art/collection/search/23336): slender historical tiller silhouette.
- [Metropolitan Museum, Crossbow](https://www.metmuseum.org/art/collection/search/33738): historical exterior stock/limb layout.
- [Royal Collection, Bow (yumi)](https://www.rct.uk/collection/79906/bow-yumi): asymmetric bamboo bow silhouette and organic materials.
- [Hoyt compound-bow product photography](https://hoyt.com/compound-bows/carbon-rx-10/carbon-rx-10-ultra): general exterior material separation and open riser silhouette; original generic models do not reproduce a named product or mechanism.
