# Transition identity counterfactual: isolated validation inputs

Base commit: `d615d285a0663b809749a3ace75b12b2b16d8f99` in `Hi62384/predator-isle`.

Status: source-only and uncompiled/unrun. These are unattached Git blobs. No production cache, scheduler, renderer, quality, geometry or publication behavior has been changed. No commit, ref, pull request or workflow was created by this subagent.

## Files

- `tools/csharp/TerrainTransitionIdentityChecks.cs`: blob `01b6f0b88268f829b86585740615d6521fe0d896`; SHA256 `084d5a195f2a1b5b47f5ce03189167749605440e48dbfc859f6d5e7d243ae45e`; 21332 UTF-8 bytes. new fixture only.
- `tools/csharp/MigrationChecks.cs`: blob `aab654ee12ea43bdc9968a622afb9f7ef5ba35ce`; SHA256 `f7a1aae811a50947f36fc8f3172d172cf640dfa3c251c27248de76687f3fad0d`; 75827 UTF-8 bytes. one additive explicit-mode branch only.
- `tools/csharp-runner/Program.cs`: blob `3eb1da1c0a634f002fef589c66062f406667cb4a`; SHA256 `cb166989a17885798a5f37d55950bd4657427afc95cbc781af151bbff33bda96`; 21698 UTF-8 bytes. one additive strict explicit-mode mapping only.

The complete MigrationChecks and runner blobs are replacements only for the exact pinned base. If integrating other agents' fixture hooks, retain their changes and insert only the additions below.

### MigrationChecks addition

Insert immediately before the unique existing `blob-only` branch:

```csharp
            if(System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(),"transition-identity-only"))
            {
                _mode="transition-identity";
                bool exactReuse=System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(),"transition-exact-reuse");
                using(var evidence=TerrainTransitionIdentityChecks.Run(Require,exactReuse))
                    MigrationEvidence.Write(_mode,_checks,true,evidence);
                GD.Print($"Transition identity checks passed: {_checks}; exact_reuse_required={exactReuse}.");
                await Finish();return;
            }
```

### Runner addition

Insert in `sceneModes` immediately before the existing `terrain-transition-allocation` entry:

```csharp
    ["terrain-transition-identity"]=(migrationScene,"transition-identity",new[]{"transition-identity-only"},false,false,180),
```

## First hosted execution

Use the existing Godot4.6.1 .NET / .NET8 import and Debug build flow, then the independently compiled C# runner with the sole mode `terrain-transition-identity`. Keep the default2GiB private-memory limit and the explicit180-second native deadline. Do not bypass the existing native exit, engine error/leak, fresh semantic report, source/config and PE checks.

The mapping selects `res://tools/csharp/migration_checks.tscn`, native user argument `transition-identity-only`, and semantic mode `transition-identity`. The runner's new mapping is explicit-only; its ordinary `all` list and existing modes are unchanged.

Collect the game/runner source and PE identities, all native/outer exit information, stdout/stderr, the fresh semantic report, and the normal strict receipt even on failure. Do not accept successful numerical assertions if native cleanup or log validation fails.

## Expected proof, not an optimization claim

The default four cases cross two independent paths with `gpu_pages=false/true`: (1) same-level normalization after a neighbor changes only its own water enablement; (2) coarse-to-fine stitching after a coarse interior vertex changes outside the dependent's sampled edge. The dependent's own raw source is the same immutable object.

Each case requires identical complete dependent payload bytes and nonempty local-water bytes before/after, but distinct Data/fingerprint identities in the original implementation. The changed owner's own payload and fingerprint must change. This demonstrates a possible redundant restaging trigger; it does not measure actual native uploads or establish how often the full420m workload encounters it.

Controls independently change a sampled height, normal, weight and encoded material-up value; each must change the dependent payload/fingerprint and match a fresh uncached oracle exactly. Further controls remove/reintroduce the dependency, change the dependent's own water enablement, cancel normalization/final stitching and recover, preserve source/canonical collision bytes and borrowed identities, and reverse source enumeration.

The byte oracle includes patch/mask/topology, every managed vertex/normal/color/UV/material/control channel, extension and alien payloads, nonempty native local water, canonical ground/collision collections, feature/structure collections and exact optional GPU page bytes/metadata. Product/fingerprint identities are checked separately, not mixed into content hashes. No float tolerance or hash-only equality decides output parity.

This uses the managed-products visual input path. Existing rings checks remain required for native visual-array fallback, broader masks/multiple-owner corners, actual rendering, real physical rays and full saved-world behavior. GPU page construction here is numerical and does not claim a GPU renderer ran.

The fixture owns only synthetic primitive collection containers. It deduplicates explicit cleanup by managed reference identity and never disposes a host scene, material or shape. The existing MigrationChecks Finish path is unchanged.

`counterfactual_call_allocated_bytes` records one warmed call and carries no improvement threshold. No wall-time speedup, whole-game memory reduction, acceptance cohort or real stop/settle claim follows from this test.

## Later optimization validation

Only after an exact-output reuse implementation is separately approved, pass `transition-exact-reuse` together with `transition-identity-only`; it changes the identity expectation to require retaining the original dependent Data/fingerprint while keeping all numerical and invalidation controls. The proposed runner mapping deliberately invokes only the pre-optimization proof mode.

## Recovery correction

The final archived checkpoint13 `docs/terrain-repair/performance-build37-verification.json` SHA256 is `4b34584a11aa51ac5c71a83235564996e42f8d7a4595f051a19141d846021238`. The earlier `f62d80990c7e790ce40bf5d8fdcfc37917eea0e952722f2ec9fedf302f30ec44` identified the pre-archive handoff and is not the published artifact hash.
