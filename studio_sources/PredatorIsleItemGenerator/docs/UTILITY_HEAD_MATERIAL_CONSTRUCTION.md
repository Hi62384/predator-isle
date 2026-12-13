# Utility working-head material construction

The current implementation distinguishes exterior construction families without simulating functional tool manufacturing:

- **Formed metal:** existing slender forged pick profile, waisted hammer, thin dished shovel and metal socket.
- **Ground rigid solid (stone/glass/ceramic):** thicker tapered pick arms, broad chamfered hammer mass, thicker shovel/hoe walls and a supported shank rather than a stone imitation of rolled sheet metal.
- **Carved organic solid:** substantial wood/bone working forms, tapered thick blade walls and carved support interfaces.
- **Molded solid:** similar structurally thick construction with smooth transitions rather than thin metal skins.

Materials in the same construction family may share geometry. Material compatibility and gameplay drawbacks still apply; rendering a stone shovel or soft-metal pick does not claim that it is an effective real tool. No fabrication specification is provided.

Node names remain stable for assembly/contact metadata and export. Some historical names (for example `RolledSocket`) identify a stable assembly node; its `construction` metadata describes a nonmetal support shank where applicable.

Review input: `tools/utility_material_review_cases.json` contains four actual-generator comparison pages (shovel, hoe, pickaxe and hammer; steel/stone/wood/polymer). No rendered appearance approval is implied by topology tests. Exact source remains subject to the owner's native multi-angle visual review.

Validation: `tests/UtilityHeadConstructionTest.gd` covers seven materials, two diameters and two LOD/seed settings for each of four utility families, checks closed directed edges, winding, finite geometry and real surface-contact samples, and verifies material-family geometry differs. `UtilityFamilyProfilesTest.gd` protects the existing profile/optional-component combinations.

## Metal pick exterior correction

After viewing the actual rejected native image `reports/revision/native_family_picks_page5.jpg`, the metal pick now has one continuous eye/cheek/arm envelope. The short profile's poll is part of that envelope, not a separate cube. Long and pick-chisel profiles have different chisel-end breadth and downward sweep; the double pick has two tapered points. Integrated working ends share the head material. Named optional controls still change the envelope deterministically.

Reference context: [Science Museum Group — Hardy's PickAxe Universal 2](https://collection.sciencemuseumgroup.org.uk/objects/co43583/hardys-pickaxe-universal-2), an iron/hickory mining tool. This is exterior game-art reference context, not a fabrication specification. No museum imagery is distributed with the project.

After inspecting `native_family_hammer_page6.jpg` and `native_family_hammer_page7.jpg`, the metal utility hammer and warhammer use a continuous asymmetric forged head. Their integral second face shares the head material. The mallet retains an independently selectable separate face cap. The mace has a narrower core and restrained rounded flange outlines. These are revised visual candidates; the earlier rejected images are evidence of the problem, not previews of these revised meshes.

## Digging-surface correction

The actual rejected digging close-up (`native_family_digging_page13.jpg`) revealed a pinched point: blade width narrowed without the dish cross-section flattening. Dish depth now fades with available blade width. Footrests use conforming turned shoulder strips with explicit shoulder-to-blade contact samples rather than independent cuboid bars. Utility component UVs are now metre-space with regenerated tangents; physical material tiling is calibrated by the shared material library. Dark macro-scale steel mottling is separately tracked as material calibration, not hidden by double-sided rendering or arbitrary geometry brightness.
