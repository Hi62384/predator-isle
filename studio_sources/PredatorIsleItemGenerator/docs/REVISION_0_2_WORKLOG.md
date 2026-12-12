# Item Studio 0.2 revision — work in progress

This is not a completed visual-quality certification. The owner rejected the previous art checkpoint; prior approvals do not carry forward.

## Catalog
- 154 retained entries and 106 retired entries from the original 260.
- `definitions/core_catalog.json` records every retirement and its reason.
- Hatchet, mining hammer and sawed-off double barrel are explicitly removed. Hammer, torch and raft remain.
- Old configurations receive an explicit retirement message or a documented parameter/material migration. No retired item silently becomes another item.

## Corrected root causes
- Swept tube/pipe front-face winding was wrong; corrected with backface culling retained. No blanket double-sided workaround.
- Blade/head closures now share exact boundaries and directed-edge validation; the former cheek-only normal test was insufficient.
- Godot OBJ export now converts winding correctly, including mirrored transforms. GLB export retains Godot's own conversion.
- Axe construction dispatches actual wood, nodal bamboo, bone and manufactured shaft profiles; fittings use rope lashings, broad flexible bands or formed metal collars.
- Optional grip covers have their own compatible material selector, independent of structural steel fittings.
- Shape seeds and finish seeds have distinct UI descriptions. Manufactured fixed designs are not randomized into different weapons.
- Material ageing and workmanship are independently controlled; current close-up visual checks remain mandatory.
- CC0 photographic wood/leather maps retain source provenance; metric UV tags carry physical texture scale. Existing authored firearm maps are not replaced indiscriminately.

## Verification discipline
`tools/run_godot_test.py`, used inside `tools/run_guarded.py`, fails on script/parse/load diagnostics even when Godot exits zero. Tests inspect triangle-normal agreement, directed welded-edge pairing, closed-solid orientation, finite coordinates, contacts, deterministic geometry and actual GLB roundtrips. These tests cannot establish artistic realism.

`reports/revision/PER_ITEM_REVIEW_TRACKER.json` tracks each retained item. Native multi-angle and close-up review is pending or ongoing; technical availability is not visual approval. Source/Windows artifacts must not be republished until the current review gate is explicitly authorized.
