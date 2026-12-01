# Focused terrain regression checkpoint

This isolated branch contains reviewed but **uncompiled and unexecuted test-only additions** against repair checkpoint `d615d285a0663b809749a3ace75b12b2b16d8f99`.

The new checks cover actual stopped-endpoint ownership and collision, native Shape3D metadata references and escaped cave-record ownership, and exact numerical transition output receiving redundant identities. [integration.json](integration.json) records the precise expected outcomes, combined hooks and post-measurement logging changes.

Production runtime files remain unchanged. The four proposed shape fixes are saved as inert text under `unapplied-shape-runtime`; their presence is not a runtime change or verification claim. The transition fixture defaults to a counterexample diagnostic; it is not an optimization or performance result.

Source review strengthened the stop oracle twice: temporary flight-support bodies cannot certify the requested terrain, and valid committed cave replacements can retain their exact absent/empty/disabled parent collision state without admitting stale or unrelated bodies. Earlier unbuilt proposals and their boundaries remain preserved.

Before hosted execution, the ordinary C# launcher needs the newly identified warning-only leak and before/after input-guard gaps closed. Those checks and the targeted workflow are being prepared separately. Actual native failures and inconclusive automatic-GC observations must remain failures.

The main repair branch and draft PR remain at checkpoint13. No main merge.
