#!/usr/bin/env bash
# Positive-only orchestration. The unchanged C# runner owns every native verdict.
set -euo pipefail
: "${GITHUB_WORKSPACE:?}"
: "${ISLAND_EVIDENCE:?}"
: "${GODOT_BIN:?}"
workspace="$GITHUB_WORKSPACE"
evidence="$ISLAND_EVIDENCE"
helper="$workspace/candidate/.github/diagnostics/terrain-island-invariants"
policy="$helper/generated-csharp-uids.json"
test "${PREDATOR_ISLE_TEST_MEMORY_MIB:-}" = 2048
test ! -e "$evidence/native"
mkdir "$evidence/native"

verify_role() {
  local role="$1" output="$2" phase="$3"
  (
    set -euo pipefail
    cd "$workspace/$role"
    test ! -e override.cfg
    sha256sum --check "$evidence/administrative/$role.source.sha256"
    sha256sum --check "$evidence/administrative/$role.compiled.sha256"
    find .godot/mono/temp/bin/Debug tools/csharp-runner/bin/Debug/net8.0 -type f -print0 |
      LC_ALL=C sort -z | xargs -0 sha256sum > "$output/$phase.compiled.sha256"
    diff -u "$evidence/administrative/$role.compiled.sha256" "$output/$phase.compiled.sha256"
    find scripts/csharp tools/csharp -type f -name '*.cs' -print | LC_ALL=C sort > "$output/$phase.compile-paths.txt"
    diff -u "$evidence/administrative/$role.compile-paths.txt" "$output/$phase.compile-paths.txt"
    python3 -B "$helper/guard-import-uids.py" state "$workspace/$role" "$role" "$policy" \
      "$evidence/administrative/$role.uids-after-import.json" "$output/$phase.uid-state.json"
    python3 -B "$helper/guard-import-uids.py" tracked "$workspace/$role" "$role" \
      "$evidence/administrative/$role.attempted-modes.txt" "$output/$phase.tracked-changes.json"
  )
}

run_mode() {
  local role="$1" mode="$2" label="$3"
  local output="$evidence/native/$label" project="$workspace/$role"
  local runner="$project/tools/csharp-runner/bin/Debug/net8.0/PredatorIsle.Checks.dll"
  local report="$project/data/csharp_check_${mode}_latest.json"
  local before after native_dir bind_code=1 collect_code=0 after_code=1
  local -a statuses found
  test ! -e "$output"
  mkdir "$output"
  verify_role "$role" "$output" before > "$output/before-guard.log" 2>&1
  # Each call is a fresh one-mode runner. Preserve its own receipt and all
  # original logs even when it fails; no later role/mode follows a failure.
  set +e
  (
    set -euo pipefail
    cd "$project"
    unset PREDATOR_ISLE_TEST_ISLAND_BASELINE
    if [[ "$role/$mode" == candidate/terrain-island-invariants ]]; then
      sha256sum --check "$evidence/accepted-baseline.sha256"
      export PREDATOR_ISLE_TEST_ISLAND_BASELINE="$evidence/accepted-baseline.semantic.json"
    fi
    # This records a launcher attempt, not proof of an actual native start.
    printf '%s\n' "$mode" >> "$evidence/administrative/$role.attempted-modes.txt"
    rm -f "$project/data/csharp_runner_latest.json"
    dotnet "$runner" "$mode"
  ) 2>&1 | tee "$output/launcher.log"
  statuses=("${PIPESTATUS[@]}")
  set -e
  printf 'runner_exit=%s\ntee_exit=%s\n' "${statuses[0]}" "${statuses[1]}" > "$output/transport-exits.txt"
  for item in "$project/data/csharp_runner_latest.json" "$report"; do
    if [[ -f "$item" && ! -L "$item" ]]; then
      cp -- "$item" "$output/$(basename "$item")"
    else
      printf 'missing_or_nonregular=%s\n' "$item" >> "$output/transport-exits.txt"
      collect_code=1
    fi
  done
  mapfile -d '' found < <(find "$project/.godot/csharp_checks" -type f -name "01_${mode}.inputs-before.json" -print0)
  if [[ "${#found[@]}" -eq 1 && ! -L "${found[0]}" ]]; then
    before="${found[0]}"
    after="${before%.inputs-before.json}.inputs-after.json"
    native_dir="$(dirname "$before")"
    mkdir "$output/native"
    cp -a -- "$native_dir/." "$output/native/"
    if [[ -f "$after" && ! -L "$after" ]]; then
      set +e
      python3 -B "$helper/guard-import-uids.py" bind "$project" "$role" "$policy" \
        "$evidence/administrative/$role.uids-after-import.json" "$before" "$after" "$output/bound-uids.json" \
        > "$output/uid-binding.log" 2>&1
      bind_code=$?
      set -e
    fi
  else
    printf 'native_before_snapshot_count=%s\n' "${#found[@]}" >> "$output/transport-exits.txt"
    collect_code=1
  fi
  set +e
  verify_role "$role" "$output" after > "$output/after-guard.log" 2>&1
  after_code=$?
  set -e
  printf 'evidence_collection_exit=%s\nuid_binding_exit=%s\nafter_guard_exit=%s\n' \
    "$collect_code" "$bind_code" "$after_code" >> "$output/transport-exits.txt"
  if [[ "$role/$mode" == candidate/terrain-island-invariants ]]; then
    sha256sum --check "$evidence/accepted-baseline.sha256"
  fi
  if [[ "${statuses[0]}" -ne 0 || "${statuses[1]}" -ne 0 || "$collect_code" -ne 0 || "$bind_code" -ne 0 || "$after_code" -ne 0 ]]; then
    printf 'ISLAND_VALIDATION_STOP role=%s mode=%s runner_exit=%s\n' "$role" "$mode" "${statuses[0]}" >&2
    return 1
  fi
  printf 'ISLAND_VALIDATION_ACCEPT role=%s mode=%s runner_exit=0\n' "$role" "$mode"
}

# No baseline file is supplied until the original runtime has passed the
# unchanged strict runner and the exact source/import/compiled after-guards.
run_mode baseline terrain-island-invariants 01_baseline_invariants
baseline="$evidence/native/01_baseline_invariants/csharp_check_terrain-island-invariants_latest.json"
test -f "$baseline" && test ! -L "$baseline"
test ! -e "$evidence/accepted-baseline.semantic.json"
cp -- "$baseline" "$evidence/accepted-baseline.semantic.json"
sha256sum "$evidence/accepted-baseline.semantic.json" > "$evidence/accepted-baseline.sha256"
run_mode candidate terrain-island-invariants 02_candidate_invariants
sha256sum --check "$evidence/accepted-baseline.sha256"
run_mode candidate sampling 03_candidate_sampling
run_mode candidate terrain-worker-settings 04_candidate_worker_settings
run_mode candidate cave-streaming-repair 05_candidate_cave_repair
sha256sum --check "$evidence/accepted-baseline.sha256"
printf 'ISLAND_VALIDATION_COMPLETE all_five_strict_invocations_exit=0\n'
