# Editor restart regression probe

These C# probes are compiled only into an isolated validation copy. They are
excluded from the normal project's compile globs and are not enabled plugins.
Do not change the user's editor configuration to run them.

The validation copy retains the normal `world_startup.tscn` main scene, its
terrain settings, generated caves, and shutdown autoload. Add
`tools/editor/*.cs` to that copy's compile items; enable a temporary plugin whose
script is `CaveEditorRestartProbe.cs`, and add `CaveEditorRestartChild.cs` as a
test autoload. Launch the actual graphical editor with the user argument
`cave-editor-restart-probe`.

Import the validation copy first, with optional Blender authoring imports
disabled as in `.github/scripts/import-godot.sh`. Keep that authoring-only
setting disabled in this isolated editor copy so a missing Blender installation
cannot block the editor on a modal import prompt. Runtime GLB assets remain
available and unchanged.

The plugin uses Godot4.6's public `EditorInterface.PlayMainScene` and
`StopPlayingScene` APIs, the same project play/stop actions exposed by the
editor. It launches three child processes and observes startup cancellation,
active cave workers, and a published entrance before stopping each. It writes
the child phase, process ID, executed assembly identity, engine log, and final
receipt under `data/editor-restart` and
`data/csharp_check_cave-editor-restarts_latest.json` in the validation copy.

The probe's fixed production mouth must be revalidated when the generator
version changes. Software rendering is lifecycle evidence, not physical GPU
performance evidence. A failing phase or engine error must be investigated;
launching three processes alone is not a passing result.

API references:

- https://docs.godotengine.org/en/4.6/classes/class_editorinterface.html
- https://docs.godotengine.org/en/4.6/classes/class_projectsettings.html#class-projectsettings-property-editor-run-main-run-args
