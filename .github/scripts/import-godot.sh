#!/usr/bin/env bash
# Import committed runtime assets without requiring optional Blender authoring
# tools. Godot 4.6.1 --editor ignores override.cfg, so scope the setting to the
# actual project file and restore its exact bytes before returning to CI.
set -euo pipefail

if [[ $# -ne 3 ]]; then
  echo 'Usage: import-godot.sh ENGINE PROJECT COMBINED_LOG' >&2
  exit 2
fi
engine=$(realpath -- "$1")
project=$(cd -- "$2" && pwd -P)
log=$(realpath -m -- "$3")
engine_log="${log%.log}.engine.log"
restore_log="${log%.log}.project.log"
project_file="$project/project.godot"
test -x "$engine"
test -f "$project_file"
if [[ -e "$project/override.cfg" ]]; then
  echo 'Unexpected project override before authoring import.' >&2
  exit 1
fi
mkdir -p -- "$(dirname -- "$log")"
backup=$(mktemp "${TMPDIR:-/tmp}/predator-isle-import.XXXXXXXX")
if ! cp -p -- "$project_file" "$backup"; then
  rm -f -- "$backup"
  exit 1
fi
original_sha=$(sha256sum -- "$backup")
original_sha=${original_sha%% *}

restore_project() {
  local status=$?
  trap - EXIT INT TERM
  # A failed restoration must fail the step and preserve the original backup.
  # Do not let an earlier engine/log error bypass this cleanup.
  if cp -p -- "$backup" "$project_file"; then
    local restored_sha
    restored_sha=$(sha256sum -- "$project_file") || status=1
    restored_sha=${restored_sha%% *}
    if ! printf 'project.godot original SHA256=%s; restored SHA256=%s\n' \
        "$original_sha" "$restored_sha" > "$restore_log"; then
      status=1
    fi
    if [[ "$restored_sha" == "$original_sha" ]]; then
      rm -f -- "$backup" || status=1
    else
      echo "Authoring import did not restore project.godot; original retained at $backup" >&2
      status=1
    fi
  else
    echo "Could not restore project.godot; original retained at $backup" >&2
    status=1
  fi
  exit "$status"
}
trap restore_project EXIT
trap 'exit 130' INT
trap 'exit 143' TERM

# The parser applies later sections/settings in order. The committed GLBs are
# used at runtime; optional models/animals/*.blend files are authoring sources.
printf '\n[filesystem]\nimport/blender/enabled=false\n' >> "$project_file"
rm -f -- "$log" "$engine_log" "$restore_log"
run_import() {
  engine_status=0
  if "$engine" --headless --editor --path "$project" --import --quit \
      --log-file "$engine_log" > "$log" 2>&1; then
    :
  else
    engine_status=$?
  fi
  cat -- "$log"
}
import_errors() {
  awk '
    /ERROR:|Assertion failed|Parse Error/ {
      line = $0
      sub(/^[[:space:]]+/, "", line)
      sub(/[[:space:]]+$/, "", line)
      if (line != "ERROR: Failed to read the root certificate store.")
        print line
    }
  ' "$log" "$engine_log"
}
run_import
if [[ "$engine_status" -eq 0 && -s "$engine_log" ]]; then
  errors=$(import_errors)
  # Godot 4.6.1 occasionally tears down the export-platform registry while
  # the editor import is still finalizing. Retry ONLY this exact transient
  # diagnostic, once, and require a clean second import. Do not suppress it
  # or retry arbitrary script, runtime, or import errors.
  transient='ERROR: EditorSettings not instantiated yet when getting setting "export/android/android_sdk_path".'
  if [[ -n "$errors" ]] && [[ -z "$(printf '%s\n' "$errors" | grep -Fvx -- "$transient" || true)" ]]; then
    mv -- "$log" "${log%.log}.first-attempt.log"
    mv -- "$engine_log" "${log%.log}.first-attempt.engine.log"
    echo 'Retrying one exact transient Android editor-settings teardown error.'
    run_import
  fi
fi
if [[ "$engine_status" -ne 0 ]]; then
  echo "Godot import exited with code $engine_status." >&2
  exit "$engine_status"
fi
if [[ ! -s "$engine_log" ]]; then
  echo "Godot import produced no engine log: $engine_log" >&2
  exit 1
fi
errors=$(import_errors)
if [[ -n "$errors" ]]; then
  printf 'Godot import errors:\n%s\n' "$errors" >&2
  exit 1
fi
