# Bounded cave worker preparation

Live cave streaming constructs and configures a new `CaveWorkload` on one admitted background task. Worker construction previously ran synchronously in `CaveStreamer.worker()` immediately before a generation job was dispatched. The first production worker took 385.5 ms elapsed and 333.5 ms of actual calling-thread CPU in the recorded headless setup probe; repeated workers took 63.7–104.2 ms elapsed. A generation stage timer could therefore miss a substantial main-thread stall before the generation job started.

## Measured cause and change

The first setup allocated 8.33 MB of managed memory. Construction of worker helpers took 108.9 ms, constructing the terrain builder took 46.4 ms, and configuring its private noise/samplers took 131.8 ms. Retaining configuration graphs cost 13.4–28.9 ms in repeated workers. The deep cave configuration copy was only 2.7–5.6 ms. The implementation keeps that private cave copy and the existing retained immutable terrain snapshot.

`CaveWorkerPreparation` owns at most one pending task and has no request queue. Its owner captures settings, seed and water level on the main thread before admission. The task constructs private helpers and configures worker-local terrain samplers. Scene, rendering and physics publication remain in their existing paths. A finished worker is transferred to the idle pool on the main thread; a pending task is never a usable idle worker.

`CaveStreamer.job_count()` includes preparation while its task is running, so terrain auxiliary accounting sees the same reservation as other cave work. Collection releases that reservation before later admission. Live callers use `AcquireStreamingWorker` with their absolute shared allowance; a zero allowance cannot consume even an already prepared worker. New preparation yields to a queued native collider, and membership preparation is counted before a parked discovery worker can resume. The forecast path subtracts the lane of a worker already leased but not yet dispatched before requesting a second worker.

The public `worker()` entry point remains explicitly synchronous for offline tools and fixtures. Both paths call the same `CaveWorkerPreparation.Create` implementation. The task is demand driven: no setup begins without a useful live request and an available slot.

## Ownership and cancellation

The input snapshot owners outlive preparation. Stream shutdown cancels and joins preparation before releasing settings, the compiled-field cache or the compute owner. A completed worker that has not been collected is disposed by that join. Invalid settings and exceptions dispose the partially configured worker.

Cancellation is checked before construction and between the eight configuration phases. The terrain builder is assigned to its owner before configuring noise, so a failure or cancellation can release its settings scope. These checkpoints do not change random draws, numerical evaluation, geometry order or output values. Individual native resource operations are not interrupted midway; shutdown may wait for the current setup phase to return.

## Evidence

The setup-only probes load and isolate production input settings first, then create six sequential workers. CPU measurements use `clock_gettime(CLOCK_THREAD_CPUTIME_ID)` on each synchronous thread segment; managed allocation uses the corresponding thread-local counter. These are setup probes, not complete game frame-rate or total generation throughput measurements.

| Measurement | Synchronous setup probe | Bounded preparation probe |
| --- | ---: | ---: |
| First calling-thread elapsed time | 385.508 ms | 2.589 ms admission |
| First calling-thread CPU | 333.492 ms | 2.285 ms admission |
| Repeated calling-thread elapsed time | 63.667–104.247 ms | 0.031–0.102 ms admission |
| Repeated calling-thread managed allocation | 3.93–5.64 MB | 264 bytes admission |
| First background setup elapsed time | — | 195.398 ms |
| Repeated background setup elapsed time | — | 47.677–87.499 ms |
| Main process frames during setup | Setup blocks the calling thread | 3–15 frames |

The first strict lifetime harness separately observed 48.32 ms of cold admission latency. That observation remains in its report; it did not measure admission CPU, and no cause is assigned to the difference. The six-worker dedicated probe above measured both admission CPU and elapsed time. Background setup still allocates roughly 4–8 MB per worker and performs the same configuration work. No reduction in total setup CPU, allocation, or full game startup time is inferred from these separate process runs.

Reports include their source hashes and the identity of the assembly actually loaded by Godot:

- `evidence/overhaul/worker-setup-synchronous-before.json`: six synchronous setups, MVID `43217cb2-4b52-4d03-97b8-543caa35bda5`.
- `evidence/overhaul/worker-setup-background-probe.json`: initial direct background-thread feasibility probe; it predates the bounded helper.
- `evidence/overhaul/worker-setup-bounded-after.json` and its log: six actual bounded-helper setups, MVID `672337a3-e06d-433e-898e-8742c740fcd9`.
- `evidence/overhaul/worker-preparation-lifetime-parity.json`: 287 strict assertions against MVID `09fda3ac-4cd8-4100-8f9f-fe426b7c9945`, including cancellation at all eight setup boundaries, duplicate admission, immediate and completed joins, invalid configuration, restored native input reference counts and 97 exact terrain samples.
- `evidence/overhaul/worker-preparation-integrated.json` and its log/build record: 304 assertions against MVID `31daadbe-1cfb-46b3-a167-cd316998442a`, repeating those checks with actual stream admission, zero/single slot limits, a queued Jolt native collider and stream shutdown. Initial helper admission was 2.418 ms, with 17 process frames during 238.447 ms of background setup. The warning-as-error rebuild and runtime report both identify assembly SHA-256 `5d3172bae66ed339fe9d98085b8403875b6fe649aa7949b50db9ceb8fded9a1a`.

The strict parity fixture builds the same authoritative production field and complete cell `(16,-1,9)` through synchronously and asynchronously configured workers. The 468,192-byte products match exactly, including indexed render arrays, expanded collision faces, frontiers, water, biome and feature data. The recorded SHA-256 is `4383b27d8aeb790ea265c8e57d9e200e466dba796ab968889fe2e8744cff4749`. This setup comparison uses the generator source captured in that report; later morphology revisions require their own final acceptance report.

The standalone fixture runs as `res://tools/csharp/cave_worker_setup_check.tscn -- setup-checks`. Setup-only modes are no arguments for synchronous setup, `setup-async` for the initial thread-pool feasibility probe, and `setup-prepared` for the bounded production helper. A warning-as-error rebuild must complete before the Godot run, and its assembly identity must match the saved report.

Godot's documented resource threading model permits handling references on multiple threads while requiring that a resource not be modified concurrently. The implementation follows this through immutable input snapshots and worker-owned mutable helpers: [Godot thread-safe APIs](https://docs.godotengine.org/en/stable/tutorials/performance/thread_safe_apis.html).
