# 游戏序列演示

Gameplay Sequence Demo 示例演示了如何使用 Unity 的 Timeline 创建复杂的过场动画。

要导入 Gameplay Sequence Demo 场景并打开其 Timeline 实例，请执行以下操作：

1. [将游戏序列演示样本](samp-overview.md)导入到其项目中。
1. 在 Project 窗口中，转到 `Assets/Samples/Timeline/<version>/Gameplay Sequence Demo/Scenes`，其中 `<version>` 是用户安装的 Timeline 包版本。
1. 双击名为 `GameplaySequence` 的场景。
1. 要打开 Timeline 实例，请在 Hierarchy 窗口中选择 `Timeline` GameObject。名为 `GameplaySequence` 的 Timeline 实例显示在 Timeline 窗口中。
1. 如果 Timeline 窗口未打开，请转至**窗口** &gt; **排序** &gt; **Timeline**。

![GameplaySequence Timeline 实例](images/tl-samp-gs-all.png)

_`GameplaySequence` 与 `Timeline` GameObject_ 关联的 Timeline 实例

`GameplaySequence` Timeline 实例使用 [标记轨道](#gs_markers) 和多个激活、动画、音频和控制轨道，这些轨道组织成以下轨道组：

* [建筑轨道组](#gs_building)：包含用于生成建筑物并控制与生成的建筑物相关的粒子效果的轨道。
* [灯光轨道组](#gs_lights)：包含为过场动画中的两个灯光设置动画的轨道：`Sun Light` 和 `Point Light`。
* [相机轨道组](#gs_cameras)：包含在两个相机 GameObject 之间创建相机移动和相机切换的轨道：`Main Camera` 和 `Follow Camera`。
* [角色轨道组](#gs_chars)：包含激活主要 `Player` 角色和次要 `Character2` 角色的动画轨道。
* [音频轨道组](#gs_audio)：包含多个音频轨道
播放与角色、环境和其他效果相关的声音。
* [道具轨道组](#gs_props)：包含多个轨道，用于动画和激活 `Table` 和 `Can` GameObject。 Props Track 组使用 `Can` 子 Timeline 实例来制作 `Can` GameObject 从桌子上弹跳和掉落的动画。

<a name="gs_markers"></a>
## 标记轨道

在 `GameplaySequence` Timeline 实例中，标记轨道在第 1200 帧处包含一个运行时 Signal Emitter。此 Signal Emitter 发出信号以在过场动画结束时播放音频片段。

Signal Receiver 连接到 `Timeline` GameObject。它接收信号并播放 `Player` 角色慢跑的音频片段。此 Signal Receiver 仅在运行时接收信号，并且在预览 Timeline 窗口中的 `GameplaySequence` Timeline 实例时不会播放音频片段。

播放此音频片段的目的是在过场动画结束时提供从过场场景到游戏玩法的音频过渡。

<a name="gs_building"></a>
## 构建轨道组

![](images/tl-samp-gs-building.png)
_建筑轨道组扩展_

建筑轨道组包含以下轨道：

|**轨道**|**描述**|
|:---|:---|
|`Building Spawn` 控制轨道|此轨道包含生成建筑 Prefab 的控制片段。
|`Building Particles` 控制轨道|该轨道使用两个控制片段来添加背景效果。 `ElectricalSparks` 片段在建筑物内产生电火花。 `SandSwirlsEffect` 片段提供建筑物外的旋转沙子效果。


<a name="gs_lights"></a>
## 灯光轨道组

![](images/tl-samp-gs-lights.png)
_Lights Track 组已扩展_

灯光轨道组包含以下轨道：

|**轨道**|**描述**|
|:---|:---|
|`Sun Light` 动画轨道|此轨道以动画方式呈现从夜晚到日出，再到白天的时间流逝。此效果是通过对绑定到 `Sun Light` 轨道的光 GameObject 的旋转进行动画处理来实现的。
|`Point light` 动画轨道|此轨道为 `Building` 模型内的闪烁灯光设置动画。闪烁的灯光效果是通过对绑定到 `Point Light` 轨道的光 GameObject 的 Intensity 属性进行动画处理来实现的。

每个光轨的动画是通过无限片段上的关键帧动画创建的。要查看任一轨道的关键帧动画，请执行以下操作之一：

* 在轨道头中启用 Curves 视图切换。关键帧动画显示在 [Curves View](curves-overview.md)。
* 双击无限片段。关键帧动画 [显示在 Animation 窗口](curves-overview.md#animwindow) 中。

<a name="gs_cameras"></a>
## 摄像机跟踪组

![](images/tl-samp-gs-cameras.png)
_摄像机轨道组已展开_

`Cameras` 轨道组包含以下轨道：

|**轨道**|**描述**|
|:---|:---|
|`Main Camera` 动画轨道|此轨道为 `Main Camera` 相机 GameObject 的相机移动设置动画。相机运动是通过无限片段上的关键帧动画创建的。要查看此关键帧动画，请在轨道头中启用 Curves 视图切换，或双击无限片段以打开 Animation 窗口。
|`Player Shots` 动画覆盖轨道 |该轨道是 `Main Camera` 动画轨道的子轨道。该轨道上的片段会覆盖 `Main Camera` 摄像机的位置和旋转，该摄像机提供主要 `Player` 角色的摄像机镜头。
|`Character2 Shots` 动画覆盖轨道 |该轨道是 `Main Camera` 动画轨道的子轨道。该轨道上的片段会覆盖 `Main Camera` 摄像机的位置和旋转。|
|`Follow Camera` 激活轨道 |该轨道激活 `Follow Camera` GameObject。处于活动状态时，跟随摄像机摄像机的视图将覆盖主摄像机轨道及其动画覆盖轨道。<br/><br/>要在场景中创建此跟随摄像机和摄像机镜头，`Follow Camera` 的父级为 `Player` 角色，以便 `Follow Camera` 摄像机随 `Player` 角色移动。本地位置和旋转偏移被添加到 `Follow Camera` GameObject 中，以便相机镜头从 `Player` 角色的左肩上方进行拍摄。


<a name="gs_chars"></a>
## 角色轨道组

![](images/tl-samp-gs-characters.png)
_扩展了角色轨道组_

`Characters` 轨道组包含以下轨道：

|**轨道**|**描述**|
|:---|:---|
|`Player` 动画轨道|此轨道为 `Player` 角色设置动画。这是过场动画中的主角。<br/><br/>此轨道上的动画片段控制了 `Player` 角色，使 `Player` 与 `Character2` 角色发生碰撞，将 `Player` 撞到桌子上，导致易拉罐掉落并在地板上弹跳，然后将 `Player` 角色的控制返回到 `jog` 动画器状态。<br/><br/>如果尝试在 Timeline 窗口中预览此动画，`Player` 角色在动画片段之前和之后以 T 形姿势显示，因为 `jog` 动画器状态仅在运行时可用。<br/><br/>要预览带有循环慢跑动画的 `Player` 角色，请单击 [在游戏视图中播放](https://docs.unity3d.com/Manual/GameView.html)。
|`Character2` 激活轨道|此轨道激活 `Character2` 角色。 `Character2` 角色是过场动画中的次要角色。|
|`Character2` 动画轨道 |此轨道包含许多动画片段，它们混合在一起为 `Character2` 角色创建跑酷动画序列。该轨道还包括角色之间的碰撞和 `Character2` 向主要 `Player` 角色做手势的动画片段。


<a name="gs_audio"></a>
## 音频轨道组

![](images/tl-samp-gs-audio.png)
_音频轨道组扩大了_

音频轨道组包含以下轨道：

|**轨道**|**描述**|
|:---|:---|
|`Player` 音频轨道|该轨道播放 `jog` 音频片段，其中包含与主要游戏角色相关的慢跑和呼吸声音。当两个角色碰撞时，此音频轨道还会播放 `bump` 音频片段。
|`Sun Light` 音频轨道|此轨道在游戏序列的夜间部分播放 `crickets` 音频片段。 `Sun Light` 音频轨道还具有平移和音量轨道动画。要查看此轨道动画，请启用 `Sun Light` 音频轨道头的 Curves 视图切换。
|`Point Light` 音频轨道|此轨道在 `Character2` 移动、跳跃和穿过建筑模型时播放 `neon_light` 音频片段。 `neon-light` 音频片段用于闪烁 `Point light` 效果。
|`Character2` 音频轨道|此轨道包含 `Character2` 角色在建筑模型中跑酷时的跳跃和呼吸音频片段。当两个角色碰撞时，`Character2` 音频轨道也会播放 `bump` 音频片段。

<a name="gs_props"></a>
## 道具轨道组

![](images/tl-samp-gs-props.png)
_Props Track 组已扩展_

Props Track 组包含以下轨道：

|**轨道**|**描述**|
|:---|:---|
|`Table` 激活轨道|此轨道激活 `Table` GameObject。|
|`StaticCan` 激活轨道|此轨道激活 `Can` GameObject 的静态副本。当桌子碰撞并且 `Can` 子 Timeline 动画开始时，`StaticCan` GameObject 会隐藏。 |
|`TableBase` 动画轨道|此轨道包含一个为桌子凹凸设置动画的无限片段。表格凹凸还会对 `StaticCan` GameObject 进行动画处理，因为 `StaticCan` 的父级是 `TableBase`。此运动导致罐子从桌子上掉下来。
|`Can Sub-Timeline` 控制轨道|此轨道包括一个控制片段，其中包含 `Can` 子 Timeline 实例。 `Can` 子 Timeline 包含一个用于罐头从桌子上滚下并在地面上弹跳的动画轨道、一个用于弹跳罐头音效的音频轨道，以及一个用于罐头弹跳时溅出的液体颗粒的控制轨道。要查看 `Can` 子 Timeline 及其附加三个轨道，请双击控制片段。
