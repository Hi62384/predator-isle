# GodotOceanWaves integration

The GPU wave generator, cascade parameters, rendering context, and compute shaders are from [GodotOceanWaves](https://github.com/2Retr0/GodotOceanWaves/tree/a171446f8174348895aaafc426576c26261058b9) by Ethan Truong. See the bundled MIT LICENSE. The generator uses local resource paths and creates a separate read-only spectrum descriptor for Godot 4.6.

Predator Isle supplies three cascades and samples the upstream displacement, slope, and whitecap textures in its ocean materials. The game's shoreline field limits displacement in the shallows and supplies the beach wash. On renderers without RenderingDevice, the portable wave playback remains the fallback.

The row FFT uses one 256-thread workgroup per 256-sample row, so every invocation participates in the shared-memory barriers. Additional dispatch barriers separate dependent FFT passes.
