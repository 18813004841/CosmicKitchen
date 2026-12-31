# 休闲怪物

这些模型由 Quaternius 制作，按 [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) 发布。使用免账号资源替换了第一轮的 Sketchfab 候选。

| 编号 | 项目预制体 | 来源 |
|---|---|---|
| 01 | Golem | [Goleling Evolved](https://poly.pizza/m/iHEuXiH6Aj) |
| 03 | Ghost | [Ghost](https://poly.pizza/m/Iip30bDHmu) |
| 04 | Slime | [LowPoly Animated Monsters](https://quaternius.itch.io/lowpoly-animated-monsters) |
| 05 | RoundBat | [LowPoly Animated Monsters](https://quaternius.itch.io/lowpoly-animated-monsters) |
| 10 | CaveBat | [LowPoly Animated Monsters](https://quaternius.itch.io/lowpoly-animated-monsters) |

两只蝙蝠出自同一底模。两者采用不同配色和翼展比例。另一个 [Bat](https://poly.pizza/m/hNO9XvjlKa) 版本的眼部挂接在导出时出现偏移，因此两者均使用 Bat.fbx 制作。源文件保存在本目录。默认外观使用各自的 512×512 贴图和 DefaultPaint.shader。七种元素外观继续使用顶点颜色和共享材质。

打开 Assets/Scenes/MonsterPreview.scene 运行预览。点击画面或按空格切换皮肤。柔和落影仅添加到预览场景中的实例。将 Assets/Monsters 下的预制体拖入场景，在 MonsterSkin 组件上设置 Skin 和 Tint。各 Animator 位于 Model 子物体上。默认播放待机或飞行动作，攻击等动作可通过 Animator.Play 播放。

## 重新制作

在工程副本中使用 Blender 5.3 后台运行 prepare.py，在 -- 后传入已有的 Assets/Monsters 绝对路径。prepare.py 会调用同目录的 refine.py 调整造型和蝙蝠飞行动画，再调用 paint.py 写入 UV 并生成五张贴图。将 MonsterBuild.cs 和 MonsterPaint.cs 临时放入副本 Assets/Editor 目录，使用团结引擎的 -executeMethod MonsterBuild.Build 重新生成预制体、控制器与演示场景。之后运行 -executeMethod MonsterPaint.Build 绑定默认贴图并检查八种外观。如果仅更新贴图，保留现有预制体并只运行 MonsterPaint.Build 即可。重新生成会覆盖副本中的演示资源。
