# Item Studio 0.3 — release verification and limits

This source implements `BRIEF_OVERHAUL.md` using one schema-3 public catalog: **32 equipment families and 48 firearm definitions**. The interim 154-item organization is superseded; useful repaired legacy builders remain private implementation details.

## Implemented and technically exercised
- 220 family/profile combinations: 206 generate or load; 14 exact firearm models are unavailable, without substitutes. All 172 equipment profiles have implementations, including repeating/compound archery visual assemblies.
- Separate Components, Design, Attachments, Materials and read-only Stats controls; profile-specific parameters and compatibility constraints.
- Material-dependent construction, deterministic seeds, independent material aging and workmanship, bounded caches and instance isolation.
- Complete static armor sets, inspection poses, component views and mannequin controls. This is not a production skin rig or animation package.
- Canonical save/load, legacy migration, public GLB/OBJ export, logical moving-part pivots and building collision/snap metadata. Current schema rejects malformed containers/types, nonfinite values and unknown historical revisions.
- Native UI save/load/export and selected runtime visuals have been inspected. Technical results and scoped artistic reviews are separate evidence.

## Explicitly missing exact firearm assets
Barrett M82; AA-12; SPAS-12; Saiga-12; FN P90; HK MP7; KRISS Vector; FN SCAR-H; HK416; M249 SAW; M60; M1 Garand; Steyr AUG; KS-23.

Their definitions are registered, but generation/export reports unavailable. No generic gun is relabeled as one of these models.

## Current release gates
All 34 existing firearm assets have now been promoted into Item Studio from exact-hash candidates after scoped native default-view reviews. The last five sling-support corrections and log end-grain UV correction also passed their targeted native review. `reports/revision/firearm_promotion_receipt.json` records the promoted bytes; the separate original firearm pack was not changed. Uzi and MAC-10 retain their original geometry with material/culling refinements rather than being claimed as complete remodellings.

These reviews cover the inspected defaults, angles and corrections, not every parameter combination, exact replica fidelity or photorealistic certification. Corrected equipment profiles retain similarly scoped evidence. The final promoted runtime passed all 20 technical gates on generator/source hash (before packaging-only export filters) `231cb550c3f82940f6e10effda3762053793f7470bc6fb7b89c729c960e34d9b`. The full 220-profile source baseline and isolated extracted Windows PCK produce matching catalog geometry records. Windows export completed successfully; 3,322 packed entries were checked, including raw/imported payload hashes and semantic import-remap targets. Native UI controls, missing-model handling, save/load (including export-sidecar reload), GLB export and station component boundaries were exercised.

Current evidence is included under `reports/revision/final_schema3_suite`, `final_source_baseline` and `clean_export_bundle`. The downloadable ZIP has its own complete file manifest; its final clean-extraction/import/catalog receipt is maintained outside that archive to avoid circular self-hashing. Artifact hashes and that external receipt must be verified before delivery. No Windows-native execution claim is made.

## Limits
- Original game-art approximations, not scanned assets or certified exact replicas. Some fixed iron-sight adaptations differ from common issued optical configurations.
- Firearms, archery, traps and fictional devices are nonfunctional visual game props; no real fabrication or protection claims.
- Fixed manufactured meshes do not have dedicated reduced LOD models. Sequential cloud timings do not guarantee sub-second generation on every average computer; retaining the whole catalog at once is unsupported.
- Some cloth/fleece surfaces are clean simplified game assets. The photographic fur lining is short curled fleece, not a long-haired animal-pelt scan.
- No firearm animation clips or skin rigs are supplied; armor articulation is for static inspection, not production character skinning.
- Native Windows execution remains untested. A successful Windows export or Linux bundle test is not a Windows driver/runtime test.
- Hatchet exists as an Axe profile. Mining Hammer and Sawed-Off Double Barrel remain removed; old configurations receive explicit migration/retirement handling.

Previous Library versions remain available for recovery. `docs/BUILD_AND_VERIFY.md` documents current verification; `docs/OVERHAUL_API_CONTRACT.md` describes the schema. Historical reports are not final release acceptance.

## Delivery layout
The core source ZIP is runnable independently and retains every available runtime model, texture and generator. All34 exact editable firearm Blender scenes are distributed in the optional BlenderAuthoring companion; extract both archives beside each other to merge the same project root. This lossless split changes no mesh/material/texture bytes. Final standalone exports are built from a clean source import, excluding the retired Sawed-Off resource and historical WIP preview folders, so stale extracted texture files are not shipped as runtime assets.

The final clean-tree Windows EXE is406,866,504bytes (SHA256 `3ec356aceb173406c9cfccb28b45249b415bb9288bad913746e0a76750243d22`). Its full220 geometry records match both previous and clean-source baselines exactly. Size reduction removes obsolete import/preview resources, not retained visual detail.
