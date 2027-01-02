from pathlib import Path
import json, zipfile, sys
work=Path(__file__).resolve().parents[2]/'Builds/AsyncTrial'
if len(sys.argv)>1: work=work.with_name(f'AsyncTrial-{int(sys.argv[1]):03d}')
name=json.loads((work/'summary.json').read_text(encoding='utf8'))['id']
release=work/'Distribution'/name
out=work/('PatternSanctuary-AB-'+name+'.zip')
with zipfile.ZipFile(out,'w') as z:
    for p in release.rglob('*'):
        if p.is_file() and '.symbols.unityweb' not in p.name:
            z.write(p,p.relative_to(release))
    for item in ['summary.json','sizes.csv','包体报告.md']:
        z.write(work/item,item)
    if (work/'delta.json').exists():
        for item in ['delta.json','delta.csv','更新对比.md']:
            z.write(work/item,item)
with zipfile.ZipFile(out) as z:
    if z.testzip(): raise ValueError('ZIP verification failed')
print(out,out.stat().st_size)
