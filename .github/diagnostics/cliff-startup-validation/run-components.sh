#!/usr/bin/env bash
# Run exactly the predeclared original control, candidate fixture and candidate
# lifetime control. Native ownership/bounds remain in the unchanged strict runner.
set -euo pipefail
if [[ $# -ne 4 ]]; then
  echo 'Usage: run-components.sh BASELINE CANDIDATE VALIDATOR EVIDENCE' >&2
  exit 2
fi
baseline=$(realpath -- "$1")
candidate=$(realpath -- "$2")
validator=$(realpath -- "$3")
evidence=$(realpath -- "$4")
test -f "$validator"
test -f "$evidence/baseline.pin.json"
test -f "$evidence/candidate.pin.json"
test -n "${GODOT_BIN:-}"
test "${PREDATOR_ISLE_TEST_MEMORY_MIB:-2048}" = 2048
test "${PREDATOR_ISLE_TEST_RENDER_METHOD:-}" = gl_compatibility

run_one() {
  local role="$1" mode="$2" comparison="${3:-}"
  local project="$candidate"
  if [[ "$role" == baseline ]]; then project="$baseline"; fi
  local stage="$evidence/$role-$mode"
  test ! -e "$stage"
  mkdir -p "$stage"
  local pin="$evidence/$role.pin.json"
  local runner="$project/tools/csharp-runner/bin/Debug/net8.0/PredatorIsle.Checks.dll"
  # These are the exact declared generated journal/report paths. Neither belongs
  # to the immutable runtime input set; no broad data-directory exclusion occurs.
  rm -f -- "$project/data/csharp_runner_latest.json" "$project/data/csharp_check_${mode}_latest.json"
  local started
  started=$(python3 -B -c 'import datetime; print(datetime.datetime.now(datetime.timezone.utc).isoformat())')
  local pre post source_status compiled_status native_outer
  native_outer=null
  set +e
  dotnet "$validator" verify "$project" "$pin" "$stage/pre-inputs.json" > "$stage/pre-inputs.out.log" 2> "$stage/pre-inputs.err.log"
  pre=$?
  if [[ "$pre" -eq 0 ]]; then
    (
      cd "$project" || exit
      dotnet "$runner" "$mode"
    ) > "$stage/strict-runner.out.log" 2> "$stage/strict-runner.err.log"
    native_outer=$?
  fi
  # Always inspect after the runner has actually returned, including expected
  # native1 and every unexpected exit. No failed runner status is overwritten.
  dotnet "$validator" verify "$project" "$pin" "$stage/post-inputs.json" > "$stage/post-inputs.out.log" 2> "$stage/post-inputs.err.log"
  post=$?
  (
    set -e
    cd "$project"
    sha256sum --check "$evidence/administrative/$role.source.sha256"
    sha256sum --check "$evidence/administrative/validator.sha256"
  ) > "$stage/source-check.log" 2>&1
  source_status=$?
  (
    set -e
    cd "$project"
    sha256sum --check "$evidence/administrative/$role.compiled.sha256"
  ) > "$stage/compiled-check.log" 2>&1
  compiled_status=$?
  set -e
  python3 -B - "$stage/outer.json" "$role" "$mode" "$started" "$native_outer" "$pre" "$post" "$source_status" "$compiled_status" <<'PY'
import datetime,json,pathlib,sys
path,role,mode,started,native,pre,post,source,compiled=sys.argv[1:]
value={"schema_version":1,"role":role,"mode":mode,"started_utc":started,
       "completed_utc":datetime.datetime.now(datetime.timezone.utc).isoformat(),
       "runner_exit_code":None if native=="null" else int(native),
       "pre_guard_exit_code":int(pre),"post_guard_exit_code":int(post),
       "source_check_exit_code":int(source),"compiled_check_exit_code":int(compiled),
       "scope":"Actual synchronous strict-runner outer exit; original runner owns, bounds, joins and drains its native process. All post-run guards execute even for a nonzero runner."}
with pathlib.Path(path).open("x",encoding="utf-8") as stream:
    json.dump(value,stream,indent=2);stream.write("\n")
PY
  local arguments=(audit "$project" "$pin" "$role" "$mode" "$stage/outer.json")
  if [[ -n "$comparison" ]]; then arguments+=("$comparison"); fi
  arguments+=("$stage/audit.json")
  dotnet "$validator" "${arguments[@]}" > "$stage/audit.out.log" 2> "$stage/audit.err.log"
  cat "$stage/audit.out.log"
}
run_one baseline cliff-startup-fallback
run_one candidate cliff-startup-fallback "$evidence/baseline-cliff-startup-fallback/audit.json"
run_one candidate cliff-refresh-lifetime
