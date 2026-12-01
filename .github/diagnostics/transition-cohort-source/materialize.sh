#!/usr/bin/env bash
# Materialize only the exact seven preserved source/protocol files.
# No archive-provided program, binary, validator, transport, or native engine is executed.
set -euo pipefail
if [[ $# -ne 2 ]]; then
  echo 'Usage: materialize.sh PINNED_SOURCE_CHECKOUT FRESH_DESTINATION' >&2
  exit 2
fi
source_root=$(realpath -- "$1")
destination=$(realpath -m -- "$2")
test -d "$source_root"
test ! -e "$destination"
test "$(git -C "$source_root" rev-parse HEAD)" = d222ebe6b6aa3db531c5f249e13c26a6a14044e6
archive="$source_root/docs/terrain-repair/evidence/checkpoint13/performance-captures.tar.xz"
archive_manifest="$source_root/docs/terrain-repair/evidence/checkpoint13/performance-captures.manifest.json"
test -f "$archive" && test ! -L "$archive"
test -f "$archive_manifest" && test ! -L "$archive_manifest"
test "$(wc -c < "$archive")" -eq 3105760
printf '%s  %s\n' 375379d8617b11b3beeba94c59f32c7c7fa2c4b85fd329f84ff6aa57aa380046 "$archive" | sha256sum --check -
printf '%s  %s\n' f66ef7166a0cd84e5d573d3d6ed4e397f60f5081ff478b2ac766f580ecf999e8 "$archive_manifest" | sha256sum --check -
mkdir -p -- "$destination"
members=(
  'proposed-build37-cohort/aggregator/Program.cs'
  'proposed-build37-cohort/aggregator/CohortChecks.cs'
  'proposed-build37-cohort/aggregator/ThroughputCohort.csproj'
  'proposed-build37-cohort/aggregator/contract/ThroughputCapture.cs'
  'proposed-build37-cohort/plan-v2.json'
  'proposed-build37-cohort/manifest.json'
  'run-build37-cohort.py'
)
tar --extract --xz --file="$archive" --directory="$destination" \
  --no-same-owner --no-same-permissions --keep-old-files -- "${members[@]}"
for member in "${members[@]}"; do
  test -f "$destination/$member"
  test ! -L "$destination/$member"
  actual=$(realpath -- "$destination/$member")
  case "$actual" in "$destination/"*) ;; *) echo 'Extracted member escaped the fresh destination.' >&2; exit 1;; esac
done
test "$(find "$destination" -type f | wc -l)" -eq 7
test -z "$(find "$destination" -type l -print -quit)"
mkdir "$destination/receipt"
cat > "$destination/receipt/selected-files.sha256" <<'SHA256'
5086fdbe386d4d4119e865a5cd391cf3e82242d92c88ff7e8d68e11179f967a3  proposed-build37-cohort/aggregator/Program.cs
b134179e49ad05a26f90cb4876307c4f3adecfa13b141579f2d6996c50ef93cc  proposed-build37-cohort/aggregator/CohortChecks.cs
02d5047eb6c44b3011bdab3be04a5a508686a301e2e27f6046802b1db0d9db40  proposed-build37-cohort/aggregator/ThroughputCohort.csproj
02c586deeddc92a39a05d06c005d5958ba3ff1609be78df2b74d0752ffca6409  proposed-build37-cohort/aggregator/contract/ThroughputCapture.cs
052b8ddc1c772f75ffbbc901f8e478fcbd6337ac00203069f3f4676ca345cedc  proposed-build37-cohort/plan-v2.json
bb17522ca207a9125f7bc1f999eb9e33a00863f5b464633b60addb41eb47c577  proposed-build37-cohort/manifest.json
3d2cec6d92d2b2d5758e02698370c3236235319c27a0b756d8221f61a68f7eb7  run-build37-cohort.py
SHA256
(
  cd "$destination"
  sha256sum --check receipt/selected-files.sha256
)
sha256sum "$archive" > "$destination/receipt/archive.sha256"
sha256sum "$archive_manifest" > "$destination/receipt/archive-manifest.sha256"
git -C "$source_root" rev-parse HEAD HEAD^{tree} > "$destination/receipt/source-git.txt"
printf '%s\n' \
  'scope=source extraction only; no archived program, binary, or native engine executed' \
  'selected_files=7' \
  'selected_file_bytes=94509' \
  'archive_bytes=3105760' \
  'relay_maximum_bytes=131072' \
  'performance_samples=0' > "$destination/receipt/scope.txt"
relay="$destination/receipt/complete-source-relay.txt"
: > "$relay"
for member in "${members[@]}"; do
  printf '\n===== BEGIN %s =====\n' "$member" >> "$relay"
  printf 'Original bytes: %s\n' "$(wc -c < "$destination/$member")" >> "$relay"
  sha256sum "$destination/$member" >> "$relay"
  cat -- "$destination/$member" >> "$relay"
  printf '\n===== END %s =====\n' "$member" >> "$relay"
done
relay_bytes=$(wc -c < "$relay")
test "$relay_bytes" -le 131072
printf 'relay_actual_bytes=%s\n' "$relay_bytes" >> "$destination/receipt/scope.txt"
sha256sum "$relay" > "$destination/receipt/relay.sha256"
# Keep original complete files and the relay. Do not reinterpret any old result.
# Disable Actions command parsing while printing exact source strings.
token="transition_source_$(cat /proc/sys/kernel/random/uuid)"
printf '::stop-commands::%s\n' "$token"
trap 'printf "::%s::\n" "$token"' EXIT
cat -- "$relay"
printf '::%s::\n' "$token"
trap - EXIT
