# Original botanical components

These eleven small UV-mapped OBJ components are original meshes authored for this application using the retained `author_components.py` source. They are **not externally supplied Blender assets**, scanned plants, or anatomically exact species. The generator assembles these reusable templates with procedural trunks, stems and branches. They are intentionally modest low-poly leaves, fronds and petals. Replace a manifest path with an improved licensed GLB/OBJ without changing the generator. No third-party model packs were downloaded.


## Tree visual rebuild (candidate, 2026-10-27)

`leaf_oak`, `leaf_maple`, and `leaf_oak_spray` are separate original authored
curved meshes. Each has 16 triangles and an identical `.obj.txt` companion for
packed-build CPU compaction. The compactor verifies original-source hashes;
custom component assignments are never silently replaced by these templates.

Oak has rounded unequal lobes; maple has pointed palmate lobes. Each blade atlas
has four variants with the petiole anchored to the mesh centerline, texture
margins, and modest independent pigment/vein differences. Whole-blade mesh
length is normalized to one and is scaled in **metres** by species profiles.
The medium/far oak sprig template is two crossed cambered surfaces carrying
small attached blades and their visible twig/petioles; it supplements, rather
than enlarges, individual close-up blades. Its normalized length refers to the
whole sprig, normally about 0.42 metres.

The new oak/maple blade, oak terminal sprig, pine shoot and oak bark bitmaps are
**original generated artwork**, not the older mathematical draft and not
photographic scans. Built-in image-generation prompts and untouched authoring
sources are retained in `texture_sources/PROVENANCE.md`. That folder is ignored
by Godot. `author_tree_materials.py` reproducibly packs the supplied originals,
creates conservative approximate PBR companions, and updates OBJ/TXT hashes.
These art maps are not measured material scans and are not a photorealism claim.

All runtime maps use explicit mipmaps and anisotropic trilinear material
filtering. `MaterialLibrary` fills missing chains once per cached texture;
`RuntimeTextureMips` covers runtime-loaded GLBs with bounded, shared-resource
repair. Standard glTF PBR and alpha mask properties are retained on export.

Rebuild and audit with:

```sh
python3 assets/hybrid_components/author_tree_materials.py
godot --headless --path . --editor --import
godot --headless --path . --script tests/TreeMaterialSwatchProbe.gd
python3 tests/test_tree_material_contract.py
godot --headless --path . --script tests/TreeTextureMipmapProbe.gd
```

Those are structural/export tests. Actual native near/far alpha rendering and
whole-tree silhouette review remain separate acceptance gates.
