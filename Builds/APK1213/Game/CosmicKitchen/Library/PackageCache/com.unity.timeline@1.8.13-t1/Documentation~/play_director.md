# Playable Director 组件

Playable Director 组件存储 Timeline 实例与 Timeline Asset 之间的链接。Playable Director 组件控制 Timeline 实例何时播放、Timeline 实例如何更新其时钟，以及 Timeline 实例播放完成后会发生什么。

![Playable Director 组件添加到名为 Ground 的 GameObject。该 GameObject 与 GroundCTL Timeline Asset 关联。](images/timeline_inspector_playable_director.png)

_Playable Director 组件添加到名为 Ground 的 GameObject。该 GameObject 与 GroundCTL Timeline Asset 关联。_

Playable Director 组件还显示关联 Timeline Asset（**Playable** 属性）中为场景中 GameObject 制作动画的 tracks 列表。Timeline Asset tracks 与场景中 GameObject 之间的链接称为 **binding** 或 **Track binding**。有关 binding 以及 Timeline Asset 与 Timeline 实例之间关系的更多信息，请参阅 [Timeline 概述](tl_about.md)。

|**属性**||**描述**|
|:---|:---|:---|
|**Playable**||将 Timeline Asset 与场景中的 GameObject 关联。<br />建立此关联时，会为所选 Timeline Asset 创建 Timeline 实例。创建 Timeline 实例后，可以使用 Playable Director 组件中的其他属性控制该实例，并选择场景中哪些 GameObject 由 Timeline Asset 制作动画。|
|**Update Method**||设置 Timeline 实例用于更新其时间设置的时钟源。|
||DSP|选择此项可进行采样精确的音频调度。选中后，Timeline 实例使用与处理音频相同的时钟源。DSP 表示 digital signal processing。|
||Game Time|选择此项可使用与游戏时钟相同的时钟源。此时钟源受 [时间缩放](https://docs.unity3d.com/Manual/TimeFrameManagement.html) 影响。|
||Unscaled Game Time|选择此项可使用与游戏时钟相同的时钟源，但不受时间缩放影响。|
||Manual|选择此项表示不使用时钟源，而是通过脚本手动设置时钟时间。|
|**Play on Awake**||Timeline 实例是否在 game play 启动时播放。默认情况下，Timeline 实例设置为场景开始播放时立即开始。要禁用默认行为，请在 Playable Director 组件中禁用 Play on Awake 选项。|
|**Wrap Mode**||Timeline 实例结束播放时的行为。|
||Hold|播放 Timeline 实例一次，并保持在最后一帧，直到播放被中断。|
||Loop|重复播放 Timeline 实例，直到播放被中断。|
||None|播放 Timeline 实例一次。|
|Initial Time||Timeline 实例开始播放的时间（以秒为单位）。Initial Time 会在 Timeline 实例实际开始之前添加以秒为单位的延迟。例如，当 Play On Awake 启用且 Initial Time 设置为 5 秒时，如果单击 Unity Toolbar 中的 Play 按钮，[Play Mode](https://docs.unity3d.com/Manual/GameView.html) 会启动，Timeline 实例会在 5 秒后开始。|
|**Current Time**||根据 Timeline 窗口中的 Timeline 实例查看时间进度。Current Time 字段与播放头位置字段匹配。<br />当 Timeline 窗口隐藏时，请使用 Current Time 字段。在 Timeline Playback mode 中或 Unity 处于 Game Mode 时，Current Time 字段会出现在 Playable Director 组件中。|
|**Bindings**||显示场景中 GameObject 与关联 Timeline Asset（Playable 属性）中 tracks 之间的链接。Bindings 区域分为两列：<br />第一列列出 Timeline Asset 中的 tracks。每条 track 由图标及其 track 类型标识。<br />第二列列出链接（或绑定）到每条 track 的 GameObject。<br />Bindings 区域不会列出 Track groups、Track sub-groups，或不为 GameObject 制作动画的 tracks。Timeline 窗口会在 [轨道列表](trk_list_about.md) 中显示相同的 bindings。|
