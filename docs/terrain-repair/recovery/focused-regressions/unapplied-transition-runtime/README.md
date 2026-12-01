# Frozen transition reuse proposal

These files preserve a source proposal; none is compiled from this directory. Runtime activation remains paused while the live-cave native exit 134 is investigated.

The proposed runtime keeps the original dependency-key cache first and adds reuse only when the same own immutable Data object, GPU mode, and all consumed boundary sample bits match. The four-case identity fixture remains unchanged; its candidate mode requires exact reuse while retaining every numerical and invalidation assertion. The additive lifecycle fixture covers a real exact hit, CPU/GPU/CPU changes, cache clearing, cold rebuild, and a different own object with the same revision after an actual dependency-key miss.

The root and cave source reviews found no concrete blocker in the proposed runtime. The cave reviewer also completed the new lifecycle fixture review. Source review is not a build or native pass. The accompanying JSON records exact blob identities, integration hooks, covered cases and remaining verification.

The saved runner snapshot adds only the exact-reuse mode to the current strict launcher. The lifecycle mode and MigrationChecks hook are described in the proposal JSON and have not been applied. Existing fixtures, native-process checks, deadlines, memory limits and throughput thresholds remain unchanged.

Do not combine this proposal with another unverified runtime change merely to obtain one green build. Validate the isolated change and its full-channel/lifecycle controls before measuring whole-workload benefit.
