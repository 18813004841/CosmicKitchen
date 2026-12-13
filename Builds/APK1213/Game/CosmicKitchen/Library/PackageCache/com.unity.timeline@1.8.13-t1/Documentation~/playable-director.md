# Playable Director 组件

Playable Director 组件存储 Timeline 实例和 Timeline Asset 之间的链接。 Playable Director 组件控制 Timeline 实例何时播放、Timeline 实例如何更新其时钟以及 Timeline 实例完成播放时会发生什么。

![](images/playable-director.png)

_Playable Director 组件添加到名为 `Ground` 的 GameObject 中。 GameObject 与 `GroundCTL` Timeline Asset。_ 相关联

Playable Director 组件还显示来自关联的 Timeline Asset （**Playable** 属性）的轨道列表，这些轨道对场景中的 GameObject 进行动画处理。场景中 Timeline Asset 轨道和 GameObject 之间的链接称为**绑定**或**轨道绑定**。有关 Timeline Asset 和 Timeline 实例之间的绑定和关系的更多信息，请参阅[Timeline Asset 和实例主题](tl-overview.md)。

|**属性**||**描述**|
|:---|:---|:---|
|**可播放**||将场景中的 Timeline Asset 与 GameObject 关联起来。当进行此关联时，将为选定的 Timeline Asset 创建一个 Timeline 实例。|
|**更新方法**||设置 Timeline 实例用于更新其计时的时钟源。|
||DSP|选择样本准确的音频调度。选择后，Timeline 实例将使用处理音频的相同时钟源。 DSP 代表数字信号处理。
||游戏时间|选择使用与游戏时钟相同的时钟源。该时钟源受[时间缩放](https://docs.unity3d.com/Manual/TimeFrameManagement.html)影响。|
||未缩放游戏时间|选择使用与游戏时钟相同的时钟源，但不受时间缩放的影响。|
||手动|选择不使用时钟源并通过脚本手动设置时钟时间。|
|**Play on Awake**||启动游戏时是否播放 Timeline 实例。默认情况下，Timeline 实例设置为在场景开始播放时立即开始。要禁用默认行为，请禁用“唤醒时播放”。|
|**换行模式**||Timeline 实例结束播放时的行为。|
||Hold|播放 Timeline 实例一次并保留最后一帧，直到播放中断。|
||循环|重复播放 Timeline 实例，直到播放中断。|
||无|播放 Timeline 实例一次。|
|**初始时间**||Timeline 实例开始播放的时间（以秒为单位）。 “初始时间”会在 Timeline 实例实际开始之前添加以秒为单位的延迟。<br/><br/>例如，当启用“唤醒时播放”且“初始时间”设置为五秒时，如果单击 Unity 工具栏中的“播放”，[播放模式](https://docs.unity3d.com/Manual/GameView.html) 将启动，Timeline 实例将在五秒后开始。|
|**当前时间**||根据 Timeline 窗口中的 Timeline 实例显示时间的进展。当 Timeline 窗口隐藏时，使用当前时间字段。<br/><br/> 当处于 Timeline 播放模式或 Unity 处于游戏模式时，当前时间字段出现在 Playable Director 组件中。当前时间字段与播放头位置字段匹配。
|**绑定**||显示场景中 GameObject 之间的链接以及来自关联 Timeline Asset （可播放）的轨道。绑定区域分为两列：<br/><br/> 第一列列出了 Timeline Asset 中的轨道。每个轨道均由图标及其轨道类型标识。选择一个轨道以在 Project 窗口。<br/><br/> 中显示其 Timeline Asset。第二列列出了链接（或绑定）到每个轨道的 GameObject。选择 GameObject 以显示其在层次结构视图中的位置。<br/><br/> 绑定区域不会列出轨道组、轨道子组或未链接到 GameObject 的轨道。|
