"""Executed inside relocated GDB; never starts or attaches an inferior."""
import ctypes
import encodings
import gdb
import hashlib
import json
import lzma
import os
from pathlib import Path
import ssl
import sys
import zlib
import gdb.printing
import gdb.unwinder

root = Path(gdb.parameter("data-directory")).resolve().parents[1]
assert sys.version_info[:2] == (3, 12), "Wrong embedded Python version"
assert Path(sys.prefix).resolve() == root, "Python prefix did not relocate"
assert Path(sys.exec_prefix).resolve() == root, "Python exec prefix did not relocate"
assert gdb.selected_inferior().pid == 0, "Self-test must not start an inferior"
assert gdb.parameter("python ignore-environment") is True
for module in (encodings, json, hashlib, ctypes, ssl, lzma, zlib, gdb.printing, gdb.unwinder):
    location = getattr(module, "__file__", None)
    if location:
        assert Path(location).resolve().is_relative_to(root), "Module escaped private prefix: " + module.__name__

# These deliberately unusable Python/library locations were supplied by the
# packager. GDB must ignore them for its own Python, but retain them verbatim
# in the not-yet-started inferior's environment. Values are never printed.
for name in ("LD_LIBRARY_PATH", "PYTHONHOME", "PYTHONPATH", "PATH"):
    value = os.environ.get(name)
    assert value is not None
    actual = gdb.execute("show environment " + name, to_string=True)
    assert actual.rstrip("\n") == name + " = " + value, "Inferior environment changed: " + name

glibc_names = {
    "libc.so.6", "libm.so.6", "libmvec.so.1", "libdl.so.2", "libpthread.so.0",
    "librt.so.1", "libresolv.so.2", "libanl.so.1", "libutil.so.1",
    "libBrokenLocale.so.1", "libthread_db.so.1", "ld-linux-x86-64.so.2",
    "libnss_files.so.2", "libnss_dns.so.2", "libnss_compat.so.2", "libnss_hesiod.so.2",
}
external = []
for line in Path("/proc/self/maps").read_text().splitlines():
    fields = line.split(None, 5)
    if len(fields) != 6 or not fields[5].startswith("/"):
        continue
    mapped = Path(fields[5].removesuffix(" (deleted)")).resolve()
    if ".so" in mapped.name and not mapped.is_relative_to(root):
        if mapped.name not in glibc_names and not mapped.name.startswith("ld-linux-"):
            external.append(str(mapped))
assert not external, "A non-glibc dependency escaped the bundle: " + ", ".join(sorted(set(external)))
print("DEBUGGER_TOOLS_SELFTEST " + json.dumps({
    "passed": True, "gdb": gdb.VERSION, "python": sys.version.split()[0],
    "private_python_prefix": True, "private_non_glibc_libraries": True,
    "inferior_environment_sentinels_preserved": True, "inferior_started": False,
}))
