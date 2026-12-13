# Item Studio realism overhaul — development checkpoint

Scope: shared game environment and sunlight, seed/quality determinism, a reduced control surface, raw branch handles, material-aware construction, surface mapping, rounded component geometry, and exterior compound-prop artwork.

Verification status: implementation checkpoint, not visual approval. The local Godot renderer was unavailable when this checkpoint was written. New regressions and the existing targeted tests are scheduled by the embedded studio integration workflow. The native capture script must be run with a graphical Godot Mono build to review real images. It supports --profiles and --variants after the -- argument.

The stick material is enabled for backends that use the shared handle builder; unrelated shaft or handle generators still need individual adaptation. Current bark is an original cached periodic PBR texture, not a newly downloaded photo scan. Natural branch stubs and additional scan-based material sets remain outstanding. The binding path is a conservative exterior projection, not proof of collision-free 3D contact on every shape. Native scene output preserves triplanar materials; glTF only supports the existing UV fallback, not the native projection. The compound changes are visual artwork, not functioning real-world mechanisms. Fixed authored item assets are not silently replaced.

The full catalog has not been individually visually redesigned or approved. Continue with per-profile shape and material review, decorative silhouette options, missing assets, binding/contact fixes, portable texture baking, and graphical performance measurements. Do not merge merely because a headless test passes.
