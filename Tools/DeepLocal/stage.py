"""Prepare a disposable local build only. Never call release or upload workflows."""
import concurrent.futures, hashlib, io, json, os, re, shutil, subprocess, sys, tarfile
from pathlib import Path
from PIL import Image

tools = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(tools))
import release

root = tools.parent
work = root / 'Builds' / ('AsyncTrial' if '--bundles' in sys.argv else 'DeepLocal')
if '--bundles' in sys.argv and len(sys.argv)>3:
    work=work.with_name(f'AsyncTrial-{int(sys.argv[3]):03d}')
project = work / 'Game'
assets = project / 'Assets'
art = project / release.ART
lib = work / 'libwebp-1.6.0'
sdk = Path(os.environ.get('PS_WX_SDK') or root / 'Builds/WXBuild/SDK')
ems = Path(sys.argv[1]).parent / 'Data/PlaybackEngines/WeixinMiniGameSupport/BuildTools/Emscripten'
archive = root/'Builds/DeepLocal/libwebp-1.6.0.tar.gz'
work.mkdir(exist_ok=True)
if hashlib.sha256(archive.read_bytes()).hexdigest() != 'e4ab7009bf0629fd11982d4c2aa83964cf244cffba7347ecd39019a9e38c4564':
    raise ValueError('Unexpected libwebp archive')
if not lib.exists():
    with tarfile.open(archive) as package:
        package.extractall(work, filter='data')
if any((work/name).exists() for name in ('Game','Export','report.json')):
    raise FileExistsError('Use a fresh Builds/DeepLocal directory to avoid stale assets')

def decoder():
    plugin = assets/'Plugins/libpsdecode.a'
    sources = list((lib/'src/dec').glob('*.c'))
    for folder in ['dsp','utils']:
        d = lib/'src'/folder
        sources.extend(d/name for name in re.findall(r'^COMMON_SOURCES \+= (\w+\.c)$',
            (d/'Makefile.am').read_text(), re.M))
    out = work/'obj'
    out.mkdir(exist_ok=True)
    subprocess.run([ems/'llvm/clang.exe','--target=wasm32-unknown-emscripten',
        '--sysroot='+str(ems/'emscripten/cache/sysroot'),'-I'+str(lib),'-Oz',
        '-ffunction-sections','-fdata-sections','-c',*sources],cwd=out,check=True)
    subprocess.run([ems/'llvm/llvm-ar.exe','rcs',plugin,*[out/(s.stem+'.o') for s in sources]],check=True)
    meta=(sdk/'Runtime/Plugins/libemscriptenglx_2021.a.meta').read_text()
    meta=re.sub('guid: .*','guid: d3bc0402caca4ff2a4619f5849360d89',meta)
    meta=meta.replace('WeixinMiniGame: WeixinMiniGame\n    second:\n      enabled: 0',
                      'WeixinMiniGame: WeixinMiniGame\n    second:\n      enabled: 1')
    Path(str(plugin)+'.meta').write_text(meta)

def encode(row):
    key=row['key']
    if row['method']=='native': return
    path=art/(key+'.bytes')
    raw=path.read_bytes()
    im=Image.open(io.BytesIO(raw))
    if im.format!='PNG': return
    rgba=im.convert('RGBA')
    data=release.encode(rgba.transpose(Image.Transpose.FLIP_TOP_BOTTOM),'WEBP',
                        lossless=True,exact=True,method=4)
    if len(data)>=len(raw): return
    check=Image.open(io.BytesIO(data)).convert('RGBA').transpose(Image.Transpose.FLIP_TOP_BOTTOM)
    if check.size!=rgba.size or check.tobytes()!=rgba.tobytes(): raise ValueError(key)
    row.update(method='webp-exact',after=len(data))
    checkfile=work/'verify'/(key+'.png')
    checkfile.parent.mkdir(parents=True,exist_ok=True)
    checkfile.write_bytes(raw)
    path.write_bytes(data)

def verify_decoder():
    subprocess.run([ems/'llvm/wasm-ld.exe','--no-entry','--export=WebPDecodeRGBAInto',
        '--export=malloc','--export=free','--initial-memory=67108864','--allow-undefined',
        assets/'Plugins/libpsdecode.a','-L'+str(ems/'emscripten/cache/sysroot/lib/wasm32-emscripten'),
        '-ldlmalloc','-lc','-o',work/'check.wasm'],check=True)
    subprocess.run(['node',tools/'DeepLocal/verify.cjs'],cwd=work,check=True)
    hashes=json.loads((work/'decoded.json').read_text())
    if set(hashes)!={r['key'] for r in rows if r['method']=='webp-exact'}:
        raise ValueError('Incomplete WASM verification')
    for key,digest in hashes.items():
        im=Image.open(work/'verify'/(key+'.png')).convert('RGBA')
        if hashlib.sha256(im.transpose(Image.Transpose.FLIP_TOP_BOTTOM).tobytes()).hexdigest()!=digest:
            raise ValueError('WASM decode mismatch: '+key)
    print('WASM byte-exact:',len(hashes))

for part in ('Assets','Packages','ProjectSettings'):
    shutil.copytree(root/part,project/part)
shutil.copytree(sdk,project/'Packages/com.qq.weixin.minigame',ignore=shutil.ignore_patterns('.git'))
manifest=project/'Packages/manifest.json'
config=json.loads(manifest.read_text(encoding='utf-8-sig'))
config['dependencies']['com.qq.weixin.minigame']='file:com.qq.weixin.minigame'
manifest.write_text(json.dumps(config,indent=2))
with (assets/'csc.rsp').open('a') as f: f.write('\n-define:SANCTUARY_WECHAT_SDK\n')
(art/'WeChatBuildLabel.txt').write_text('LOCAL LOSSLESS',encoding='utf8')
decoder()
rows=release.stage(project,True,True,deep=True)
for name in ['ShelterMiniatures','ShelterIndustry','ShelterOrbit','Shelters']:
    src=assets/'Art/Home'/(name+'.png')
    key='LocalAtlas/'+name
    target=art/(key+'.bytes')
    target.parent.mkdir(exist_ok=True)
    shutil.copyfile(src,target)
    rows.append(dict(key=key,method='original',size=Image.open(src).size,
                     before=src.stat().st_size,after=src.stat().st_size))
with concurrent.futures.ThreadPoolExecutor(5) as pool:
    list(pool.map(encode,rows))
(work/'report.json').write_text(json.dumps(dict(files=rows),indent=2))
shutil.copyfile(assets/'Scripts/ReleaseArt.cs',work/'base.cs.txt')
verify_decoder()
here=tools/'DeepLocal'
code=(work/'base.cs.txt').read_text()
for row in rows:
    k=row['key']
    if k.startswith('LocalAtlas/'):
        code=code.replace('default:',f'case "{k}": return Decode(path, 1, 2, 1, 1, 1);\n            default:')
    if row['method']=='webp-exact':
        w,h=row['size']
        code,n=re.subn(r'(case "'+re.escape(k)+r'": return Decode\(path, [^;]+)\);',rf'\1, {w}, {h});',code)
        assert n==1,k
code=code.replace('int aniso)','int aniso, int w=0, int h=0)').replace('Texture2D(2, 2,','Texture2D(w==0?2:w, h==0?2:h,')
code=code.replace('texture.LoadImage(data.bytes, true)','Read(texture,path,data.bytes,w,h)')
methods=(here/'Read.cs.txt').read_text()
for name in ['EmberChest','ShelterDrops']:
    meta=(root/release.ART/'World'/(name+'.png.meta')).read_text()
    units=re.search(r'spritePixelsToUnits: (\d+)',meta)[1]
    methods+='    public static Sprite[] '+name+'() { var t=Load("World/'+name+'"); var result=new List<Sprite>();\n'
    for block in meta.split('      name: ')[1:]:
        label=block.splitlines()[0]
        nums=[re.search(r'^        '+fld+r': ([\d.]+)$',block,re.M)[1]+'f' for fld in ('x','y','width','height')]
        pivot=re.search(r'pivot: \{x: ([\d.]+), y: ([\d.]+)\}',block)
        methods+=f'        {{ var s=Sprite.Create(t,new Rect({",".join(nums)}),new Vector2({pivot[1]}f,{pivot[2]}f),{units}f,0,SpriteMeshType.FullRect); s.name="{label}"; result.Add(s); }}\n'
    methods+='        return result.ToArray(); }\n'
    for script in (assets/'Scripts/World').glob('ExpeditionLoot*.cs'):
        old='Resources.LoadAll<Sprite>("World/'+name+'")'
        src=script.read_text(encoding='utf8')
        if old in src: script.write_text(src.replace(old,'ReleaseArt.'+name+'()'),encoding='utf8')
(assets/'Scripts/ReleaseArt.cs').write_text(code.rstrip()[:-1]+methods+'}\n',encoding='utf8')
for dest,source in [('Scripts/LocalAtlas',here/'LocalAtlas.cs.txt'),('Editor/LocalScene',here/'LocalScene.cs.txt'),
                    ('Editor/ReleaseBuild',tools/'ReleaseBuild.cs.txt'),('Editor/WXExport',tools/'WXExport.cs')]:
    shutil.copyfile(source,assets/(dest+'.cs'))
