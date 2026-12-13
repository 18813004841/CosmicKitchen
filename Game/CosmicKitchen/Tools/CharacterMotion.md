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

英雄池、招募、员工资料和副本统一通过 `OrbitView.cs` 的 `Portrait` 取图。基础英雄按配置中的 skin 查 `heroArt`，其余角色使用 `Stars/Unit{skin}`。生成器按 Idle 首帧合成立绘。同名的厨师和服务员素材可能画着不同角色，换岗时只使用表中匹配的骨骼，缺少对应动作时由 `StarStaff` 用同一人物立绘表现工作动作。

| 英雄 | 造型 | 立绘来源 | 厨师骨骼 | 服务员骨骼 |
| --- | --- | --- | --- | --- |
| 露玛 | 火焰 | ChefLuma | 10 | — |
| 阿焰 | 月牙 | ChefYan | 11 | — |
| 金金 | 蓝色独眼 | ChefJinjin | 12 | — |
| 波波 | 绿叶 | WaiterYan | — | 6 |
| 顾姨 | 蓝水晶 | WaiterBobo | — | 8 |

Windows 预览支持 --idle-cast Library，生成 IdleCast.png。由上到下依次为厨师、服务员、端盘等待、正面顾客和背面顾客。
