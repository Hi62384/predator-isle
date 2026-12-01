# Material curvature follows existing terrain seam ownership

Status: source-reviewed development candidate; native validation is pending. No main/primary repair runtime has been changed by this branch.

The existing transition path already chooses a common height, lighting normal and material slope along shared edges, but it omitted UV.y curvature. The terrain shader reads that curvature for concave/convex material classification. This candidate carries decoded curvature through the same owner/interpolation path. It preserves target UV.x water controls, badlands lower16 packed bits, mountain controls, existing source-buffer immutability, cache dependencies, geometry and collision identities.

The original-runtime regression control is commit e1a68a3a352b9c9d754aff8e626e540010baaaea, tree fbae5df0b1dcc2301d580645186222c3ecb558a6. It adds only the shared C# fixture to exact9ac9b480a611db1ae1b27b3032d4ddb47d3fd23e, whose deterministic ownership changes already passed six strict native modes. The candidate changes only TerrainRingTransitions.cs at runtime; all common owner/source/fixture identities remain the same.

The new fixture preserves all279 original material-shape assertions and adds a canonical-boundary example,48 packing/layout/cache cases,14 packing endpoints,4 absent-channel cases and equal-decoded-curvature controls. The original boundary example is intended to fail at the exact new assertion `Equal canonical boundary height, normal and slope retained two material curvatures`. That negative control must remain native1 and strict-guard-failed; candidate acceptance requires native0 and all unchanged runtime/source/PE/error/memory guards. A purpose-built offline C# adjudicator is being reviewed before activation.

Two independent source reviews found no concrete blocker. GPU page byte checks are not native renderer evidence. No signed-zero/NaN convergence is promised. Synthetic cases do not run wet-water or physical collision probes. The independent steep Low interior material residual remains separate and unresolved.

Cost to validate: mutable Products currently clone one additional Vector2 UV buffer,8 bytes per vertex payload plus the array header. Legacy array views also copy UV/control data. No new canonical sampling, process cache, Resource graph or worker is introduced. This source review makes no performance claim.

See source-proposal.json for the exact original producer/shader/fixture pins, analytical limits and finite validation plan. Owner receipt evidence is preserved separately at e91f6b28d5c4dd50bcef4bcaaf800e5952f78ab2.
