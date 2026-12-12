# Character Lab v0.81 integration

The supplied Character Lab is an existing Godot 4.6.3 GDScript application, not a newly written runtime. This import preserves its original implementation, appearance, body/face editing, sculpting, clothing, materials, artwork, accessories, and saved-character/export formats. The upstream handoff disables scalp/facial hair construction while retaining eyebrows, eyelashes, body hair and legacy saved fields. No new player/avatar binding is introduced.

## Install and open

From the Predator Isle repository root, run (Python 3.8+):

```sh
python tools/character_lab/import_character_lab.py "path/to/Predator_Isle_Character_Lab_Source.zip"
python tools/character_lab/import_character_lab.py --verify
```

This exact-source importer rejects a different archive and existing destination paths. It creates `character_lab/` (all original runtime assets, scripts, UID and import settings, provenance and release handoff) and `scenes/labs/character_lab.tscn`. It deliberately does not copy the standalone `project.godot`, export presets, authoring workspace, historical tests, or recovery archives. Keep the original source ZIP for those. The existing world startup and game renderer are not modified. Paths, Godot import cache hashes, global script class names, and user-data filenames are isolated from the base game. The lab scene is not present until the import succeeds.

Open the scene in Godot .NET and press F6. The source was developed with Compatibility on Godot 4.6.3; the game currently uses Mobile and Godot 4.6.1 .NET. To test the original renderer without changing game settings, run a separate Godot 4.6.3 .NET process with:

```sh
godot --path . --rendering-method gl_compatibility res://scenes/labs/character_lab.tscn
```

Import the resources and build the game's C# assembly first. F5 remains normal gameplay. The Character Lab closes its own game process on window close; it is not a scene-switching in-game menu.

After testing, commit the generated `character_lab/` and `scenes/labs/character_lab.tscn` together (do not commit `.godot/` or the source ZIP). The original asset provenance and licenses are preserved in `character_lab/assets/`. The import checkpoint only contains the installer, because the original archive is not accessible from the GitHub connector's filesystem.

## Verification boundaries

The supplied archive was verified offline: 917 installed files checked against the generated SHA-256 manifest; 223 literal resource references resolved, 179 import metadata/cache path mappings checked, 343 internal UIDs unique, 11 global classes namespaced, 394 non-import assets byte-identical, existing startup preserved, repeat install rejected. These are static import checks, not native Godot execution. Neither runtime startup, renderer parity, C# build compatibility, exported game resource inclusion nor visual/interactive acceptance has been established. The source's own release verification and known issues remain in `character_lab/UPSTREAM_HANDOFF.md` and `character_lab/UPSTREAM_RELEASE_VERIFICATION.json`. Do not treat upstream receipts as tests of this integration.
