# 微信本地无损试包

仅供本地体积评估。正式发布窗口不启用这条路径。脚本不会更新构建号、最新版本指针或远端文件。构建使用现有微信目标配置，导出包仍按配置向 CDN 读取数据。未部署的新数据文件不能通过线上地址加载。

## 重现步骤

使用 PowerShell 7，在仓库根目录执行。需要团结引擎 1.11.1 微信模块、Builds/WXBuild/SDK、Node、Python 3.12、NumPy 和带 WebP 的 Pillow。先将已有 Builds/DeepLocal 试包另行归档，脚本只接受新的工作目录。可复用本机已下载的 libwebp 1.6.0 源码压缩包。stage.py 会校验压缩包 SHA256。

~~~powershell
$editor='D:/WorkSpace/GAPEN/Tools/Tuanjie/1.11.1/Editor/Tuanjie.exe'
$python="$HOME/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe"
New-Item -ItemType Directory -Force Builds/DeepLocal
Invoke-WebRequest https://storage.googleapis.com/downloads.webmproject.org/releases/webp/libwebp-1.6.0.tar.gz -OutFile Builds/DeepLocal/libwebp-1.6.0.tar.gz
& $python Tools/DeepLocal/stage.py $editor
if ($LASTEXITCODE) {throw 'stage failed'}
& Tools/DeepLocal/Build.ps1 -Editor $editor
& $python Tools/DeepLocal/measure.py
~~~

measure.py 需要本机保留 Builds/Releases/1.0.0_012。按 project.config.json 忽略项统计文件，不计调试符号。ZIP 使用存储模式，含校验报告。完整下载量以 sizes.json 的 total 为准，单位为字节。

## 验证范围

- 保留原图的透明像素和分辨率，跳过已停用地图。未转换的资源保持源工程导入设置。地图不应用常规微信 1024 限制。仅采用比原文件更小的无损 WebP。
- 保存 WebP 时将行顺序转为引擎原始纹理所需的从下到上。使用随包的同一份静态库单独链接 WASM，解码后按该顺序与原图 RGBA 对比。编辑器尺寸检查读取包外原图副本，不调用原生 WASM。
- 构建场景时保存避难所原切片、轴心、边框和网格，并在运行时恢复。宝箱和掉落物使用原切片矩形和轴心。此流程针对本版素材，更新图集后需复核切片数量和导入参数。
- 仍需在真机复核动态图集边缘、MipMap、首屏内存峰值和场景切换。运行时生成的纹理没有经过编辑器的透明边缘扩色流程。不要直接用于正式发布。
