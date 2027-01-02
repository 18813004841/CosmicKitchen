"""Measure comparable local payload bytes, then archive the unmodified game and its data."""
import hashlib, json, zipfile
from pathlib import Path

root=Path(__file__).resolve().parents[2]/'Builds'
work=root/'DeepLocal'
export=work/'Export'
def measure(folder,local):
    game=folder/'minigame'
    kit=json.loads((game/'wx-game-kit/config.json').read_text(encoding='utf-8-sig'))
    launch=kit['launch']['data']
    file=launch['fileMD5']+'.data.bin'
    data=(folder/('webgl' if local else 'wxgame/PatternSanctuary'))/file
    if data.stat().st_size!=launch['fileSize'] or launch['isCompressed']:
        raise ValueError('Data mismatch')
    conf=json.loads((game/'project.config.json').read_text(encoding='utf-8-sig'))
    rules=conf['packOptions']['ignore']
    packages=json.loads((game/'game.json').read_text(encoding='utf-8-sig'))['subpackages']
    sizes={'main':0,**{p['name']:0 for p in packages}}
    for path in game.rglob('*'):
        if not path.is_file(): continue
        rel=path.relative_to(game).as_posix()
        if any((r['type']=='suffix' and rel.endswith(r['value'])) or
               (r['type']=='folder' and rel.startswith(r['value']+'/')) for r in rules): continue
        group=next((p['name'] for p in packages if rel.startswith(p['root'])),'main')
        sizes[group]+=path.stat().st_size
    sizes['data']=data.stat().st_size
    sizes['total']=sum(sizes.values())
    return sizes,data

old,_=measure(root/'Releases/1.0.0_012',False)
new,data=measure(export,True)
info=dict(build012=old,local=new,savedBytes=old['total']-new['total'],
          localDataSHA256=hashlib.sha256(data.read_bytes()).hexdigest(),
          verifiedWebP=len(json.loads((work/'decoded.json').read_text())),
          uploaded=False)
print(json.dumps(info,indent=2))
(work/'sizes.json').write_text(json.dumps(info,indent=2))
dest=work/'PatternSanctuary-LocalLossless.zip'
with zipfile.ZipFile(dest,'x',compression=zipfile.ZIP_STORED) as z:
    for p in sorted((export/'minigame').rglob('*')):
        if p.is_file() and not p.name.endswith(('.symbols.unityweb','.symbols.unityweb.br')):
            z.write(p,p.relative_to(export))
    z.write(data,'wxgame/PatternSanctuary/'+data.name)
    for name in ['sizes.json','report.json','decoded.json']:
        z.write(work/name,name)
    z.write(export/'version.txt','version.txt')
with zipfile.ZipFile(dest) as z:
    if z.testzip() is not None: raise ValueError('Invalid ZIP')
    assert z.getinfo('wxgame/PatternSanctuary/'+data.name).file_size==new['data']
