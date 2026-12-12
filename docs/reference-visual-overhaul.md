# Reference visual overhaul

Scope: all 28 collected feedback items, using the three supplied ocean reference images as the art target (player at X15 Y2 Z-15; coast aerial X5 Y135 Z101; open-ocean aerial X-51 Y338 Z35). These are visual targets, not captures of the modified engine.

| Feedback | Implementation / verification |
| --- | --- |
| 1–3 Hands / HUD | Frustum-relative wider and lower pose, less reaching, stronger existing normal/skin detail, actual hotbar overlap measurement and HUD-inclusive capture. |
| 4–11, 15 Cloud lighting and banding | Decorrelated quadrature nodes, continuous low-density integration, separate optical extinction from atmospheric haze, additive shadow-integrated shafts, dense-cloud solar extinction, mobile radiance precision and final dither. Preserve existing cloud weather and morphology. |
| 12–14 Terrain | Smooth photographed beach material selection, continuous texture-footprint and normal-detail fade across biome materials, overlapping shadow cascade blending on Balanced and higher. No terrain generation or chunk-geometry change. Exact source of the user's rectangular artifacts remains a visual validation item. |
| 16–18 High-altitude cloud occlusion | Optional if inexpensive; retained current sky-pass approach to protect FPS. No depth-aware cloud volume compositing through foreground geometry in this change. |
| 19–26, 28 Ocean / surf | World-anchored spectrum of eight curved wave bands, nonperiodic detail warp, distance-aware crest foam, shallow-water optical color, signed shore-distance phase, varying approach angles, shore-directed near geometry, lip/spray packet synchronization, wet sand and lacy swash. Existing bounded mesh, published terrain/cave exclusions and field extent remain. |
| 27 Time | Immediate ESC menu time slider, four presets, freeze and .25–60x rate; weather independent of solar time; deferred reflection refresh during drag. |

## Acceptance

Run the visual-feedback workflow on Compatibility, Mobile and Forward+. Review screenshots at ground level and from flight; verify no visible striping, false solar core, detached foam, HUD overlap or terrain seams. Compare actual renders against the three references and measure GPU time on the target hardware before judging fidelity or a 60 FPS target. Software-renderer checks are not evidence of target hardware frame rate. The above-cloud occlusion improvements remain deliberately deferred. No export or primary-branch merge is part of this checkpoint.
