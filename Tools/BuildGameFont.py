"""Rebuild the bundled UI font: python Tools/BuildGameFont.py path/to/NotoSansSC.ttf"""
import json
import sys
from pathlib import Path

root = Path(__file__).resolve().parents[1]
sys.path.append(str(root / "Logs/fontlib"))
from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont

assets = root / "Assets"
font = TTFont(sys.argv[1])
chars = set(map(chr, range(32, 127)))
for path in (assets / "Scripts").rglob("*.cs"):
    chars.update(path.read_text(encoding="utf-8-sig"))
data = json.loads((assets / "Configs/Resources/Battle.json").read_text(encoding="utf-8-sig"))
chars.update(json.dumps(data, ensure_ascii=False))
chars.update("余烬小屋")
chars = {c for c in chars if c.isprintable() and c != "\ufeff"}
missing = sorted(c for c in chars if ord(c) not in font.getBestCmap())
if missing:
    raise ValueError("Unsupported characters: " + "".join(missing))
builder = subset.Subsetter()
builder.populate(text="".join(sorted(chars)))
builder.subset(font)
instantiateVariableFont(font, {"wght": 500}, inplace=True)
out = assets / "Art/Resources/Home/GameUI.ttf"
font.save(out)
saved = TTFont(out)
assert "fvar" not in saved and all(ord(c) in saved.getBestCmap() for c in chars)
print(len(chars), "characters verified,", out.stat().st_size, "bytes")
