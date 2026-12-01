# Cliff startup continuation after verified ownership fix

The original baseline's unrelated borrowed-texture equality failure was preserved at d30dd448. Its fresh native-leaf graph measured 1 -> 3 -> 2 references without GC. The specific redundant owning Variant defect is now corrected in 9ac9b480, which passed all six strict native regression modes (run 46753393732).

This continuation applies exactly those two verified owner runtime files to both sides of the original cliff startup comparison. It restores the original complete functional acceptance fixture and adjudicator from 456ce80d, removing only the later diagnostic instrumentation used to localize the unrelated failure; the historical false reports remain unchanged. Exact saved texture reference equality, all eight cases, thirteen native layer comparisons, six canonical hashes, native exit/error checks, source and compiled identity, 180-second / 2 GiB bounds and the unchanged lifetime control remain mandatory. The tested auxiliary Vulkan provisioning from the latest diagnostic is retained.

The control must still fail solely for binding/loading the redundant fallback; the candidate must pass. No rendered workload, performance, historical finalizer cause or Windows F5 acceptance is inferred.
