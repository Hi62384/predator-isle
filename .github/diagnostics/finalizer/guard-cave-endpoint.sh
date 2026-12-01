#!/usr/bin/env bash
# Read-only exact source guard for the isolated endpoint diagnostic.
# Game/native acceptance remains in the pinned C# strict runner and controller.
set -euo pipefail
export LC_ALL=C
if test "$#" -ne 2; then
  printf '%s\n' 'usage: guard-cave-endpoint.sh TARGET before|after' >&2
  exit 2
fi
target=$(realpath -e -- "$1")
phase=$2
case "$phase" in before|after) ;; *) printf '%s\n' 'Unknown guard phase.' >&2; exit 2 ;; esac
test "$(git -C "$target" rev-parse --show-toplevel)" = "$target"
test "$(git -C "$target" rev-parse HEAD)" = d222ebe6b6aa3db531c5f249e13c26a6a14044e6
test "$(git -C "$target" rev-parse HEAD^{tree})" = 9ea51d6ac1970c3a5589f7f3b8f7c2fe834fc325
test ! -e "$target/override.cfg"
test ! -L "$target/override.cfg"
printf '%s\n' "phase=$phase" 'source_commit=d222ebe6b6aa3db531c5f249e13c26a6a14044e6' 'source_tree=9ea51d6ac1970c3a5589f7f3b8f7c2fe834fc325'
while read -r expected relative; do
  test -f "$target/$relative"
  test ! -L "$target/$relative"
  actual=$(git -C "$target" hash-object -- "$relative")
  printf '%s %s\n' "$actual" "$relative"
  test "$actual" = "$expected"
done <<'BLOBS'
a640d3d8f1482360f661963d0f947aaf9e0c89bc tools/csharp/CaveEndpointSettlementOracle.cs
3685cbe6a3fe83b71e704fce6a775cc89099db06 tools/csharp/CaveEndpointSettlementCheck.cs
28f90e87434a7079a86b59168c6b77d59492a9f7 tools/csharp/TerrainStopSettlementCheck.cs
423cd70bda43eca538ec5e2772c4fa5e1b16721d tools/csharp/MigrationChecks.cs
2a73fbde46a9bbf51ada86fa38b8b571aa62ae0f tools/csharp-runner/Program.cs
566ecc53ed416c84d9225e3a92ee4e4dea81e98d tools/csharp/NativeFinalizerRuntimeReceipt.cs
BLOBS
expected_untracked=$(printf '%s\n' tools/csharp/CaveEndpointSettlementCheck.cs tools/csharp/CaveEndpointSettlementOracle.cs tools/csharp/NativeFinalizerRuntimeReceipt.cs)
actual_untracked=$(git -C "$target" ls-files --others --exclude-standard -- '*.cs' '*.csproj')
printf 'untracked_compiled_inputs:\n%s\n' "$actual_untracked"
test "$actual_untracked" = "$expected_untracked"
test -f "$target/NuGet.Config"
test ! -L "$target/NuGet.Config"
printf '%s  %s\n' 33aa39ee926a9e2651ae39549df08dddc8e43d11896cf14d0465bc869d56b4c2 "$target/NuGet.Config" | sha256sum --check -
paths=( .
  ':(exclude,literal)NuGet.Config'
  ':(exclude,literal)tools/csharp/TerrainStopSettlementCheck.cs'
  ':(exclude,literal)tools/csharp/MigrationChecks.cs'
  ':(exclude,literal)tools/csharp-runner/Program.cs'
)
if test "$phase" = after; then
  # Only this fixed mode's semantic output and the existing runner report.
  # No generated-output exclusion applies before native execution/import.
  paths+=(
    ':(exclude,literal)data/csharp_check_live-cave-stop-settlement_latest.json'
    ':(exclude,literal)data/csharp_runner_latest.json'
  )
fi
git -C "$target" diff --exit-code --name-only HEAD -- "${paths[@]}"
printf '%s\n' 'source_guard=pass' 'scope=Exact tracked d222 inputs except pinned overlays/public restore policy; exactly three admitted untracked C# inputs. Native before/after input inventories and compiled hashes are checked separately.'
