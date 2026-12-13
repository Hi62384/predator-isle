# Environment Prop Studio — Predator Isle embedded source

Extract this archive into the existing Predator Isle repository's **studio_sources** folder. The archive contains the directory `PredatorIsleEnvironmentGenerator`. Do not add a `.gdignore` to studio_sources or the studio directory. Remove any such ignore file left over from earlier staging.

Open the existing game's `project.godot` in Godot 4.6 .NET, wait for import, open `res://studio_sources/PredatorIsleEnvironmentGenerator/scenes/Main.tscn` and press F6. F5 still launches the game. Do not import the studio as a separate Godot project.

The studio uses the main game's renderer, autoloads and project settings. The original used Compatibility; renderer-specific appearance and Windows execution are not verified. If Blender source import prompts appear, disable Blender import in Project Settings (Filesystem > Import > Blender) and restart; the runtime uses the included ready-to-import models, not the Blender authoring files.

This package relocates active Godot resource paths to `res://studio_sources/PredatorIsleEnvironmentGenerator/`, retains import parameters while updating their cache paths, and isolates studio-specific saved settings. Original standalone project/export settings are archived under docs as text. The studio retains the original GDScript implementation; no runtime C# port, inventory, terrain or gameplay integration is claimed. The original documentation, release reports, source hashes and standalone build/authoring scripts are historical upstream material, not new verification evidence.

Static verification: all 78 concrete runtime load/scene references checked, 139 import metadata source and cache paths checked, original binary assets retained. The Godot executable was unavailable in the packaging environment, so an editor import, scene launch and visual/functional testing are still required on your computer.
