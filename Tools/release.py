"""Prepare PatternSanctuary WebGL and WeChat build copies. See ReleaseArt.md."""
import argparse
import hashlib
import io
import json
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ART = Path("Assets/Art/Resources")
sys.path.append(str(ROOT / "Builds/ArtTools"))

import numpy as np
from PIL import Image

# CosmicKitchen art checks: compare visible pixels in premultiplied RGBA.
def encode(im, fmt, **options):
    buf = io.BytesIO()
    im.save(buf, fmt, **options)
    return buf.getvalue()


def errors(src, dst):
    if dst.size != src.size:
        raise ValueError("dimensions changed")
    total = count = peak = 0
    for y in range(0, src.height, 128):
        box = (0, y, src.width, min(y+128, src.height))
        a, b = [np.asarray(im.crop(box).convert("RGBA"), dtype=np.float32)
                for im in (src, dst)]
        mask = (a[:,:,3] > 0) | (b[:,:,3] > 0)
        for v in (a,b):
            v[:,:,:3] *= v[:,:,3:] / 255
        diff = a - b
        peak = max(peak, int(np.abs(diff[:,:,3]).max()))
        total += float(np.sum(diff[mask]**2, dtype=np.float64))
        count += int(mask.sum()) * 4
    return (total/max(count,1))**0.5, peak




def compress(raw, im, lossless):
    best, method, attempts = raw, "original", []
    if lossless or im.format != "PNG":
        return best, method, attempts
    packed = encode(im.convert("RGBA"), "PNG", compress_level=9)
    if len(packed) < len(best):
        best, method = packed, "png-lossless"
    levels = [80] if len(raw) > 80000 else []
    if len(best) > 18000 and im.mode in ("RGBA", "LA", "P"):
        levels.append(70)
    for level in levels:
        import imagequant
        try:
            quant = imagequant.quantize_pil_image(im.convert("RGBA"),
                dithering_level=.83, min_quality=level, max_quality=100)
        except RuntimeError as exc:
            if "quality" not in str(exc).lower():
                raise
            attempts.append(dict(level=level, rejected=str(exc)))
            continue
        data = encode(quant, "PNG", compress_level=8 if level == 80 else 9)
        rmse, alpha = errors(im, Image.open(io.BytesIO(data)))
        accepted = len(data) < len(best)*(1 if level == 80 else .96) and rmse < 6 and alpha < 65
        attempts.append(dict(level=level, bytes=len(data), rmse=rmse, maxAlpha=alpha, accepted=accepted))
        if accepted:
            return data, f"palette{level}", attempts
    return best, method, attempts


def native_reason(im, meta, refs):
    if meta["guid"] in refs:
        return "serialized reference"
    if meta["spriteMode"] or meta["textureType"]:
        return "sprite or special importer"
    if max(im.size) > meta["maxTextureSize"] or (
            meta["nPOTScale"] and any(n & (n-1) for n in im.size)):
        return "import resize"
    if meta["overridden"] or meta["isReadable"] or not meta["sRGBTexture"]:
        return "custom import"
    if not meta["alphaUsage"] and im.convert("RGBA").getchannel("A").getextrema()[0] < 255:
        return "ignored alpha"
    return None


def stage(project, lossless, wechat=False, *, deep=False):
    if deep and not (wechat and lossless):
        raise ValueError("Deep staging requires a lossless WeChat copy")
    assets = project / "Assets"
    refs = set()
    resources = {}
    for path in assets.rglob("*"):
        if "Resources" in path.parts and "Editor" not in path.parts and path.suffix != ".meta" and path.is_file():
            key = path.as_posix().rsplit("/Resources/", 1)[1].rsplit(".", 1)[0]
            resources.setdefault(key.casefold(), []).append(path)
        if path.suffix in {".asset", ".unity", ".scene", ".prefab", ".mat", ".anim", ".controller", ".meta"}:
            content = path.read_text(errors="ignore", encoding="utf8")
            if path.suffix == ".meta":
                content = re.sub(r"^guid: .*", "", content, flags=re.M)
            refs.update(re.findall(r"guid: ([a-zA-Z0-9+/=]+)", content))
    scripts = list((assets / "Scripts").rglob("*.cs"))
    call = "Resources.Load<Texture2D>("
    literals, dynamic = set(), set()
    runtime = []
    for path in scripts:
        source = path.read_text(encoding="utf8")
        runtime.append(source)
        if call in source:
            if 'Resources.Load<Texture2D>("World/City"+key)' in source:
                dynamic.update("World/City" + key for key in ("Surface", "Wrecks", "Debris"))
            literals.update(re.findall(re.escape(call) + r'"([^"]+)"\)', source))
            path.write_text(source.replace(call, "ReleaseArt.Load("), encoding="utf8")
    for key in sorted(literals | dynamic):
        matches = resources.get(key.casefold(), [])
        if len(matches) != 1:
            raise ValueError(f"Missing or ambiguous texture {key}: {matches}")
    cases, rows = [], []
    if deep:
        dynamic.update({"World/InkWrecks", "World/InkDebris", "World/EmberChest", "World/ShelterDrops"})
        dynamic.update("World/Arena" + str(i) for i in range(7))
    runtime = "\n".join(runtime)
    legacy = {"World/" + name for name in (
        "CitySurface", "CityWrecks", "CityDebris", "CityMaterials", "S1Floor", "S1Roof", "S1Wall")}
    art = project / ART
    for path in sorted(art.rglob("*")):
        if path.suffix.lower() not in (".png", ".jpg", ".jpeg"):
            continue
        key = path.relative_to(art).with_suffix("").as_posix()
        if len(resources[key.casefold()]) != 1:
            raise ValueError(f"Ambiguous resource {key}")
        raw = path.read_bytes()
        im = Image.open(io.BytesIO(raw))
        im.load()
        meta_path = Path(str(path)+".meta")
        text = meta_path.read_text(encoding="utf8")
        meta = {k: int(v) for k,v in re.findall(r"^ +([a-zA-Z]+): (-?\d+)$", text, re.M)}
        meta["guid"] = re.search(r"guid: ([a-zA-Z0-9+/=]+)", text)[1]
        meta["overridden"] = "overridden: 1" in text
        reason = native_reason(im, meta, refs)
        if wechat and (not lossless or deep) and key in legacy and reason in (None, "import resize"):
            # Only omit retired textures in the disposable copy. Keep them if
            # the old dynamic loader or a direct/serialized reference returns.
            prefix = "World/City" if key.startswith("World/City") else "World/S1"
            if key not in literals | dynamic and key not in runtime and f'"{prefix}"' not in runtime:
                path.unlink()
                meta_path.unlink()
                rows.append(dict(key=key, size=im.size, before=len(raw), after=0,
                                 method="native", reason="unused legacy map", attempts=[], oversized=False,
                                 source=path.relative_to(art).as_posix(), sha256=hashlib.sha256(raw).hexdigest()))
                continue
        if wechat and not lossless and not reason and re.fullmatch(r"World/Arena[0-6]", key):
            # Cap the native importer only in the WeChat copy, preserving aspect ratio.
            meta_path.write_text(re.sub(r"(?m)^( +maxTextureSize: )(\d+)$",
                lambda m: m[1] + str(min(1024, int(m[2]))), text), encoding="utf8")
            reason = "WeChat arena max 1024"
        if (deep and key in {"World/EmberChest", "World/ShelterDrops"}
                and reason == "sprite or special importer"):
            reason = None
        if not reason and key not in literals | dynamic and not key.startswith("SkillArt/"):
            reason = "review usage"
        if im.format == "PNG" and (raw[24] > 8 or im.n_frames != 1):
            reason = "unsupported PNG"
        if im.convert("RGBA").getchannel("A").getbbox() is None:
            raise ValueError(f"fully transparent: {key}")
        best, method, attempts = raw, "native", []
        if not reason:
            best, method, attempts = compress(raw, im, lossless or key in
                {"Home/HeroMasks", "Home/WorkbenchControls", "Home/Elements", "World/ShelterFrame"})
            output = path.with_suffix(".bytes")
            with output.open("xb") as f:
                f.write(best)
            with Image.open(output) as check:
                check.load()
                if check.size != im.size or (method == "png-lossless" and errors(im, check) != (0,0)):
                    raise ValueError(key)
            path.unlink()
            meta_path.unlink()
            args = ", ".join(str(meta[k]) for k in ("enableMipMap","filterMode","wrapU","wrapV","aniso"))
            cases.append(f'case "{key}": return Decode(path, {args});')
        rows.append(dict(key=key, source=path.relative_to(art).as_posix(),
                         size=im.size, before=len(raw), after=len(best), method=method,
                         sha256=hashlib.sha256(raw).hexdigest(), reason=reason, attempts=attempts,
                         oversized=max(im.size)>2048))
        print(key, reason or method, flush=True)
    template = (ROOT/"Tools/ReleaseArt.cs.txt").read_text(encoding="utf8")
    (assets/"Scripts/ReleaseArt.cs").write_text(template.replace("// CASES", "\n            ".join(cases)), encoding="utf8")
    return rows


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--lossless", action="store_true")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--editor", type=Path, help="Tuanjie.exe to build WebGL after staging")
    mode.add_argument("--wechat", action="store_true", help="Called by BuildWeChat.ps1 under the build lock")
    args = parser.parse_args()
    if args.wechat:
        batch = ROOT/"Builds/Optimization/WXOptimized"
        project = batch/"PatternSanctuary"
        if project.resolve() != project or (batch/"generated-stage").read_text(encoding="utf-8-sig").strip() != "Disposable WeChat build inputs":
            parser.error("Expected the disposable WeChat project")
        parts = ("Assets",)
    else:
        parent = ROOT/"Builds/Release"
        parent.mkdir(exist_ok=True, parents=True)
        batch = Path(tempfile.mkdtemp(dir=parent))
        project = batch/"Game"
        parts = ("Assets", "Packages", "ProjectSettings")
    print(batch, flush=True)
    for part in parts:
        shutil.copytree(ROOT/part, project/part)
    rows = stage(project, args.lossless, args.wechat)
    shutil.copyfile(ROOT/"Tools/ReleaseBuild.cs.txt", project/"Assets/Editor/ReleaseBuild.cs")
    report = dict(files=rows, before=sum(r["before"] for r in rows), after=sum(r["after"] for r in rows))
    (batch/"report.json").write_text(json.dumps(report, indent=2), encoding="utf8")
    print(report["before"], "->", report["after"], flush=True)
    if args.editor:
        subprocess.run([args.editor, "-batchmode", "-nographics", "-quit", "-forgetProjectPath",
                        "-projectPath", project, "-buildTarget", "WebGL", "-executeMethod",
                        "ReleaseBuild.Run", "-logFile", batch/"build.log"], check=True)
        if not (batch/"WebGL/index.html").is_file():
            raise RuntimeError("WebGL build missing")


if __name__ == "__main__":
    main()

