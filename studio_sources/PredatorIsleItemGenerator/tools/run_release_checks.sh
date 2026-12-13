#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
for spec in 'IntegrationTest.gd -- --all' 'ControlMutationAudit.gd' 'ExportTest.gd' 'UIWorkflowTest.gd' 'IndependentCoreAudit.gd' 'IndependentSceneExport.gd' 'PremadeLifetimeTest.gd' 'BuildingCollisionTest.gd' 'StaticBatchLoadAudit.gd' 'BundleSelfTest.gd' 'StatSanityAudit.gd'; do
 name=${spec%% *}; log="reports/release_${name%.gd}.log"
 if [[ "$name" == BundleSelfTest.gd ]]; then dir=scripts/core; else dir=tests; fi
 godot --headless --path . --script "$dir/$name" ${spec#"$name"} > "$log" 2>&1
 python tools/validate_runtime_log.py "$log" > "${log%.log}_log_check.json"
 echo "PASSED $name"
done
