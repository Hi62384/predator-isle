# Isolated exact transition reuse validation

This branch starts at `d222ebe6b6aa3db531c5f249e13c26a6a14044e6`. It applies only the two transition runtime files and their additive checks. The four shape-metadata ownership changes from `deba1808` are excluded.

## Confirmed problem and proposed fix

The unchanged four-case baseline fixture reproduced a full dependency-key miss that rebuilt dependent terrain and water even though every consumed boundary sample and output bit was unchanged. Recreated object and geometry identities can cause downstream work despite identical products.

The runtime retains the existing dependency cache and adds a fallback tied to the identical immutable own Data object, GPU mode, target indices, and all consumed height, normal, weight and material-up float bits. Exact matches reuse the existing completed product. Real differences retain the existing arithmetic and reconstruction. The source identity is weak; the extra maps retain only the current completed phases and release their output aliases on Clear. Primitive witness bytes are exposed separately from existing scratch bytes.

## Verification boundary

The original four-case fixture remains byte-identical at blob `01b6f0b88268f829b86585740615d6521fe0d896`. The new `terrain-transition-exact-reuse` invocation enables its existing candidate expectation while preserving the full numerical, water, invalidation and cancellation assertions. A separate lifecycle fixture exercises a real hit before CPU/GPU/CPU changes, clearing both populated caches, cold reconstruction, and a changed own object with an unchanged revision after a real dependency-key miss.

Only an additive lifecycle hook and two runner mappings change test integration. The generic native guard implementation and independent throughput controller are unchanged. The workflow verifies the exact changed blobs and unchanged source boundary, builds with warnings as errors, and runs five separate strict native invocations in this declared order:

1. Exact transition reuse.
2. Transition cache lifecycle.
3. Existing ring checks.
4. Existing collision checks.
5. Strong stopped terrain ownership and later physics checks.

Any failed invocation stops the sequence. Original per-mode deadlines and the default 2 GiB bound remain unchanged. Source and compiled hashes span import and every invocation; original logs, native exit/guard receipts and semantic evidence are retained on failure.

## Scope and status

The source is reviewed; native compilation and execution are pending when this checkpoint is created. No whole-game throughput, memory, frame-rate or stability improvement is claimed yet. The independent live-cave native 134 remains unresolved and is preserved in [checkpoint 33575cb0](https://github.com/Hi62384/predator-isle/commit/33575cb08ac25862c5650b5b3b27de8549f883d8). This branch is an isolated test of a confirmed redundant-reconstruction defect, not authorization to merge an unverified combined candidate.
