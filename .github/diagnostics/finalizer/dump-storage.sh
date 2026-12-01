#!/usr/bin/env bash
# Diagnostic storage orchestration only. C# verifies capacity/identity and
# authorizes release; this script never changes native acceptance.
set -euo pipefail
umask 077
test "$#" -eq 2
action=$1
test ! -L "$2"
test ! -L "${RUNNER_TEMP:?}/finalizer-dump-storage"
root=$(realpath -m -- "$2")
expected=$(realpath -m -- "${RUNNER_TEMP:?}/finalizer-dump-storage")
test "$root" = "$expected"
test ! -L "$root"
case "$action" in prepare|cleanup) ;; *) exit 2 ;; esac
runner_uid=$(id -u)
runner_gid=$(id -g)
test "$runner_uid" -ne 0

identity() {
  local role=$1 bytes=$2 image="$root/$1.img" ledger="$root/$1.loop"
  test -f "$image" && test ! -L "$image"
  test "$(stat --format=%s -- "$image")" -eq "$bytes"
  test "$(stat --format=%u:%g:%a -- "$image")" = 0:0:600
  test -f "$ledger" && test ! -L "$ledger"
  IFS= read -r current_loop < "$ledger"
  [[ "$current_loop" =~ ^/dev/loop[0-9]+$ ]]
  local sys="/sys/class/block/${current_loop##*/}"
  test "$(cat "$sys/loop/backing_file")" = "$image"
  test "$(cat "$sys/loop/offset")" -eq 0
  test "$(( $(cat "$sys/size") * 512 ))" -eq "$bytes"
}

if test "$action" = prepare; then
  test ! -e "$root"
  mkdir --mode=700 -- "$root"
  for role in control game; do
    if test "$role" = control; then bytes=268435456; sectors=1; else bytes=2147483648; sectors=8; fi
    image="$root/$role.img"
    mount_path="$root/$role"
    test ! -e "$image" && test ! -L "$image"
    # Reserve the exact bounded disk extent before any process can run.
    fallocate --length "$bytes" -- "$image"
    chmod 600 -- "$image"
    test "$(stat --format=%s -- "$image")" -eq "$bytes"
    mkfs.fat -F 32 -s "$sectors" "$image"
    sudo chown 0:0 -- "$image"
    mkdir --mode=700 -- "$mount_path"
    current_loop=$(sudo losetup --find --show --nooverlap "$image")
    [[ "$current_loop" =~ ^/dev/loop[0-9]+$ ]]
    # The ledger precedes mount. Partial setup is never silently forgotten.
    printf '%s\n' "$current_loop" > "$root/$role.loop"
    identity "$role" "$bytes"
    sudo mount -t vfat -o "nosuid,nodev,noexec,uid=$runner_uid,gid=$runner_gid,umask=0077" "$current_loop" "$mount_path"
    printf 'FINALIZER_STORAGE prepared role=%s backing=%s loop=%s maximum_bytes=%s mount=%s\n' "$role" "$image" "$current_loop" "$bytes" "$mount_path"
  done
else
  # The workflow invokes this only after the C# storage-release-check returns0.
  # Never force/lazy-unmount, detach a still-mounted device, or remove an image
  # when the exact loop association or completed ownership cannot be established.
  test -d "$root"
  for role in control game; do
    if test "$role" = control; then bytes=268435456; else bytes=2147483648; fi
    image="$root/$role.img"
    mount_path="$root/$role"
    ledger="$root/$role.loop"
    test ! -L "$image" && test ! -L "$mount_path" && test ! -L "$ledger"
    if test -f "$ledger"; then
      identity "$role" "$bytes"
      if mountpoint -q -- "$mount_path"; then
        mount_line=$(findmnt --noheadings --raw --mountpoint "$mount_path" --output SOURCE,FSTYPE)
        IFS=' ' read -r mounted_source mounted_type remainder <<< "$mount_line"
        test "$mounted_source" = "$current_loop"
        test "$mounted_type" = vfat
        test -z "${remainder:-}"
        sudo umount -- "$mount_path"
      fi
      remaining_mounts=$(awk -v source="$current_loop" '
        { for (i=7; i<=NF; i++) if ($i=="-" && $(i+2)==source) print $0 }
      ' /proc/self/mountinfo)
      test -z "$remaining_mounts"
      sudo losetup --detach "$current_loop"
      # losetup may request delayed device destruction on a busy device. Do not
      # delete the backing image unless the kernel no longer reports a binding.
      sys="/sys/class/block/${current_loop##*/}/loop/backing_file"
      if test -e "$sys"; then test -z "$(cat "$sys")"; fi
      sudo rm -- "$image"
      rm -- "$ledger"
      if test -d "$mount_path"; then rmdir -- "$mount_path"; fi
      printf 'FINALIZER_STORAGE released role=%s loop=%s\n' "$role" "$current_loop"
    else
      # Partial setup may leave a regular image before a loop was allocated.
      # An unrecorded association is retained for hosted-runner teardown.
      if test -e "$image"; then
        test -f "$image"
        associations=$(sudo losetup --list --associated "$image" --noheadings --output NAME)
        test -z "$associations"
        if test -d "$mount_path"; then
          if mountpoint -q -- "$mount_path"; then
            printf '%s\n' 'Unrecorded mounted storage; refusing cleanup.' >&2
            exit 1
          fi
        fi
        sudo rm -- "$image"
      fi
      if test -d "$mount_path"; then rmdir -- "$mount_path"; fi
      printf 'FINALIZER_STORAGE no_completed_loop role=%s\n' "$role"
    fi
  done
  rmdir -- "$root"
fi
