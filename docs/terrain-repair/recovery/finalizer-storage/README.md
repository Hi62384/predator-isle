# Bound dump storage without blocking managed startup

The diagnostic's process-wide file-size limit conflicts with the pinned .NET 8 executable-memory startup path. The failed harmless child exited 153 before producing a managed receipt. This checkpoint replaces that process-wide limit with a dedicated, fixed-size private dump filesystem. It preserves the existing native memory, time, cleanup and acceptance requirements.

## Evidence and causal limit

The parent controller actually reported .NET 8.0.34. The [pinned runtime source](https://github.com/dotnet/runtime/blob/v8.0.34/src/coreclr/minipal/Unix/doublemapping.cpp) sizes an anonymous executable-memory backing file to 2 TiB. This is a sparse logical file size, not a 2 TiB physical-memory allocation. [Executable allocator initialization](https://github.com/dotnet/runtime/blob/v8.0.34/src/coreclr/utilcode/executableallocator.cpp) invokes that path with executable-memory protection enabled by default.

The [Linux size check](https://github.com/torvalds/linux/blob/v6.8/fs/attr.c) sends SIGXFSZ when a file expansion exceeds RLIMIT_FSIZE. The old 256 MiB limit therefore conflicts with this startup operation. This is a concrete source explanation consistent with the silent exit 153; no syscall trace proved the actual signal in that failed process. The earlier live-cave finalizer NullReferenceException is a separate unresolved fault.

[Failed bootstrap evidence](https://github.com/Hi62384/predator-isle/tree/d982f25c59094b4753c175334c2f692b7521b949/docs/terrain-repair/recovery/finalizer-bootstrap-failure) remains unchanged. The bootstrap child's loaded runtime and the actual Godot CoreCLR were not observed in that failed run.

## Correction and boundaries

The managed target retains `prlimit --core=0` but no longer receives RLIMIT_FSIZE. Only raw dumps, raw crash reports and createdump text move to verified FAT32 loopback storage: 256 MiB for the standalone control and 2 GiB for a game capture. The disk images are preallocated, root-owned and mode 0600; mounted access belongs to the runner with no group/other permissions and nosuid/nodev/noexec.

FAT [allocates file expansion rather than admitting sparse holes](https://github.com/torvalds/linux/blob/v6.8/fs/fat/file.c). C# verifies the exact mount, device, backing path, zero offset, capacity and runner ownership before capture and after private cleanup. Filesystem metadata consumes part of the aggregate bound, so usable dump space is slightly smaller than the previous maximum. Every raw dump/report length is also checked before hashing or analysis. TMPDIR remains on its original native filesystem. This is bounded disk storage with reclaimable page cache; it does not eliminate capture memory or I/O overhead.

The existing five parser controls remain, with eight additive pure checks of release permission. A fresh harmless bootstrap must succeed before one deliberate exception is attempted. That exception must prove managed and native postmortem capability before either game can launch. The exact deba candidate runs once; the exact d222 baseline runs once only after a completely clean candidate. No retry or failure exemption is added.

## Cleanup and verification status

Private files are inventoried and deleted only after the existing native/launcher/analyzer ownership checks complete. Release permission fails closed on unresolved ownership, a missing final receipt after a recorded launch, or incomplete private cleanup. The shell then performs ordinary unmount, verifies that no mount remains, detaches the exact loop, verifies that its kernel binding is gone, and deletes the exact image. It never uses force or lazy unmount. Raw heaps, crash JSON and backing images remain outside the uploaded evidence paths.

Parent and independent source reviews found no concrete compile/API or release-order blocker. Compilation, hosted mount support, bootstrap compatibility and postmortem capture still require this checkpoint's own run. The original 4-minute capability step, per-process sampling limits and analyzer budget remain unchanged; an incomplete capture remains a failure.
