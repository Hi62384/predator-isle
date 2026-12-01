# Read the preserved inspector summaries

The standalone reader uses only combined artifact 15501338901 from run 46673521611. It verifies the known full archive SHA256 and 50,485,579-byte length before opening the ZIP. It reads selected existing reports and small logs, never nested archives or assemblies; there are no new Godot runs and no requests for the six original artifacts.

The original inspector logic is unchanged: reversing the partial-class declaration and two new mode routes reproduces blob `aab21b61e35ee56f4da52651703a11ee600cad17`. Its workflow remains unchanged.

The reader forwards complete actual-native receipt, guard, finding and semantic-identity fields for all six cohorts. Inventories and explicitly synthetic negative controls are summarized with counts/hashes while original JSON is retained. The source inspector's failed result stays nonzero; absent or ambiguous requested information remains incomplete. A successful read cannot establish a clean native run.

The candidate's stdout, engine log and stderr are checked against their exact known byte lengths and SHA256 digests. Focused baseline/candidate dotnet-info files and any other preserved allowlisted runtime/configuration text are shown in full up to 64 KiB. Installed runtimes and declared host configuration do not prove the runtime actually loaded by the game or its effective GC settings.

The workflow builds only the package-free reader, executes the original 35 inspector checks and the additive summary-selection controls, and saves all selected raw JSON/logs even on failure. At this checkpoint, compilation and execution are pending. The output is checked together against a 2 MiB console bound, with oversized output explicitly reported instead of silently dropping later cohorts.
