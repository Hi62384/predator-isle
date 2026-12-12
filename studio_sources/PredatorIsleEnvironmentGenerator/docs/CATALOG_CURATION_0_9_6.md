# Curated catalog and saved presets (0.9.6 development)

The default workbench now presents **67 base forms**, not 870 separate rows.
Related material, form and condition presets live in the selector below the list.
Tree seed growth (young, mature, old/large) is independent of that selector.
Default browsing, search and random selection use the same curated set.
All 36 biome filters retain a base-form choice. Missing external models are
excluded from both the default list and its variant selector.

`definitions/curated_catalog.json` is the single list of bases and grouped IDs.
This is a candidate set under visual QA, not a claim that every asset has passed
individual visual acceptance. The final release report records actual coverage.

The original registry is preserved for advanced imports and old configurations.
The optional insect body-shell GLB and other absent external assets remain
**not installed**, not procedural stand-ins. No external user's file was deleted.

Old saved IDs load their original definition and explicit parameter values; they
are not silently redirected to another preset. A new generator version changes
meshes, so this does not promise byte-identical reconstruction of old art. The
existing version warning and immutable 0.9.5 backup preserve that distinction.

Untouched tree parameters now follow species and seed defaults. Only intentional
control edits become pinned DNA overrides. Reset to species / seed defaults
removes pins; changing families clears previous family parameters. Saved custom height/age/leaf size values retain their pins; the documented
0.9.5 auto-default migration below handles legacy placeholder values.

All current export, animation-free static-prop, three-LOD, and game-integration
interfaces remain; this cleanup does not rebuild terrain or other projects.

Standalone shelf and bracket fungus presets were removed from the default list
because their open backs require a host. They remain explicit advanced attachment
templates; the fungal tree condition supplies attached growth instead.

Loading a 0.9.5 tree config normally removes only values exactly matching the old
UI-auto-filled defaults, with a visible migration notice. Nondefault custom values
remain pinned and the original file is untouched. Enable Advanced / legacy catalog
before loading to retain every old parameter exactly.

The unfinished standalone alien membrane wall is also hidden from the default
list and labelled an experimental attachment template in advanced mode. Essential
biomass, tendrils, sponge tissue and sacs remain distinct default forms.

Granite was an exact duplicate of the medium-boulder default geometry and
material. Its rock-material group now shares the boulder selector rather than
adding another default row; the original granite ID remains available unchanged.
