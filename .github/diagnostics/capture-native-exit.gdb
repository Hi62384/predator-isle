set pagination off
set confirm off
set print thread-events off
set print frame-arguments none
set startup-with-shell off
set disable-randomization off
set debuginfod enabled off
# CoreCLR inject-activation signal on Linux/glibc; still delivered.
handle SIG34 nostop noprint pass
# CoreCLR can handle SIGSEGV. Capture the stop, then deliver the signal;
# only the final inferior status identifies an unhandled termination.
handle SIGSEGV SIGABRT SIGBUS SIGILL SIGFPE stop print pass
set $native_signal_snapshots = 0
catch signal SIGSEGV SIGABRT SIGBUS SIGILL SIGFPE
commands
  set $native_signal_snapshots = $native_signal_snapshots + 1
  printf "NATIVE_SIGNAL_SNAPSHOT number=%d thread=%d\n", $native_signal_snapshots, $_thread
  print $_siginfo
  info threads
  thread apply all -c bt 48
  info sharedlibrary
  info proc mappings
  if $native_signal_snapshots >= 8
    echo NATIVE_DIAGNOSTIC_INCOMPLETE signal snapshot limit reached; inferior will be terminated by debugger\n
    quit 125
  end
  continue
end
run
if $_isvoid($_exitcode) && $_isvoid($_exitsignal)
  echo NATIVE_DIAGNOSTIC_INCOMPLETE unexpected debugger stop; inferior did not terminate\n
  info threads
  thread apply all -c bt 48
  quit 126
end
if !$_isvoid($_exitcode)
  printf "NATIVE_DIAGNOSTIC_EXIT code=%d\n", $_exitcode
else
  printf "NATIVE_DIAGNOSTIC_SIGNAL signal=%d\n", $_exitsignal
end
