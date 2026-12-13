# 轨道头

选择 Timeline Asset 后，使用轨道头重命名轨道、显示音频轨道的 Curves 视图或锁定和静音频轨道道。

选择带有 Timeline 实例的 GameObject 时，使用轨道头设置轨道绑定或重命名轨道、启用 Avatar 蒙版、显示 Curves 视图、记录关键帧动画、显示轨道标记或锁定和静音频轨道道。

![](images/anno-track-header.png)

当选择具有 Timeline 实例的 GameObject 时，动画轨道的 _轨道头

**(A)**[彩色重音符号和图标](#accenticon) 提供轨道信息并指示轨道错误或警告。<br/>**(B)**[轨道名称或其绑定](#tracknameorbinding)<br/>**(C)** 使用头像遮罩、Curves 视图和记录切换来[启用动画轨道之间的遮罩](wf-anim-override.md)、[显示和编辑动画片段或音频轨道的动画曲线](curves-overview.md)，以及[记录基本动画](wf-record-anim.md).<br/>]**(D)** 启用轨道标记切换以扩大轨道上标记的大小并使标记可选择。禁用轨道标记切换以折叠标记并使它们不可选择。<br/>**(E)** 使用“锁定”和“静音”切换开关来[锁定和静音频轨道道](trk-lock-mute.md).<br/>**(F)** 更多(⋮)菜单<br/>

<a name="accenticon"></a>
## 彩色重音和图标

每个轨道标题都有一个彩色重音，用于标识轨道类型及其片段：

* 激活轨道为绿色。使用激活轨道添加激活片段，该片段在绑定 GameObject 处于活动状态时设置。 GameObject 绑定到激活轨道。
* 动画轨道为蓝色。使用动画轨道添加动画片段来为绑定 GameObject 制作动画。使用动画轨道及其动画片段来[记录基本动画](wf-record-anim.md) 或[为人形机器人制作动画](wf-anim-human.md)。
* 音频轨道为橙色。使用音频轨道添加音频片段来播放背景音乐或音效。每个音频片段都绑定到一个音频波形。播放每个波形的音频源绑定到音频轨道。
* 控制轨道为绿松石色。使用控制轨道添加控制片段，它们是控制子 Timeline 实例、粒子系统、Prefab 实例或 ITimeControl 脚本的特殊片段。 [控制片段的创建方式](insp-clip-control.md) 决定了它控制的内容。
* 可播放轨道为白色。使用可播放轨道添加 Playable 片段。每个 Playable 片段都绑定到一个使用 [Playables API](https://docs.unity3d.com/Manual/Playables.html) 来创建自定义动画工具、效果或游戏机制的脚本。

每个轨道头也由一个图标标识。如果轨道存在绑定错误、其绑定 GameObject 被禁用，或者发生其他与轨道相关的错误，则此图标将切换为错误或警告图标。将鼠标悬停在此图标上会显示错误或警告消息。

例如，如果动画轨道绑定到​​禁用的 GameObject，则图标会切换为警报图标。

![](images/tl-alert-icon.png)

_警报图标表示 RedCube 绑定 GameObject 已禁用。将鼠标悬停在图标上可查看警告的说明。_

<a name="tracknameorbinding"></a>
## 轨道名称或绑定

选择 Timeline 实例后，根据轨道类型，轨道标题会显示轨道名称或轨道绑定。

要重命名具有轨道名称的轨道，请单击轨道名称，键入新名称，然后按 Return 键。用户还可以在设置 [轨道属性](insp-trk.md) 时重命名 Inspector 窗口中的轨道。

要选择或更改轨道绑定，请单击选择器（圆圈）以从场景中的 GameObject 列表中进行选择。此列表仅包含具有动画器组件的 GameObject。

要查看绑定到轨道的 GameObject，请单击轨道绑定，链接的 GameObject 将在层次结构视图中指示。

轨道绑定保存到与链接到 Timeline Asset 的 GameObject 关联的 Playable Director 组件。有关 Timeline Asset 和 Timeline 实例之间关系的更多信息，请参阅[Timeline Asset 和实例主题](tl-overview.md)。
