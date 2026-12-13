# 示例

## Gameplay Sequence Demo

![Gameplay Sequence Demo](images/smpl_gameplay.png)

此示例演示如何使用 Timeline 和内置 tracks 创建一个小型游戏内片段。

### 概述

在此示例中，我们有一个 `Player` 角色先慢跑，然后与另一个角色碰撞。`Player` 角色代表 gameplay character，并使用循环 jog 动画。随后 Timeline 接管 player character，使其与另一个角色碰撞，然后在 Timeline 完成后返回到其原始 gameplay 动画（jog）。请注意，gameplay 动画由 Animator 驱动，并且只会在运行时播放。使用 Timeline 预览时，角色在运行时部分会处于 T-Stance 姿势。

### Timeline 结构

此示例使用以下 tracks：Activation、Animation、Audio、Control 和标记轨道。`GameplaySequence` timeline 被组织到以下 groups 中：`Building`、`Lights`、`Cameras`、`Characters`、`Audio` 和 `Props`。

#### *Building group*

此 group 包含两条控制轨道 s：`Building Spawn` 会生成 building prefab，`Building Particles` 会控制场景中的两个 particle systems（`ElectricalSparks` 和 `SandSwirlsEffect`）。

#### *Lights group*

 此 group 包含两条动画轨道 s；一条用于 Sun light，另一条用于 flickering light。两条 tracks 都在 Unity 中制作动画，可以通过启用 curves 图标或双击 track Open Animation 窗口来查看 curves。`Sun light` 在 Rotation（sunrise）上制作动画，`Point light` 有一条尖峰状的 `Intensity` curve。

#### *Cameras group*

此 group 包含两个 cameras：使用动画轨道的 `Main camera`，以及使用激活轨道的 `Follow camera`。`Main Camera` 有一条用于连续移动的动画曲线（可通过启用 curves 图标查看），以及两条 override tracks，每个角色一条。override tracks 上的 clips 具有固定 camera shot 的静态值。`Follow camera` 只是 Player 角色根的父级子对象，并会在 follow-cam shots 中激活。

#### *Characters group*

第一条 track 是 `Player` 角色的动画轨道。注意 clip pre 和 post 外推设置为 `None`，这意味着在这些间隙期间角色不会受 timeline 影响。在运行时，这些间隙表示 `Player` 角色会使用其 Animator 状态，即 jog。第二条 track 是第二个角色的激活轨道，使其出现在场景中。第三条也是最后一条 track 是第二个角色的动画轨道。在此 track 上，第二个角色从一个 clip 混合到另一个 clip，从而创建影片序列。

#### *Audio group*

此 group 包含四条音频轨道：`Player`、`crickets`、`neon-light` 和 `character2`。`Player` track 有 jog/breathing 和 bump clip。`crickets` track 有 pan 和 volume 动画曲线（可通过启用 curves 图标查看）。`neon-light` 声音用于 flickering `Point` light。`Character2` track 包含第二个角色的所有 audio clip。

#### *Props group*

此 group 为 `Table` 和 `Can` 制作动画。第一条激活轨道使 `Table` 出现在场景中。第二条激活轨道使 `Can` 的 static version 出现在场景中。第三条 track 是动画轨道，用于制作 table bump 动画。最后一条 track 是控制轨道，带有 can 动画的 sub-timeline。当控制片段开始时，can 的 static version 会被禁用，并替换为 animated version。双击控制轨道 clip 会进入 `Can` sub-timeline。

#### `Can` Sub-Timeline

此 sub-timeline 包含一条动画轨道，用于 can 从 table 滚落并在地面上弹跳；一条音频轨道，用于音效；以及一条控制轨道，用于液体 particles 从 can 中溅出。

#### 标记轨道

在 Timeline 窗口中，时间 ruler 下方有一条标记轨道，在第 1200 帧处有一个 Signal。这是 Signal marker，会在 timeline 完成 gameplay jog 后触发 `Player` 上的 jog audio clip。

## 自定义示例

![自定义示例](images/smpl_custom.png)

此示例包含 tracks、clips、markers 和 actions，演示如何以不同方式扩展和自定义 timeline。

* [Annotation](smpl_custom_annotation.md)：提供一个可用作书签的 marker。
* [Video track](smpl_custom_video.md)：提供一条可播放 video clips 的 track。
* [Time dilation track](smpl_custom_time.md)：提供一条可用于调整 Unity 全局 `Time.timeScale` 的 track。
* [Tween track](smpl_custom_tween.md)：提供一条可用于简单变换移动的 track。
* [Text track](smpl_custom_text.md)：提供一条可使用 TextMeshPro Text 组件在屏幕上显示不同消息的 track。

### Demo

![自定义演示](images/smpl_custom_demo.png)

包含一个演示 timeline，用于展示以上所有示例。
