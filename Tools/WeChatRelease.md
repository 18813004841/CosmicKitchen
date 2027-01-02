# 余烬小屋微信发布

在团结引擎中打开 **余烬小屋 → 微信发布管理**。尚未注册时可直接点 **仅本地构建**。离线包使用占位 AppID 和 `offline.invalid`，只用于检查导出和归档。完成配置后重新构建。

## 第一次接入

1. 在[微信公众平台](https://mp.weixin.qq.com/)注册或登录本游戏的小游戏账号。在开发设置中取得 AppID，确认扫码的微信有开发权限。工具不需要 AppSecret。
2. 在[腾讯云开发控制台](https://console.cloud.tencent.com/tcb)选择或创建 CloudBase 环境。开通前核对套餐和用量费用。进入静态网站托管，记录环境 ID 和 HTTPS 访问域名。确认资源可以匿名下载。生产环境建议配置自定义域名，参见[静态托管说明](https://docs.cloudbase.net/hosting/manage)。
3. 在微信后台把托管域名加入 downloadFile 合法域名。在发布窗口展开 **发布配置**，填入上面三项并保存。域名包含 https://，不带路径。工具自动拼接 `/wxgame/PatternSanctuary/`。配置保存在 Git 忽略的 `Tools/WeChatTarget.json`，字段为 `app`、`envId`、`origin`。
4. 在微信开发者工具扫码登录，在安全设置开启服务端口。若启用了 CLI 令牌，让编辑器继承 `WECHAT_DEVTOOLS_CLI_TOKEN`。在发布窗口点 **腾讯云登录** 完成浏览器授权，再点 **检查连接**。读取成功后，首次上传才能验证写权限。
5. 点 **构建并生成预览码**。也可以先 **仅本地构建**，在历史页选 **增量同步 CDN**（旧版为 **仅同步云资源**） 单独验证托管，再点 **重新预览**。检查真机首次下载、加载页版本、安全区、进入避难所、战斗、前后台恢复及二次启动。确认开发者工具显示的实际包体和真机内存占用。
6. 在 **历史与回滚** 对同一构建上传开发版。核对微信后台的版本号和备注，再按需设置体验版、提交审核、正式发布。脚本止于开发版上传。若上传超时，先核对后台再重试。

## AssetBundle 按需加载 · 增量 CDN

在「余烬小屋 → 微信发布管理 → 构建与上传」默认选择此模式。保存项目后点「仅本地构建」，在 Builds/AsyncTrial-编号 副本完成无损编码、功能分包、每个 Boss 独立打包、微信导出和离线检查。环境准备见 [AB 构建说明](Bundles/README.md)，可用 PS_ART_PYTHON 指定 Python，PS_WX_SDK 指定 SDK。

- 发布历史保留 Builds/Releases/1.0.0_017，独立备份在 Builds/Baselines/1.0.0_017。后续编号跳过历史归档、基准及已用试验目录。仅本地构建不会上传。
- 在历史详情打开包体报告。后续同 CDN 构建可打开相对 Build 017 的增量对比。基准差异用于估算已有缓存的复用量，首次部署到空环境仍需全部 CDN 文件。
- 点击「查看待上传（只读）」才会查询云端清单并列出缺失文件及体积。执行增量同步时会重新查询、上传缺失文件并校验。预览和上传也会先同步 CDN，随后调用微信工具。只需离线对比时请使用本地报告。

## 图片增量 CDN（旧版）

在「构建与上传」选择「图片增量 CDN（旧版）」，或给 BuildWeChat.ps1 增加 -Incremental。仅作用于新构建，默认关闭。旧版归档无需迁移。这个开关独立于编辑器无损预览，使用常规微信构建的图片和导入设置。

- 常规构建已转成 .bytes 且不小于 64 KiB 的图片独立打包。启动封面、原生图集、音频、模型、场景等仍在基础数据中。外置图片目录是 wxgame/PatternSanctuary/art/，文件名由实际内容 SHA256 决定。代码包携带 ps-art.json，固定当前版本的资源清单及加载页版本号。不会改写线上共享版本指针。
- 发布前按云端文件清单排除已上传对象，先部署缺失的图片，再部署缺失的基础包。首次公网 SHA256 校验后在本机 Builds/Releases 保存校验记录。域名、环境、路径、SHA256、大小、ETag 或修改时间不匹配时需要重新核对。远端长度异常会阻止同名覆盖。日志统计成功同步的文件字节数，不含请求头和失败重试。
- 进入仓库前逐个校验微信用户文件目录中的图片缓存。每个资源路径占一个槽位，内容变更会替换原槽位，因此回滚也可能需要补下载。下载失败自动重试两次，仍失败可点屏幕重试。储存失败则当前会话暂存内存。清除微信缓存、换设备或首次切换到本模式时需重新下载。基础包变更仍会整包更新。
- 预览前核对微信后台的合法域名，启动插件及 UnityWebRequest 请求均应允许访问托管域名。先在开发版测试首次启动、二次启动、更新单图、断网恢复与回滚。检查日志 CDN art bytes downloaded 和 reused，仅统计外置图片。未完成真机验证前不建议直接用于生产。
- 共享图片沿用历史版本保护和手动清理规则。不要直接删除 art 目录。旧版本仍在使用时须保留所有引用。所有发布机应汇总历史归档。

本地模拟无需访问云端。使用 PowerShell 7 在增量构建完成后运行以下命令。

~~~powershell
node --test Tools/WeChatRelease.test.mjs
pwsh -NoProfile -File Tools/TestCdnArt.ps1 -Stage Builds/Optimization/WXOptimized/PatternSanctuary/CdnStaging
~~~

## 构建与恢复

**微信 80082** 若同时提示 `get plugin ... permission deny`，请在微信开发者工具中打开对应测试副本，按提示为当前小游戏添加 game.json 中声明的插件。当前 WXGameKit 的插件 ID 是 `wxe5a48f1ed5f544b7`。授权生效后重新预览。

**微信 code 10** 表示当前登录用户没有该小游戏的开发权限时，请先核对 AppID，再用管理员微信登录开发者工具，或将当前微信添加为开发者。检查连接只验证登录和云端目录读取。授权完成后在历史页重新预览即可，无需重建。

本地构建和生成预览码都会先在独立副本中整理图片。首次构建请按[发布资源整理](ReleaseArt.md)准备 Python 依赖，检查逐图报告和解码结果。

- 构建读取磁盘文件，开始前请保存场景和资源。版本号为三段数字，构建时同步到 Player Settings。导出成功并完成打包校验后递增 `Tools/WeChatBuild.txt`。打包时不要并行改动源文件。
- 旧模式仅在 `Builds/Optimization/WXOptimized/PatternSanctuary` 副本注入微信 SDK、胶囊安全区宏和版本标签。使用 FirstScene → ShelterHome，默认随未压缩的引擎数据包下载，可通过增量选项拆分大图。构建日志在副本的上一级。
- `Builds/WeChat-Optimized` 是旧模式默认导出位置。旧目录被占用时新导出会带时间戳，最近成功打包的目录名见 `Builds/WeChatLatest.txt`。正常情况下旧导出改名为 `Previous-时间戳`。归档在 `Builds/Releases/版本_编号`，包含 minigame、wxgame/PatternSanctuary 和 manifest.json。请单独备份归档。手动导入微信工具时使用副本，避免改动归档。
- 上传只部署缺失的基础数据、AB 或增量图片，校验通过后才调用微信 CLI。成功后保存 preview.png、preview.jpg 或 upload.json。可用历史包重新预览或上传，无法直接回退线上版本。切换账号或环境后请重新构建。
- **云端资源** 默认只读扫描。版本状态由本机手工标记。确认微信后台和旧客户端不再引用后才可退役。普通包保护 7 天，曾标记正式的包保护 30 天，最近两个退役稳定包保留。多机发布须先汇总归档。删除需单文件确认、重新扫描和校验备份。

## 在另一台 Windows 机器准备工具

使用团结引擎 1.11.1 和微信小游戏构建模块、Node.js 20+、PowerShell 7、微信开发者工具。将兼容的 com.qq.weixin.minigame SDK 放到 `Builds/WXBuild/SDK`，其中应有 Editor/WXConvertCore.cs。可用环境变量 `PS_WX_SDK`、`PS_WX_NODE`、`PS_WX_PWSH`、`PS_WX_CLI` 指定路径。修改后重启编辑器。

在项目根目录执行以下命令安装发布依赖并运行模拟测试。

```powershell
New-Item -ItemType Directory -Force Builds/ReleaseTools | Out-Null
npm install --prefix Builds/ReleaseTools --ignore-scripts --save-exact @cloudbase/cli@3.10.1
node --test Tools/WeChatRelease.test.mjs
```

单独执行 `pwsh -NoProfile -File Tools/BuildWeChat.ps1 -Editor "团结引擎程序完整路径"` 只导出本地包。之后在历史页点 **导入现有构建** 归档。模拟测试不使用真实微信或云端服务。
