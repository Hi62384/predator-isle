# Rendered ownership/cliff candidate — strict memory failure retained

The exact four-file candidate `889e3205787155f7bad136023a3068e00895a0ca` failed [run46766179696](https://github.com/Hi62384/predator-isle/actions/runs/46766179696), job `143067366128`. The strict runner stopped owned Godot PID3204 at the original2GiB sampled-private ceiling; the actual native exit was137 and the workflow step exited1.

| Observation | Recorded result |
|---|---:|
| Sampled peak private bytes | 2,191,323,136 |
| Bound-breaching sample elapsed time | 14,530.9973ms |
| Original sampled memory limit | 2,048MiB |
| Original mode deadline | 300s |
| Retained original memory samples | 29 of29 |
| Guarded inputs before / after | 1,365 / 1,365, unchanged |
| Native error/leak lines | 0 |
| Native joined / pipes drained | Both true |
| Final movement semantic report | Missing |

Two builds completed cleanly; package provisioning and final source/compiled/restoration guards succeeded. The complete small native stderr contains only the existing unsupported VSync driver warning. Six observer events were relayed: one start, one full snapshot and four capped draw markers. Those draw contexts report startup. Capped-marker silence cannot establish every later frame or an exact stall interval.

The private-memory measurement and limit are unchanged. The collector's reviewed Linux implementation uses VmData+VmStk; the auxiliary observer records VmData but not VmStk in a separate sequential read. Its final observed RSS was1,664,819,200 bytes. These figures do not identify an allocation owner or demonstrate an operating-system physical out-of-memory event. Renderer/managed/process counters must not be subtracted to invent attribution.

## Durable files

- `receipt.json`: the original28,766-byte strict runner receipt, byte/SHA verified against the original relay metadata.
- `selected-evidence.json`: the selected observer records, original relay inventory and nine separately byte/SHA-verified small native/provisioning files. Parsed record JSON is clearly distinguished from original full-file bytes.
- `job.log`: the original downloaded523,617-byte job log.
- `result.json`: the failure classification, exact source/proof/artifact identities, original bounds and15 administrative correspondence checks.

The complete stdout/engine/source/PE and before/after input artifacts remain in artifact15549078097, identified by GitHub-reported ZIP SHA in the result. They were not separately downloaded again. The missing final semantic also means there is no completed loaded-game MVID observation from this route.

## Interpretation

The preceding finite cliff functional prerequisite remains valid, but it does not override this full-route failure. This run changes the two ownership and two cliff runtime files together, so it cannot isolate a causal contribution from one change. No successful full movement route, whole-world memory improvement, generation throughput or frame-rate result is accepted. The original f36 failure is preserved; there is no unchanged retry or increased allowance. Remaining startup allocations require further source/evidence investigation.
