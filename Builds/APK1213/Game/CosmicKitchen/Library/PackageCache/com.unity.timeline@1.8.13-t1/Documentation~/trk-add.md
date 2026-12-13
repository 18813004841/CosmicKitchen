# 添加轨道

Timeline 窗口支持多种向轨道列表添加轨道的不同方法。根据用户选择的方法，Timeline 窗口还可以将轨道绑定添加到轨道标头、将片段添加到轨道以及将组件添加到 GameObject。

添加轨道最简单的方法是单击“**添加**”(**+**) 菜单并选择要添加的轨道。用户还可以单击鼠标右键轨道列表的空白区域来添加轨道。

![](images/tl-add-track-menu.png)

_添加 (+) 菜单_

Timeline 支持添加以下轨道：

* **激活**：使用此轨道来控制其绑定的 GameObject 何时处于活动状态。当选择激活轨道时，其[轨道属性 ](insp-trk-act.md) 出现在 Inspector 窗口中。
* **动画**：使用此轨道为 GameObject 和人形动物设置动画。当选择动画轨道时，其[轨道属性 ](insp-trk-anim.md) 出现在 Inspector 窗口中。
* **音频**：使用此轨道播放音频片段。当选择音频轨道时，其[轨道属性 ](insp-trk-audio.md) 出现在 Inspector 窗口中。用户还可以使用 Curves 视图对音频轨道属性 ](curves-overview.md#curvesviewaudiotrack) 进行动画处理。
* **控制**：使用此轨道来安排子 Timeline 或控制粒子系统、Prefab 或使用 ITimeControl 的脚本。控制轨道本身没有轨道属性。相反，控制轨道取决于其控制片段。建议通过将 GameObject 拖到内容视图中来添加控制轨道。有关控制片段和控制轨道的更多信息，请参阅[关于控制片段](insp-clip-control.md#aboutctrlclips)。
* **可播放**：使用此轨道添加 Playable 片段。每个 Playable 片段都绑定到一个使用 [Playables API](https://docs.unity3d.com/Manual/Playables.html) 来创建自定义动画工具、效果或游戏机制的脚本。请注意，脚本必须继承自 `PlayableAsset` 才能被自动检测并创建可播放轨道。有关如何创建自定义可播放轨道的示例，请参阅 [Tween Track 示例](samp-custom-samples.md#tweensamp)。
* **信号**：使用此轨道来调度向其绑定的 GameObject 发送信号的信号发射器。绑定的 GameObject 必须具有具有反应的 Signal Receiver 组件才能成功接收信号并执行反应。信号轨道本身没有轨道属性。

## 拖入轨道列表

将 GameObject 拖到轨道列表的空白区域中，然后从上下文菜单中选择要添加的轨道类型。根据所选轨道的类型，Timeline 窗口执行不同的操作：

* 选择**动画轨道**并且 Timeline 窗口将 GameObject 绑定到动画轨道。如果 GameObject 还没有 Animator 组件，则 Timeline 窗口会为 GameObject 创建一个 Animator 组件。
* 选择**激活轨道**，Timeline 窗口将 GameObject 绑定到激活轨道。在拖动 GameObject 时创建激活轨道时存在一些限制。例如，带有 Playable Director 组件的主 GameObject 不应绑定到激活轨道。因为这与将 Timeline Asset 链接到场景的 GameObject 相同，所以激活和禁用 GameObject 会影响 Timeline 实例的长度。
* 选择**音频轨道**，Timeline 窗口将音频源组件添加到 GameObject 并将该音频源组件绑定到音频轨道。
* 选择**信号轨道**，Timeline 窗口将 GameObject 绑定到信号轨道。如果 GameObject 尚无 Signal Receiver 组件，则 Timeline 窗口会向 GameObject 添加 Signal Receiver 组件。
