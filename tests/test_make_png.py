import struct
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "tools"))

import make_png  # noqa: E402


class SolidPngTests(unittest.TestCase):
    def test_solid_png_has_signature_and_size(self):
        data = make_png.solid_png(64, 128, (255, 45, 85))
        self.assertTrue(data.startswith(b"\x89PNG\r\n\x1a\n"))
        # IHDR: length(4) type(4) width(4) height(4) ...
        self.assertEqual(data[12:16], b"IHDR")
        width, height = struct.unpack(">II", data[16:24])
        self.assertEqual((width, height), (64, 128))
        self.assertTrue(data.endswith(b"IEND\xaeB`\x82"))


if __name__ == "__main__":
    unittest.main()
