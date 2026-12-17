# GodotOceanWaves integration

The GPU wave generator, cascade parameters, rendering context, and compute shaders are from [GodotOceanWaves](https://github.com/2Retr0/GodotOceanWaves/tree/a171446f8174348895aaafc426576c26261058b9) by Ethan Truong. See the bundled MIT LICENSE. The generator uses local resource paths and creates a separate read-only spectrum descriptor for Godot 4.6.

The main GPU surface uses the upstream high-detail clipmap, water material and spatial shader with 173, 61 and 19 metre cascades with different wind headings. The adapter binds textures per material and retains the game clock, sky, beach effects and cave exclusions. The shader blends the offshore spectrum into incoming waves using signed shoreline distance. A wider seabed depth map limits wave height across streaming boundaries. Only the outer edge of the mesh extends to the game horizon. Automatic mesh simplification and compression are disabled to preserve the clipmap grid.

Each 1024-sample FFT row uses a 1024-thread workgroup. Additional dispatch barriers separate dependent FFT passes. Devices without RenderingDevice or sufficient workgroup capacity use the portable ocean path.
