# 餐厅骨骼动画

团结引擎中打开 `Assets/Scenes/MainScene.scene` 查看可编辑的餐厅。FirstScene 仅用于启动。主场景保存正交摄像机、GameManager、Restaurant、StaffManager、ElevatorManager、Canvas 和 EventSystem。

- 展开 `Restaurant/Floor_01/Kitchen/Chefs/Chef_01/root` 查看身体、头部和手臂。选择角色根对象后，可在 Animation 窗口预览片段。运行时勾选 RestaurantActor 的 Freeze Pose 即可暂停该角色的姿势和位置同步，手动调整骨骼。退出播放后临时调整会还原。
- 楼层和餐桌预制体位于 `Assets/Prefabs/Restaurant`。Tables 下可调整桌子、Seat 和 ServicePoint。运行时楼层布局会根据视图和画幅重排。每层 Customers 和 Waiters 由模拟驱动，只有在餐厅经营时才会出现。未解锁楼层不会实例化，离开可见区域的楼层会隐藏。
- 底部按钮在 `Canvas/SafeArea/HUD/Navigation`。其余面板在 SafeArea 下，菜谱、食材、提示和订单等动态内容按状态绑定到复用的 UGUI 控件。
- 游戏内的 SpriteRenderer、Animation 和 SortingGroup 通过独立的角色 Prefab 工作。CharacterMotion.cs 负责从经营状态选择动作。Windows 独立预览使用相同的动作选择逻辑和分层图集，无法验证团结引擎的场景或 UI。

| 角色 | 骨架数 | 动作 |
| --- | ---: | --- |
| 顾客正面 | 5 | 待机、走路、落座、招手、进食、急躁、开心离开、生气离开 |
| 一楼背面 | 5 | 待机、落座、招手、进食、急躁 |
| 服务员 | 5 | 待机、走路、记单、取餐、端餐走路、端餐等待、递餐 |
| 上岗厨师 | 3 | 待机、切配、翻炒、颠锅、装盘、出餐 |

## 独立角色图鉴

打开 `Assets/Scenes/CharacterGallery.scene` 并播放。用滚轮或拖动浏览，顶部可逐组跳转，空格暂停或继续。点击展示项放大并从头播放，再次点击或按 Esc 返回。图鉴不加载经营存档，不进入正式启动流程。

- 顶部的“体型对比”分为员工、顾客与伙伴、怪物、首领四组。各组按体型从小到大排列，脚下的横线是地面，两侧短刻度表示标准体型。点人物跳到对应动作组，点工具栏的“体型对比”返回顶部。
- 角色列表读取 `RestaurantConfig/Expedition.json` 的 units。英雄按游戏立绘匹配岗位骨骼，无对应骨骼的岗位用 StarStaff 展示。怪物和首领并排展示战斗卡和全身立绘。卡框、文字及翻牌效果保持统一尺寸。
- 角色预制体使用项目原有的 Kitchen Rig 烘焙流程，放在 `Assets/KitchenRigs` 下，名称保持唯一。进入播放时扫描带 Animation 的预制体并枚举片段，新增动作无需改场景。Guest 和 Bar 按名称后缀配对，其他独立骨骼按预制体分组。
- 若单独打包图鉴，GalleryBuild 会把预制体引用写入构建中的场景副本。正式版 OrbitBuild 仍只打包原来的两个场景。

## 调整体型

修改 `Assets/Configs/Resources/RestaurantConfig/Expedition.json` 后重新播放场景，无需重做切片。

- 员工、怪物和首领在各自的 `units` 条目中填写 `bodyScale`。1.00 是标准体型，0.80 表示缩小到 80%，1.22 表示放大到 122%。新角色省略该字段时显示为 100%。
- 顾客和独立骨骼在 `rigScales` 中按预制体名设置。顾客正背面共用 `Guest` 开头的键，例如 `GuestLuma` 和 `BarLuma` 均读取 `GuestLuma`。独立骨骼缺省比例也是 100%。
- 图鉴按同一站姿基准等比缩放身体和道具。行走、端盘等图集以 94% 高度为脚底，骨骼以待机片段确定脚底和缩放。餐厅使用同一份体型配置。总览按最高员工给全体预留空间，进出电梯时仍会按舱门宽度调整。

## 修改单个角色

1. 进入 Game/CosmicKitchen。使用 Node.js 24，打包还需要 sharp，支持用 SHARP_PATH 指定本机模块目录。
2. 编辑 Assets/KitchenRigs/角色名/source.json 或同目录透明 PNG。示例角色名为 ChefLuma、GuestYan、WaiterBobo、BarJinjin。骨骼采用向上为正的坐标，单位为角色设计像素。
3. 执行 `node Tools/KitchenRig.mjs ChefLuma` 可生成单独的 HTML 预览。网页不显示游戏按订单附加的菜品。
4. 执行 `node Tools/RestaurantRigs.mjs --pack`，从全部角色源文件转换 model.rig.json 并重建 Assets/Art/Resources/KitchenRigs 下的 Cast.json 和附件图集。该图集由独立预览和编辑器校验使用。
5. 在团结编辑器通过 Tools > Cosmic Kitchen > Build Kitchen Rigs 重建 .anim 和角色 Prefab。该步骤会覆盖生成文件，对动作的长期修改请保存在源文件。已有的楼层、餐桌和面板可直接编辑，不用重新创建场景。
6. 运行 Tools > Cosmic Kitchen > Validate restaurant hierarchy，检查场景引用及 118 段原生动画与源关键帧的偏差。
7. 执行 `node Tools/CheckRestaurantRigs.mjs` 验证全部动作，然后运行 `./Tools/BuildOrbitPreview.ps1` 和 `./Tools/TestOrbit.ps1`。

**不带 --pack 会重新拆件并覆盖这 18 套角色源文件。** 只有修改 Tools/RestaurantRigs.mjs 中的原画定位、道具形状或动作生成函数时才需要执行完整生成。手动调整过的源文件请先保留副本。

## 播放约定和验收

沿用 Kitchen Rig 的 Spine 3.8 JSON 基础子集。固定插槽，每张图片一个居中区域，骨骼按父级在前排列。当前餐厅播放器只处理初始旋转为零、等比缩放的骨架，隐藏道具使用零缩放。手臂目标由生成工具换算为局部旋转和位移键。运行时无需商业编辑器或官方运行库，未生成 .spine 工程。团结引擎预制体烘焙流程见 KitchenRig.md。

移动相位由人物路程决定，点餐和递餐跟随服务计时，厨师动作取决于订单进度。不同角色分别缓存过渡姿势，切换动作混合 0.14 秒。顾客和员工离场后动作缓存可回收。各角色仍使用原有的体型比例与座椅锚点。

Windows 预览程序支持以下离线检查，输出目录由参数指定。

- `--cast Library` 导出四张全动作对照图，检查肩肘、手掌、脚底和面部遮挡。
- `--rig-demo Library/RigDemo` 导出 100 张骨骼演示画面，20 帧每秒。
- `--motion Library/OrbitMotion` 导出 120 张游戏画面，10 帧每秒，包含一楼厨房和二楼服务流程。

回归脚本检查骨架顺序、附件范围、动作集合、循环首尾、转角跳变和等比缩放，对每条端盘动作采样 97 次。行走和等候时托盘高度误差要求低于 0.5 个设计像素，倾角低于 0.01 度。该检查使用骨架局部轨道，不含镜头、跨动作过渡和图像栅格化。

## 待机手型

Tools/RestingArms.mjs 保存长嘴鸟、绿叶、蓝水晶、月牙和蓝色独眼的侧垂手臂轮廓。修改后用完整生成流程，重新烘焙相关角色。Idle 隐藏原工作臂，Hold 仅替换空闲侧。工作时继续使用带手肘和手掌的原骨架。ChefLuma 单独切换前臂。

员工宿舍、招募、员工资料和副本统一通过 `OrbitView.cs` 的 `Portrait` 取图。基础英雄按配置中的 skin 查 `heroArt`，其余角色使用 `Stars/Unit{skin}`。生成器按 Idle 首帧合成立绘。同名的厨师和服务员素材可能画着不同角色，换岗时只使用表中匹配的骨骼，缺少对应动作时由 `StarStaff` 用同一人物立绘表现工作动作。

| 英雄 | 造型 | 立绘来源 | 厨师骨骼 | 服务员骨骼 |
| --- | --- | --- | --- | --- |
| 露玛 | 火焰 | ChefLuma | 10 | — |
| 阿焰 | 月牙 | ChefYan | 11 | — |
| 金金 | 蓝色独眼 | ChefJinjin | 12 | — |
| 波波 | 绿叶 | WaiterYan | — | 6 |
| 顾姨 | 蓝水晶 | WaiterBobo | — | 8 |
| 墨团 | 六触手章鱼 | WaiterAuntGu | — | 9 |
| 绒球 | 四耳兔 | WaiterJinjin | — | 7 |
| 桃羽 | 长嘴鸟 | WaiterLuma | — | 5 |

Windows 预览支持 --idle-cast Library，生成 IdleCast.png。由上到下依次为厨师、服务员、端盘等待、正面顾客和背面顾客。

## 三向行走

普通行走和角色展示场景按配置中的 `unit.id` 查找 `Assets/Art/Resources/CrewWalk/<id>/` 下的 Right、Front 和 Back 三张 PNG。只为向右侧走出图，向左时水平镜像。缺图沿用原动作。新增角色按此目录约定提供图集即可，不用修改角色列表。

每张运行时图集为 2048 × 768，按 8 列 3 行从左上角起逐行读取，无间隔。展示场景按 25 帧每秒循环，餐厅行走按角色移动进度取帧。侧走的支撑点按鞋底轮廓与俯仰角校正。切换方向使用同一动作相位。

在 Game/CosmicKitchen 目录下运行以下命令。生成工具依赖 Node.js 和 sharp，制作时使用 sharp 0.35.6。

```powershell
node Tools/WalkCycle/bake.cjs
node Tools/WalkCycle/verify.cjs
node Tools/WalkCycle/bake.cjs --preview
```

首条命令也可追加角色 ID 只重建相应角色。露玛沿用仓库根目录下的 `LumaWalk/v4/Frames`。其余四人共用该目录的 `rig.cjs` 步态函数，正背面服装和头部来自 Restaurant/Staff，右侧身素材和生成提示词在 Tools/WalkCycle 下。检查命令会核对运行时尺寸、透明边距、肢体连接及侧走落地高度。

原尺寸切片、图集、动图及离线预览写到仓库根目录下的 `CrewWalk`。要单独更新交互预览可运行 `node Tools/WalkCycle/bake.cjs --viewer`。

## 服务动作

服务动作沿用同一角色目录和图集规格。Order 用点单本和铅笔记录。Pickup 双手下探取餐，Serve 迈步前倾送餐。CarryRight、CarryFront、CarryBack 分别负责横向、走近和走远的端盘移动，侧身向左时只镜像人物与托盘。图鉴每项独立显示，游戏内点单、取餐和上菜沿用 0.45 秒交互时长，端盘跟随步幅。Idle 和 Hold 有独立图集时按 2.4 秒一轮播放，其他角色保留原有待机和等候动作。

菜品单独绘制。每次重新生成时，`service.cjs` 用同一个托盘位置计算手腕和 `CrewWalk/TrayMotion.json` 的菜品坐标。每帧的 x、y 是 512 像素原图中相对于左上角的菜品中心，size 为显示边长。取餐时显示菜品，上菜交接后隐藏。背面端盘将菜品放在角色后面。Windows 预览和引擎都读取同一份坐标。

在 Game/CosmicKitchen 下运行以下命令，原尺寸图集、透明单帧和预览输出到仓库根目录的 `CrewService`。重建前需保留 `LumaWalk/Source` 及前述步态函数和角色原图。

```powershell
node Tools/WalkCycle/bake-service.cjs
node Tools/WalkCycle/verify-service.cjs
node Tools/WalkCycle/bake-service.cjs --preview
node Tools/WalkCycle/bake-service.cjs --viewer
```

检查覆盖每帧和图集的像素一致性、透明边缘、肢体连通性、支撑脚接地和端盘坐标。修改公用托盘轨迹后需重建全部角色。

### 墨团、绒球和桃羽

运行时沿用配置里的 Motuan、Rongqiu、Taoyu 三个 ID。原画名称中的后缀与角色 ID 不同。不要把三套动作放进 AuntGu、Jinjin、Luma 的目录。角色图鉴按当前配置将服务动作放到各自的英雄分组。

`waiters.cjs` 读取角色正背面原画、右侧身部件 `WaiterProfiles.png` 以及共用的步态和托盘轨迹。每人输出 11 张图集，含待机、三向行走、点单、取餐、三向端盘、等候和上菜。以下命令从 Game/CosmicKitchen 运行，单帧和预览会写到仓库根目录下的 `WaiterTrio`。

```powershell
node Tools/WalkCycle/bake-service.cjs --waiters
node Tools/WalkCycle/verify-service.cjs --waiters
node Tools/WalkCycle/bake-service.cjs --waiters --preview
node Tools/WalkCycle/bake-service.cjs --waiters --viewer
```
