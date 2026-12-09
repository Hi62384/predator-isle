# Ocean rendering
The production ocean is one camera-centered PlaneMesh. The GPU remaps a fixed 128 by 128 grid into a 192 m high-density region and a coarse outer surface. It displaces the inner region with three world-space gravity-wave bands, fading to sea level before the coarse region and when viewed from high altitude. The origin snaps to the inner 2 m grid; the full mesh still covers the camera's far-plane corners. There is no water collision or wave simulation on the CPU.

Both shaders share analytic wave slopes, distance/footprint-filtered ripples, Fresnel response, environment/direct-light specular and sparse whitecaps. Coastal water reconstructs opaque depth using the appropriate renderer NDC convention, colors and blends the shallows with the seabed, and animates irregular breaking foam along depth contours. It avoids screen-color copies, planar reflection renders, particle emitters, extra terrain queries and FFT/simulation textures. The depth-reading variant retains its post-opaque draw and cave exclusion lookup; the canonical sea level rather than displaced crest height determines cave masking. Inland water and cave pools retain their separate materials and ownership.

In the Terrain node's **Ocean Rendering** inspector group, disable `ocean_shore_detail` for the depth-free opaque material, or `ocean_wave_geometry` for a single flat quad with animated normals. Restart after changing these options. Existing Water settings still control wave amplitude, speed, roughness and colors.

## Verification
Build the project and check runner, import in Godot 4.6.1 .NET, then run the focused fixture:
```
PREDATOR_ISLE_TEST_RENDER_METHOD=gl_compatibility dotnet run --project tools/csharp-runner/PredatorIsle.Checks.csproj --no-build -- ocean-surface
```
Repeat with `mobile` and `forward_plus` on a graphical/Vulkan-capable display. The existing gpu-materials CI mode also includes the fixture for all three renderers. It tests real shader output, movement of the waterline, stable recentering, cave exclusions, clear-depth handling and the opaque variant. Check `data/csharp_check_ocean-surface_latest.json` for the focused report. Compare real gameplay near beaches, rocky cliffs, high altitude and sea-level cave entrances with wave geometry and shore detail enabled/disabled. Render time on the user's GPU and subjective visual quality require actual gameplay profiling; software CI is not a hardware benchmark. Foam is a lightweight depth-based visual approximation, not fluid simulation, spray, physical wave breaking or refraction.
