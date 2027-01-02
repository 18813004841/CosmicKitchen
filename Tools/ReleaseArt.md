# 发布资源整理

微信发布窗口调用 `BuildWeChat.ps1` 时自动处理复制到 `Builds/Optimization/WXOptimized/PatternSanctuary` 的资源。成功整理后在上一级保存 `report.json` 和带时间戳的 `*-art.json`。每次从源工程重新生成。只有引擎日志出现 `Release art verified` 才表示副本中的图片通过解码验证。微信导出和打包还需分别成功。

## 环境和单独检查

微信打包通过后，`Builds/WeChat-Optimized/art-report.json` 随版本进入本地归档，位于 manifest.json 旁。报告不进入小游戏主包和 CDN 数据目录。

在仓库根目录运行，建议使用 Python 3.12。微信脚本优先读取 `PS_ART_PYTHON` 指定的解释器，其次查找本机 Codex Python，最后使用 PATH 中的 python。改变环境变量后需让启动构建的编辑器继承新值。

```powershell
$env:PS_ART_PYTHON = (Get-Command python.exe).Source
& $env:PS_ART_PYTHON -m pip install --target Builds/ArtTools Pillow numpy imagequant==1.1.6
& $env:PS_ART_PYTHON Tools/test_release.py
& $env:PS_ART_PYTHON Tools/release.py
```

单独运行会在 `Builds/Release/<批次>` 生成 Game 工程和 report.json，不改微信构建号。加 `--lossless` 可直接保留原图字节。加 `--editor "路径/Tuanjie.exe"` 可验证并构建本地 WebGL。不要手动调用微信内部参数 `--wechat`。

## 规则和复核

Build 012 起，微信 CDN 的启动数据文件使用未压缩的 TuanjieWebData。安卓微信 8.0.81 在解压 011 时通过 BrotliUtil.decompress 申请 91,917,472 字节连续缓冲区，出现堆碎片导致的 OutOfMemoryError。WXExport 关闭 compressDataPackage，PackageWeChat 检查 isCompressed、原始长度与文件头。此设置不影响 wasm.br 和图片自身的编码。代价是首次下载增大。若后续需要缩小下载量，优先拆分非首屏数据，并在安卓真机验证新资源首次下载和再次启动。

微信常规构建从 Build 011 起有两项例外，仅作用于构建副本。World/Arena0 至 Arena6 的原生贴图导入长边上限为 1024。World 下的 CitySurface、CityWrecks、CityDebris、CityMaterials、S1Floor、S1Roof、S1Wall 在未发现引用时从副本移除，报告中标为 unused legacy map。恢复旧地图、改用配置表或新增拼接路径时，请复核这份名单。无损模式和普通 WebGL 构建不执行这两项优化。

- 范围为 `Assets/Art/Resources` 下的 PNG、JPG 和 JPEG。按引用和导入设置筛选。Sprite、序列化引用、依赖引擎缩放或特殊导入的图片保留原文件和 .meta。非 Resources 目录、场景、字体、音频和模型沿用原工程。没有发现引用的文件保留。
- 副本将兼容图片替换成同名 .bytes，生成 ReleaseArt 加载器，接管 `Assets/Scripts` 中的 `Resources.Load<Texture2D>(...)`。动态路径覆盖 SkillArt 和城市材质。新增拼接路径、间接加载、带加密 GUID 的资源或图集时复核实际引用。加载器使用原图尺寸、MipMap 开关、过滤、寻址和各向异性设置，解码后释放 TextAsset。
- JPEG、遮罩、工作台控件、元素图集、避难所边框保留原字节。其余 PNG 先试无损级别 9。超过 80,000 字节试调色板质量 80–100，透明或索引候选超过 18,000 字节可再试 70–100，抖动 0.83。首轮需更小，次轮需小于当前候选的 96%。相对原图的可见像素预乘 RGBA 均方根误差须小于 6，最大 Alpha 差须小于 65。
- 查看 report.json 的 method、reason、attempts、oversized。文件字节数不代表网络下载量或解码后内存。发布前在真机检查启动图、卡面文字、透明边缘、道路材质、战斗技能和宝箱切片。发现色带或边缘异常时将对应路径加入原字节保留名单。
