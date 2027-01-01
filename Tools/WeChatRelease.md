# 余烬小屋微信发布

在团结引擎中打开 **余烬小屋 → 微信发布管理**。尚未注册时可直接点 **仅本地构建**。离线包使用占位 AppID 和 `offline.invalid`，只用于检查导出和归档。完成配置后重新构建。

## 第一次接入

1. 在[微信公众平台](https://mp.weixin.qq.com/)注册或登录本游戏的小游戏账号。在开发设置中取得 AppID，确认扫码的微信有开发权限。工具不需要 AppSecret。
2. 在[腾讯云开发控制台](https://console.cloud.tencent.com/tcb)选择或创建 CloudBase 环境。开通前核对套餐和用量费用。进入静态网站托管，记录环境 ID 和 HTTPS 访问域名。确认资源可以匿名下载。生产环境建议配置自定义域名，参见[静态托管说明](https://docs.cloudbase.net/hosting/manage)。
3. 在微信后台把托管域名加入 downloadFile 合法域名。在发布窗口展开 **发布配置**，填入上面三项并保存。域名包含 https://，不带路径。工具自动拼接 `/wxgame/PatternSanctuary/`。配置保存在 Git 忽略的 `Tools/WeChatTarget.json`，字段为 `app`、`envId`、`origin`。
4. 在微信开发者工具扫码登录，在安全设置开启服务端口。若启用了 CLI 令牌，让编辑器继承 `WECHAT_DEVTOOLS_CLI_TOKEN`。在发布窗口点 **腾讯云登录** 完成浏览器授权，再点 **检查连接**。读取成功后，首次上传才能验证写权限。
5. 点 **构建并生成预览码**。也可以先 **仅本地构建**，在历史页选 **仅同步云资源** 单独验证托管，再点 **重新预览**。检查真机首次下载、加载页版本、安全区、进入避难所、战斗、前后台恢复及二次启动。确认开发者工具显示的实际包体和真机内存占用。
6. 在 **历史与回滚** 对同一构建上传开发版。核对微信后台的版本号和备注，再按需设置体验版、提交审核、正式发布。脚本止于开发版上传。若上传超时，先核对后台再重试。

## 构建与恢复

**微信 80082** 若同时提示 `get plugin ... permission deny`，请在微信开发者工具中打开对应测试副本，按提示为当前小游戏添加 game.json 中声明的插件。当前 WXGameKit 的插件 ID 是 `wxe5a48f1ed5f544b7`。授权生效后重新预览。

**微信 code 10** 表示当前登录用户没有该小游戏的开发权限时，请先核对 AppID，再用管理员微信登录开发者工具，或将当前微信添加为开发者。检查连接只验证登录和云端目录读取。授权完成后在历史页重新预览即可，无需重建。

本地构建和生成预览码都会先在独立副本中整理图片。首次构建请按[发布资源整理](ReleaseArt.md)准备 Python 依赖，检查逐图报告和解码结果。

- 构建读取磁盘文件，开始前请保存场景和资源。版本号为三段数字，构建时同步到 Player Settings。导出成功并完成打包校验后递增 `Tools/WeChatBuild.txt`。打包时不要并行改动源文件。
- 仅在 `Builds/Optimization/WXOptimized/PatternSanctuary` 副本注入微信 SDK、胶囊安全区宏和版本标签。使用 FirstScene → ShelterHome，原有 Resources 随引擎 Brotli 数据包下载。当前不拆分业务资源。构建日志在副本的上一级。
- `Builds/WeChat-Optimized` 是默认导出位置。旧目录被占用时新导出会带时间戳，最近成功打包的目录名见 `Builds/WeChatLatest.txt`。正常情况下旧导出改名为 `Previous-时间戳`。归档在 `Builds/Releases/版本_编号`，包含 minigame、wxgame/PatternSanctuary 和 manifest.json。请单独备份归档。手动导入微信工具时使用副本，避免改动归档。
- 上传只部署缺失的 `<hash>.data.bin`，公网下载的 SHA256 一致后才调用微信 CLI。成功后保存 preview.png、preview.jpg 或 upload.json。可用历史包重新预览或上传，无法直接回退线上版本。切换账号或环境后请重新构建。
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
