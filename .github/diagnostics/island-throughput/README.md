# Matched island invariant workload comparison

Functional validation passed in [run 46751943612](https://github.com/Hi62384/predator-isle/actions/runs/46751943612) on 0317925d: all five strict native modes, including the original/candidate exact numerical comparison and full cave repair.

This experiment uses exact d222 and direct child b2d0ee5d4bf2c3201663266adc9c04170d20b3f7; the latter changes only TerrainIslands.cs to the validated runtime blob 7a6096c2. The common production fixture, renderer, seed, four rings, quality, distance, collision, worker count and cave inputs remain unchanged. The prior strict capture controller, offline validator, original 93 controls, and execution transport are reused byte-for-byte from 45d04e56. Only the explicit candidate source binding and corresponding binding controls change. All six original allowances and native limits remain unchanged.

The one runner executes B1,C1,C2,B2,B3,C3 sequentially after all builds/imports. Both exact runtime worktrees share fetched Git objects but not build products. No retries, warmup substitutions, old results or performance claim before completed evidence. These six captures are headless workload measurements, not hardware FPS or Windows F5 acceptance.
