import tempfile
import unittest
from pathlib import Path

import release
from PIL import Image


class ReleaseTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.project = Path(temp.name)
        art = self.project / release.ART
        art.mkdir(parents=True)
        self.image = art / "Icon.png"
        Image.new("RGBA", (16, 16), "red").save(self.image)
        self.meta = art / "Icon.png.meta"
        self.meta.write_text("""fileFormatVersion: 2
guid: abcd1234
TextureImporter:
  spriteMode: 0
  maxTextureSize: 2048
  textureType: 0
  nPOTScale: 0
  sRGBTexture: 1
  isReadable: 0
  alphaUsage: 1
  enableMipMap: 0
  filterMode: 1
  wrapU: 1
  wrapV: 1
  aniso: 1
""")
        self.script = self.project / "Assets/Scripts/Test.cs"
        self.script.parent.mkdir()
        self.script.write_text('Resources.Load<Texture2D>("Icon")')

    def test_lossless_copy(self):
        data = self.image.read_bytes()
        release.stage(self.project, True)
        self.assertEqual(data, self.image.with_suffix(".bytes").read_bytes())
        self.assertFalse(self.image.exists())
        self.assertFalse(self.meta.exists())
        self.assertEqual(self.script.read_text(), 'ReleaseArt.Load("Icon")')

    def test_serialized_reference(self):
        (self.project / "Assets/test.scene").write_text("m_Texture: {guid: abcd1234}")
        self.assertEqual(release.stage(self.project, False)[0]["reason"], "serialized reference")
        self.assertTrue(self.image.exists() and self.meta.exists())

    def test_sprite(self):
        self.meta.write_text(self.meta.read_text().replace("spriteMode: 0", "spriteMode: 2"))
        self.assertEqual(release.stage(self.project, False)[0]["method"], "native")

    def test_duplicate(self):
        self.image.with_suffix(".bytes").write_bytes(b"keep")
        with self.assertRaisesRegex(ValueError, "ambiguous"):
            release.stage(self.project, True)

    def test_missing(self):
        self.script.write_text('Resources.Load<Texture2D>("Gone")')
        with self.assertRaisesRegex(ValueError, "Gone"):
            release.stage(self.project, True)

    def test_visible_error(self):
        a = Image.new("RGBA", (1, 1), (255, 0, 0, 0))
        b = Image.new("RGBA", (1, 1), (0, 0, 0, 0))
        self.assertEqual(release.errors(a, b), (0, 0))
        b.putpixel((0, 0), (0, 0, 0, 66))
        self.assertEqual(release.errors(a, b), (33, 66))


if __name__ == "__main__":
    unittest.main()
