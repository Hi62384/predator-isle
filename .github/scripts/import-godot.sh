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
rm -f -- "$restore_log" "$log.attempt1.log" "$engine_log.attempt1.log"

# Retry exactly one transient editor initialization race, never a failed
# resource import, parser error, shader error or arbitrary process crash.
# Keep both logs and apply the same strict validation to the second attempt.
run_import() {
  rm -f -- "$log" "$engine_log"
  # --import already exits after editor initialization and imports finish.
  # An additional immediate --quit can race editor settings initialization,
  # particularly when the second attempt has a warm import cache.
  if "$engine" --headless --editor --path "$project" --import \
      --log-file "$engine_log" > "$log" 2>&1; then
    engine_status=0
  else
    engine_status=$?
  fi
  cat -- "$log"
}
collect_errors() {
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
  errors=$(collect_errors)
  android_race='ERROR: EditorSettings not instantiated yet when getting setting "export/android/android_sdk_path".'
  if [[ -n "$errors" ]] && [[ -z "$(printf '%s\n' "$errors" | grep -Fxv -- "$android_race")" ]]; then
    echo 'Retrying one successful-exit import affected only by the Android EditorSettings initialization race.'
    cp -- "$log" "$log.attempt1.log"
    cp -- "$engine_log" "$engine_log.attempt1.log"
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
errors=$(collect_errors)
if [[ -n "$errors" ]]; then
  printf 'Godot import errors:\n%s\n' "$errors" >&2
  exit 1
fi
