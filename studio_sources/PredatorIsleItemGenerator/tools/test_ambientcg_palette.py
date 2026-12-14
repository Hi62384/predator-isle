#!/usr/bin/env python3
"""Offline regressions for the actual ambientCG installer, no network required."""
import io
import pathlib
import tempfile
import unittest
import zipfile
from unittest.mock import patch
from PIL import Image
import fetch_ambientcg_palette as installer

HDR = b"#?RADIANCE\nFORMAT=32-bit_rle_rgbe\n\n-Y 1024 +X 2048\n"
EXR = b"\x76\x2f\x31\x01\x02\x00\x00\x00"

def jpeg(size):
    out = io.BytesIO()
    Image.new("RGB", size, (128, 130, 252)).save(out, "JPEG")
    return out.getvalue()

def archive(entries):
    out = io.BytesIO()
    with zipfile.ZipFile(out, "w") as z:
        for name, payload in entries.items():
            z.writestr(name, payload)
    return out.getvalue()

class InstallerTests(unittest.TestCase):
    def test_rectangular_matching_maps(self):
        data = jpeg((1128, 2072))
        maps = {r: data for r in installer.REQUIRED}
        self.assertEqual(installer.check_map_set(maps, True), (1128, 2072))
        with self.assertRaises(ValueError):
            installer.check_map_set(maps)
        maps["NormalGL"] = jpeg((1130, 2072))
        with self.assertRaisesRegex(ValueError, "identical dimensions"):
            installer.check_map_set(maps, True)

    def test_invalid_and_oversized_images(self):
        for data in [jpeg((256, 256)), jpeg((4096, 512)), b"not JPEG"]:
            with self.assertRaises((ValueError, OSError)):
                installer.checked_image(data, True)

    def test_rectangular_download_and_verify(self):
        maps = {f"Bark001_2K-JPG_{r}.jpg": jpeg((1128, 2072)) for r in installer.REQUIRED}
        payload = archive(maps)
        with tempfile.TemporaryDirectory() as d, patch.object(installer, "ROOT", pathlib.Path(d)):
            with patch.object(installer, "download", side_effect=lambda name, dest: dest.write_bytes(payload)):
                result = installer.install_surface("Bark001", {"rectangular": True})
            self.assertEqual(result["dimensions"], [1128, 2072])
            self.assertEqual(result["files"], installer.install_surface("Bark001", {"rectangular": True}, True)["files"])
            (pathlib.Path(d) / "Bark001" / "Bark001_2K-JPG_NormalGL.jpg").write_bytes(jpeg((1200, 2072)))
            with self.assertRaisesRegex(ValueError, "identical dimensions"):
                installer.install_surface("Bark001", {"rectangular": True}, True)

    def test_unclipped_exr_preferred_over_clipped_hdr(self):
        payload = archive({"sky/Day_2K-Unclipped.exr": EXR, "Day_2K-Clipped.hdr": HDR, "Day_2K-Tonemapped.jpg": b"preview", "scene.tres": b"ignored"})
        with zipfile.ZipFile(io.BytesIO(payload)) as z:
            name, ext, data = installer.select_panorama(z)
        self.assertEqual((name, ext, data), ("sky/Day_2K-Unclipped.exr", ".exr", EXR))

    def test_hdr_preferred_when_both_encodings_are_unclipped(self):
        with zipfile.ZipFile(io.BytesIO(archive({"Sky_Unclipped.hdr": HDR, "Sky_Unclipped.exr": EXR}))) as z:
            self.assertEqual(installer.select_panorama(z)[1], ".hdr")

    def test_rejects_preview_ambiguity_wrong_signature(self):
        for entries in [{"sky_tonemapped.hdr": HDR}, {"one.hdr": HDR, "two.hdr": HDR}, {"sky.exr": HDR}, {"sky_preview.exr": EXR}]:
            with self.subTest(entries=entries):
                with zipfile.ZipFile(io.BytesIO(archive(entries))) as z:
                    with self.assertRaises(ValueError):
                        installer.select_panorama(z)

    def test_exr_download_and_verify(self):
        payload = archive({"DayEnvironmentHDRI025_2K-Unclipped.exr": EXR})
        with tempfile.TemporaryDirectory() as d, patch.object(installer, "ROOT", pathlib.Path(d)):
            spec = {"asset": "DayEnvironmentHDRI025", "format": "2K"}
            with patch.object(installer, "download", side_effect=lambda name, dest: dest.write_bytes(payload)):
                result = installer.install_hdri(spec)
            self.assertEqual(result["file"], "Environment.exr")
            self.assertEqual(result["sha256"], installer.install_hdri(spec, True)["sha256"])
            self.assertFalse((pathlib.Path(d) / spec["asset"] / "Environment.hdr").exists())

if __name__ == "__main__":
    unittest.main()
