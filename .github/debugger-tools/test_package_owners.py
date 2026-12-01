"""No package installation, debugger, compiler, or application execution."""
import unittest
from unittest.mock import patch
from types import SimpleNamespace
import package


class OwnershipTests(unittest.TestCase):
    def test_real_readline_diversion_precedes_exact_owner(self):
        path = "/usr/lib/x86_64-linux-gnu/libhistory.so.8.2"
        text = "\n".join((
            "diversion by libreadline8t64 from: /lib/x86_64-linux-gnu/libhistory.so.8",
            "diversion by libreadline8t64 to: /lib/x86_64-linux-gnu/libhistory.so.8.usr-is-merged",
            "libreadline8t64:amd64: " + path,
        ))
        names, diversions = package.ownership_lines(text, path)
        self.assertEqual(names, ["libreadline8t64:amd64"])
        self.assertEqual(len(diversions), 2)
        seen = []
        def installed(name):
            seen.append(name)
            return name
        result = package.resolve_owner([path], lambda _: (0, text), installed)
        self.assertEqual(result["package"], "libreadline8t64:amd64")
        self.assertEqual(seen, ["libreadline8t64:amd64"])

    def test_diversion_only_does_not_invent_ownership(self):
        path = "/lib/x86_64-linux-gnu/libhistory.so.8"
        for text in ("diversion by libreadline8t64 from: " + path,
                     "local diversion from: " + path):
            with self.subTest(text=text):
                with self.assertRaisesRegex(RuntimeError, "No genuine installed package"):
                    package.resolve_owner([path], lambda _: (0, text),
                        lambda _: self.fail("Diversion metadata must not become a package lookup"))

    def test_exact_usr_merge_alias_can_supply_owner(self):
        canonical = "/usr/lib/x86_64-linux-gnu/libexample.so.1"
        alias = "/lib/x86_64-linux-gnu/libexample.so.1"
        output = {canonical: "diversion by libexample1 from: " + canonical,
                  alias: "libexample1:amd64: " + alias}
        result = package.resolve_owner([canonical, alias], lambda path: (0, output[path]), lambda name: name)
        self.assertEqual(result["matched_path"], alias)
        self.assertEqual(len(result["queries"]), 2)

    def test_unrelated_or_malformed_record_never_matches(self):
        path = "/usr/bin/gdb"
        for text in ("gdb: /unrelated/gdb", "gdb source package: " + path,
                     "gdb;other: " + path, "dpkg-query: no path found matching pattern " + path):
            with self.subTest(text=text):
                with self.assertRaisesRegex(RuntimeError, "No genuine installed package"):
                    package.resolve_owner([path], lambda _: (0, text),
                        lambda _: self.fail("Invalid/nonexact owner record was trusted"))

    def test_missing_and_uninstalled_owners_fail_closed(self):
        path = "/usr/bin/gdb"
        for code, text in ((1, ""), (0, "gdb: " + path)):
            with self.subTest(code=code):
                with self.assertRaisesRegex(RuntimeError, "No genuine installed package"):
                    package.resolve_owner([path], lambda _: (code, text), lambda _: None)

    def test_multiple_genuine_owners_rejected_not_first_selected(self):
        path = "/usr/bin/gdb"
        with self.assertRaisesRegex(RuntimeError, "Ambiguous installed file ownership"):
            package.resolve_owner([path], lambda _: (0, "gdb, unrelated: " + path), lambda name: name)

    def test_duplicate_same_owner_is_unambiguous(self):
        path = "/usr/bin/gdb"
        result = package.resolve_owner([path], lambda _: (0, ("gdb: " + path + "\n") * 2), lambda name: name)
        self.assertEqual(result["package"], "gdb")

    def test_installed_package_identity_and_status_are_validated(self):
        for requested, output, accepted in (
            ("gdb", "gdb\tii ", "gdb"),
            ("libreadline8t64", "libreadline8t64:amd64\tii ", "libreadline8t64:amd64"),
            ("libreadline8t64:amd64", "libreadline8t64:amd64\tii ", "libreadline8t64:amd64"),
            ("gdb", "gdb\trc ", None), ("gdb", "gdb\tiF ", None), ("gdb", "gdb\tiiR", None),
            ("gdb", "other\tii ", None),
            ("libreadline8t64:amd64", "libreadline8t64:i386\tii ", None),
            ("gdb", "gdb\tii \nother\tii ", None),
        ):
            with self.subTest(requested=requested, output=output):
                with patch.object(package.subprocess, "run", return_value=SimpleNamespace(returncode=0, stdout=output)):
                    self.assertEqual(package.installed_package(requested), accepted)


if __name__ == "__main__":
    unittest.main(verbosity=2)
