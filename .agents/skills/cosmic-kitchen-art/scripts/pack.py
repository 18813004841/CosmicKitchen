"""WebGL art candidates for Cosmic Kitchen. Run from any directory."""
import argparse
import hashlib
import io
import json
import sys
import tempfile
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[4]
GAME = ROOT / "Game/CosmicKitchen"
ART = GAME / "Assets/Art/Resources"
COVER = GAME / "Tools/WebGL/KitchenCrew.png"
sys.path.append(str(ROOT / "Builds/QualityPreview/tools"))
try:
    import imagequant
except ImportError:
    imagequant = None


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


def process(path, folder, lossless):
    cover = path == COVER
    rel = "KitchenCrew.png" if cover else path.relative_to(ART).as_posix()
    out = "WebGL/cover.webp" if cover else "Resources/"+rel+".bytes"
    raw = path.read_bytes()
    im = Image.open(io.BytesIO(raw))
    if im.format != "PNG" or im.n_frames != 1 or raw[24] > 8:
        raise ValueError(f"{rel}: expected static 8-bit or indexed PNG")
    im.load()
    warnings = []
    if rel.startswith("Restaurant/") and im.size != (256,256) and not (
            rel == "Restaurant/Ingredients/bun.png" and im.size == (64,64)):
        warnings.append("check icon size vs 256x256")
    if max(im.size) > 2048:
        warnings.append("check texture size vs current maximum 2048")
    if cover and abs(im.width/im.height - 9/16) > .01:
        warnings.append("check portrait aspect")
    if not cover and not Path(str(path)+".meta").exists():
        warnings.append("missing source .meta")
    if im.convert("RGBA").getchannel("A").getbbox() is None:
        raise ValueError(f"{rel}: fully transparent image")
    exact = lossless or rel in ("CabinIcons.png", "CabinStools.png")
    best, method, rmse, alpha = raw, "original", 0, 0
    attempts = []
    if cover:
        best = encode(im, "WEBP", lossless=True, method=4)
        method = "webp-lossless"
    elif not exact:
        packed = encode(im.convert("RGBA"), "PNG", compress_level=9)
        if len(packed) < len(raw):
            best, method = packed, "png-lossless"

    def offer(data, name, ratio):
        nonlocal best, method, rmse, alpha
        if len(data) >= ratio * len(best):
            return
        err, delta = errors(im, Image.open(io.BytesIO(data)))
        attempts.append([name, len(data), round(err,4), delta])
        if err < 6 and delta < 65:
            best, method, rmse, alpha = data, name, err, delta

    if not exact and cover:
        offer(encode(im,"WEBP",quality=91,method=4),"webp91",.96)
    elif not exact:
        if rel.startswith("Stars/") and im.mode == "RGB" and "transparency" not in im.info:
            q = 91 if path.stem.startswith("Recruit") else 94
            offer(encode(im,"JPEG",quality=q,subsampling=0,optimize=True),f"jpeg{q}",.96)
        if imagequant and not method.startswith("jpeg"):
            levels = []
            if len(raw)>80000 and not rel.startswith("Restaurant/"):
                levels.append(80)
            if len(best)>18000 and im.mode in ("RGBA","P","LA"):
                levels.append(70)
            for level in levels:
                try:
                    quant = imagequant.quantize_pil_image(im.convert("RGBA"),
                            dithering_level=.83,min_quality=level,max_quality=100)
                except RuntimeError as exc:
                    if "quality" not in str(exc).lower():
                        raise
                    continue
                offer(encode(quant,"PNG",compress_level=8 if level==80 else 9),
                      f"palette{level}",1 if level==80 else .96)
                if method.startswith("palette"):
                    break
    with Image.open(io.BytesIO(best)) as check:
        check.load()
        if check.size != im.size:
            raise ValueError(rel)
        if method.endswith("lossless") and errors(im, check) != (0,0):
            raise ValueError(f"{rel}: lossless pixel mismatch")
    target = folder/out
    target.parent.mkdir(parents=True,exist_ok=True)
    target.write_bytes(best)
    return dict(source=rel, output=out, size=im.size, before=len(raw), after=len(best),
                method=method, rmse=round(rmse,4), maxAlpha=alpha, attempts=attempts,
                sha256=hashlib.sha256(raw).hexdigest(), warnings=warnings)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("paths", nargs="*", help="PNG paths relative to Resources")
    ap.add_argument("--all", action="store_true", help="all gameplay PNGs and loading art")
    ap.add_argument("--cover", action="store_true")
    ap.add_argument("--lossless", action="store_true")
    args = ap.parse_args()
    if args.all and args.paths:
        ap.error("choose --all or explicit assets")
    paths = sorted(ART.rglob("*.png")) if args.all else [ART/p for p in args.paths]
    for p in paths:
        if not p.resolve().is_relative_to(ART.resolve()) or not p.is_file() or p.suffix != ".png":
            ap.error(f"invalid Resources path: {p}")
    paths = list(dict.fromkeys(p.resolve() for p in paths))
    if args.all or args.cover:
        paths.append(COVER)
    if not paths:
        ap.error("specify asset paths, --cover or --all")
    if not imagequant and not args.lossless and any(p!=COVER for p in paths):
        sys.exit("Install imagequant==1.1.6 or use --lossless for an explicit fallback")
    parent = ROOT/"Builds/ArtChecks"
    parent.mkdir(parents=True,exist_ok=True)
    folder = Path(tempfile.mkdtemp(dir=parent))
    print(folder, flush=True)
    rows = []
    for p in paths:
        row = process(p,folder,args.lossless)
        rows.append(row)
        if row["warnings"] or not args.all:
            print(row["source"],row["method"],row["before"],row["after"],row["warnings"])
    report = dict(files=rows, before=sum(r["before"] for r in rows),
                  after=sum(r["after"] for r in rows), full=args.all)
    (folder/"report.json").write_text(json.dumps(report,indent=2),encoding="utf8")
    print(len(rows),"files",report["before"],"->",report["after"],"bytes")


if __name__ == "__main__":
    main()

