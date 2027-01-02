"""Split already encoded images in a fresh disposable WeChat build. No network access."""
import hashlib
import json
import os
import re
import shutil
import sys
from pathlib import Path


def split(project, label, cdn):
    assets = project / "Assets"
    stage = project / "CdnStaging"
    blobs = stage / "art"
    blobs.mkdir(parents=True)
    entries = []
    art = assets / "Art/Resources"
    report = json.loads((project.parent / "report.json").read_text(encoding="utf8"))
    for row in report["files"]:
        key = row["key"]
        if row["method"] == "native" or key == "ShelterLoading" or row["after"] < 65536:
            continue
        if not re.fullmatch(r"[A-Za-z0-9_]+(?:/[A-Za-z0-9_]+)*", key):
            raise ValueError(key)
        src = art / (key + ".bytes")
        data = src.read_bytes()
        if len(data) != row["after"]:
            raise ValueError(key)
        digest = hashlib.sha256(data).hexdigest()
        slot = hashlib.sha256(key.encode()).hexdigest()[:32]
        entries.append(dict(key=key, hash=digest, slot=slot, bytes=len(data)))
        (blobs / (digest+".bin")).write_bytes(data)
        src.unlink()
    if not entries:
        raise ValueError("Empty CDN art manifest")
    index = dict(label=label, cdn=cdn, files=entries)
    (stage/"ps-art.json").write_text(json.dumps(index, separators=(",",":")),encoding="utf8")
    scripts = assets / "Scripts"
    shutil.copyfile(Path(__file__).with_name("CdnArt.cs.txt"), scripts / "CdnArt.cs")

    def patch(file, pairs):
        code = file.read_text(encoding="utf8")
        for old,new in pairs:
            if code.count(old)!=1:
                raise ValueError(f"Unexpected template in {file}: {old}")
            code = code.replace(old,new)
        file.write_text(code,encoding="utf8")

    patch(scripts/"ReleaseArt.cs", [
        ("var data = Resources.Load<TextAsset>(path);",
         "var remote = CdnArt.Load(path);\n        var data = remote == null ? Resources.Load<TextAsset>(path) : null;"),
        ("if (!data)", "if (remote == null && !data)"),
        ("data.bytes", "remote ?? data.bytes"),
        ("finally { Resources.UnloadAsset(data); }","finally { if (data) Resources.UnloadAsset(data); }")])
    patch(scripts/"Startup/GameStartup.cs", [
        ('var label = Resources.Load<TextAsset>("WeChatBuildLabel");','version = CdnArt.Label;'),
        ('version = label ? label.text.Trim() : "v" + Application.version;', 'yield return CdnArt.Prepare();'),
        ('loading == null ? 0 : Mathf.Clamp01(loading.progress / .9f)',
         'loading == null ? .9f * CdnArt.Progress : .9f + .1f * Mathf.Clamp01(loading.progress / .9f)'),
        ('DrawCover(screen);','DrawCover(screen);\n            if (CdnArt.Retry) GUI.Box(new Rect(screen.center.x-125,screen.center.y,250,44),"Tap to retry download");')])
    print("CDN art:",len(entries),"files,",sum(x["bytes"] for x in entries),"bytes")


if __name__ == "__main__":
    project = Path(sys.argv[1]).resolve()
    if project != Path(__file__).resolve().parents[1]/"Builds/Optimization/WXOptimized/PatternSanctuary":
        raise ValueError("Requires a disposable build")
    split(project,sys.argv[2],os.environ["PS_WX_CDN"])
