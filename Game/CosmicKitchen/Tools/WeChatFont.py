"""Build the WeChat UI font from the strings in the staged project."""
import json
import sys
from pathlib import Path

root = Path(__file__).resolve().parents[3]
sys.path.append(str(root / 'Builds/QualityPreview/tools'))
from fontTools import subset

assets = Path(sys.argv[1])
font = subset.load_font(str(Path(__file__).with_name('NotoSC.otf')), subset.Options())
chars = set(range(32, 127))
for folder in ('Scripts', 'Configs', 'Prefabs', 'Scenes'):
    for file in (assets / folder).rglob('*'):
        if file.suffix not in ('.cs', '.json', '.prefab', '.scene', '.txt', '.csv', '.unity'):
            continue
        text = file.read_text(encoding='utf-8-sig')
        if file.suffix == '.json':
            text = json.dumps(json.loads(text), ensure_ascii=False)
        chars.update(map(ord, text))

required = chars & set(font.getBestCmap())
missing = sorted(c for c in chars - required if 0x3400 <= c <= 0x9fff)
if missing:
    raise ValueError('Missing Chinese glyphs: ' + ''.join(map(chr, missing)))
worker = subset.Subsetter()
worker.populate(unicodes=required)
worker.subset(font)
out = assets / 'Art/Resources/NotoSC.otf'
font.save(str(out))
saved = subset.load_font(str(out), subset.Options())
if not required <= set(saved.getBestCmap()) or len(required) <= 95:
    raise ValueError('Invalid WeChat font subset')
print('WeChat font:', len(required), 'code points,', out.stat().st_size, 'bytes')
