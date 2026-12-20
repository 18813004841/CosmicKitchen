---
name: cosmic-kitchen-art
description: 宇宙厨房 CosmicKitchen 项目美术资源的自动检查和 WebGL 压缩加工。新增、替换、重绘、导入或优化角色、卡面、餐厅背景、食材、菜品、图标、图集、特效、UI 贴图或 Loading 封面，以及排查美术包体时使用。仅修改玩法、布局坐标或查看进度时跳过。
---

# 宇宙厨房美术资源

在项目根目录执行。用户要求改图或接入素材时，默认完成本次涉及图片的检查、发布副本加工和验收。只问规则、只要设计稿或明确不加工时，按用户范围处理。无需为每张图再询问是否优化。

## 工作流

1. 找到当前使用位置，包括 `Resources.Load`、动态拼接路径、图集切片和网页引用。记录原图尺寸、透明边缘、锚点、已有压缩副本大小。只处理本次任务的文件。原画、备选稿和废弃文件放在运行时资源目录外。不要按静态引用缺失直接删除。
2. 根据当前场景、角色和实际显示尺寸制作。保留源文件分辨率、透明通道、原路径及既有 .meta GUID。换图时按用户意图替换内容，保留可恢复原稿。图集核对行列、留白、UV、序列帧顺序。食材和菜品通常为 256×256，现有 bun 为 64×64。大于 2048 像素的边长、异常宽高比只提示复核，禁止无依据缩放。
3. 确定最终 PNG 后运行 [pack.py](scripts/pack.py)。脚本从 Skills 所在仓库定位工程，每次创建独立的 `Builds/ArtChecks/<批次>/`。使用本次输出的路径，只有包含 report.json 的批次才算完成。运行示例根据实际任务选一条。

```powershell
$py = "$HOME/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe"
$pack = ".agents/skills/cosmic-kitchen-art/scripts/pack.py"
& $py $pack 'Stars/RecruitLuma.png' 'Restaurant/Orders/Salad.png'
& $py $pack --cover
& $py $pack --all
```

依赖 Python 3.10+、Pillow（支持 WebP）、NumPy 和 imagequant 1.1.6。优先用已配置的解释器，脚本也可读取本机 Builds/QualityPreview/tools 的 imagequant。缺依赖时使用项目隔离环境。无法量化时可加 `--lossless` 保留游戏原图字节并生成无损网页图，说明降级。路径从 Game/CosmicKitchen/Assets/Art/Resources 开始，多个文件以空格分隔。仅全量审计或整包构建时用 `--all`。非 PNG、动画或高位深源先保留原文件，按用途另导出兼容的 PNG。脚本不处理音频、模型或引擎导入设置。

## 画质与体积规则

| 对象 | 当前做法 |
| --- | --- |
| 通用 PNG | 同尺寸无损 PNG 级别 9 与原图择小。CabinIcons 和 CabinStools 固定保留原始字节。像素敏感图、文字、切片边线可单独用 --lossless。 |
| 非 Restaurant 大图 | 原图大于 80,000 字节时试调色板 PNG，质量 80–100，抖动 0.83，压缩级别 8。 |
| 透明贴图、食材与菜品 | 首轮未采用调色板且候选超过 18,000 字节时，RGBA、LA 或索引图可试质量 70–100、抖动 0.83、PNG 级别 9。Restaurant 跳过首轮。 |
| Stars 不透明 RGB | 招募卡 Recruit* 优先 JPEG 质量 91，其余 94，4:4:4。含透明信息禁止转 JPEG。 |
| 网页 Loading | Game/CosmicKitchen/Tools/WebGL/KitchenCrew.png 单独导出 WebGL/cover.webp，质量 91，失败回退无损 WebP。按 9∶16 与 9∶20 检查标题、脸部、进度条和安全区。 |

脚本每次从原图生成，避免重复有损编码。第一轮调色板须比当前候选小，其余有损方案须小于候选的 96%。沿用第二版误差门槛并扩展到所有有损候选，直接对比原图。在至少一侧可见的像素上计算预乘 RGB 与 Alpha 四通道 RMSE，须小于 6，单像素最大 Alpha 差须小于 65。超限自动保留质量合格的候选。查看 report.json 的 warnings 和 attempts，后者依次记录方法、字节数、误差和最大透明度差。目视复核细小文字、深浅底边缘、渐变色带和图集串色，出现可见损伤就回退无损。不要为凑预算牺牲辨识度。

## 接入和验收

- 源工程使用 PNG。仅在独立 WebGL 构建副本中把对应图片替换成输出的 Resources/相对路径.png.bytes，确保同一路径没有重复 PNG，使用 TextAsset 导入和支持 LoadImage 的加载代码。保留副本已有的 .bytes.meta，新文件由引擎在副本生成。检查动态路径与直接 Texture2D 引用。旧 Builds/LegacyCleanup/stage.py 依赖旧文件清单并会复制旧资源，不要原样套用。网页封面放到网页目录并核对 HTML 实际引用和缓存版本。资源加工不自动发布或删除历史版本。
- 新增中文时检查 WebGL 字体子集。用完整 NotoSC 字体收集运行时代码、配置、场景和预制体的字形，保留 ASCII、中文标点、全角字符与 OFL，核对缺字。整包沿用 data 和 wasm 各自按 4 MiB 原始块切分、gzip 级别 6、压缩块 SHA-256 前 20 位命名并验证还原。
- 本次线上 crew1 参考值为 168 张运行时图 65,554,765 → 26,492,531 字节，另有封面 338,956 字节。首次静态文件总量 44,765,016 字节（42.69 MiB），其中 data 34,944,082、wasm 9,010,449、其他 810,485。历史初版约 165.1 MiB，第二版约 63.8 MiB。数值用于对照，不固定张数或硬性限额。
- 汇报本次实际源图大小、候选大小、较上一发布副本的变化、回退项和已验证范围。整包下载量按当前入口与清单实际引用文件去重统计，区分原图、压缩副本、网络传输与解码内存。仅在真实构建后报告新整包大小。涉及接入时检查实际显示和加载，未做的测试明确说明。

