# Utility-family construction handoff (implementation in progress)

All entries compile to the existing private equipment backend, with explicit `cfg.profile_id` and optional construction booleans in `cfg.optional_components`. No public legacy entries are added.

| Public family | Backend | Explicit profile IDs | Distinct construction |
|---|---|---|---|
| Pickaxe | pickaxe | short_mining_pick, long_pickaxe, double_pick, pick_chisel | Compact single pick/poll; long forged pick with opposing working end; opposed tapered picks; pick plus broad flat chisel/adze |
| Hammer / Club | hammer_weapon | club, mallet, utility_hammer, warhammer, mace | Integral swollen club; broad wooden mallet block; planar forged two-face tool; face plus downward beak; axial crown with optional radial flanges |
| Digging Tool | shovel | digging_stick, hoe, shovel, scoop, spade | Integral tapered digging end; transverse blade; round-point dished blade; deep broad rounded scoop; flatter straight cutting edge |

Optional component IDs: `second_end`, `chisel_end`, `grip`, `second_face`, `flanges`, `counterweight`, `auxiliary_grip`, `footrest`, `reinforced_edge`. All optional components must be actual separately toggleable meshes or influence only their associated construction. Carry loop/holder/cover are attachments, not these construction decisions.

Parameters remain geometry-derived inputs. Pick uses `length`, `thickness`, `arm_span`, `arm_asymmetry`, `head_angle`, `point_profile`; hammer uses `length`, `thickness`, `head_size`, `face_width`, `head_depth`, `flange_count`; digging uses `length`, `thickness`, `head_size`, `blade_width`, `dish_depth`, `head_angle` and `grip_profile` where implemented. Unimplemented controls must not be exposed.

## Implemented checkpoint — 2026-10-28 17:35 UTC

All fourteen profiles above are implemented in `UtilityToolProfiles.gd` with the existing `ClubConstruction.gd` as the integral-club builder. `tools/utility_family_profiles.json` is the authoritative merge fragment: it contains the exact supported control sets and canonical material IDs. It intentionally omits inactive construction choices (for example a footrest on the hoe).

Validated: 84 multi-profile/seed/LOD/extreme cases plus 210 contract cases exercising every exposed parameter minimum/maximum and every optional mesh toggle. Both use clockwise face/normal checks, signed closed-solid volume, directed welded manifold edges and declared surface contacts. Digest tests include node transforms, so a real head-angle change is correctly recognized. Strict engine log checks pass. Receipts: `reports/utility_profiles_final_receipt.json`; hashes: `reports/utility_family_freeze_hashes.json`.

Geometry availability is not visual approval. Native enlarged multi-angle review of the revised shovel/sickle and the new profile collection remains pending. No photorealism claim or performance guarantee is made for the expanded collection.
