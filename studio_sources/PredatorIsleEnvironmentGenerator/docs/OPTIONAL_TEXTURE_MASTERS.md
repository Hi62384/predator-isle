# Optional texture authoring masters

This project contains every processed atlas/PBR map and mesh required to run,
generate props and export to Godot. The high-resolution original image masters
are not runtime dependencies and are supplied separately to keep the main
editable project ZIP small.

If you want to reprocess those original images, extract
Predator_Isle_Prop_Studio_Optional_Texture_Masters.zip beside the project folder,
merging its PredatorIsleEnvironmentGenerator folder with this one. Original PNGs
will then be restored under assets/hybrid_components/texture_sources, alongside
their provenance. Existing processed textures/scripts are not overwritten.

The authoring tools remain included; commands requiring an original master must
be supplied that restored input. Ordinary Godot import/generation/GLB export do
not need this optional archive. Full work-in-progress backups retain all masters.
