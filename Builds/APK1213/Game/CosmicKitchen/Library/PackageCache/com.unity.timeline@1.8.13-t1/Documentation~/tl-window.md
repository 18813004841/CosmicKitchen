# Timeline 窗口

使用 **Timeline 窗口** 直观地排列轨道、片段和标记，以创建过场动画、过场动画和游戏序列。

Timeline 窗口提供了用于控制播放、选择 Timeline 实例、设置 Timeline 选项、管理轨道、添加标记和管理片段的专用区域。

![](images/anno-tl-window.png)

**(A)**[Timeline Preview](tl-preview.md) 和 [Timeline Playback Controls](tl-play-ctrls.md).<br/>**(B)**[Timeline Selector 和实例 ](tl-selector-instance.md).<br/>**(C)**[Timeline 选项](tl-options.md).<br/>**(D)**[轨道列表](trk-list-overview.md) 包括添加 (+) 菜单、编辑模式、Timeline 标记切换以及每个轨道的 [轨道头](trk-header.md) .<br/>**(E)**[内容视图](clip-overview.md) 包括 Timeline 播放头、Timeline 标尺和缩放栏。<br/>

## 访问 Timeline 窗口

要访问 Timeline 窗口，请转至**窗口** &gt; **排序** &gt; **Timeline**。 Timeline 窗口显示的内容取决于用户在 Project 窗口、Hierarchy 窗口或 Scene 视图中选择的内容。

例如，如果选择与 Timeline Asset 关联的 GameObject，则 Timeline 窗口将显示来自 Timeline 实例的 Timeline Asset 和 GameObject 绑定的轨道和片段。

![](images/tl-timeline-instance.png)

_选择与 Timeline Asset 关联的 GameObject 将显示其轨道和片段，以及 Timeline 实例中的绑定_

如果尚未选择 GameObject，Timeline 窗口会通知用户创建 Timeline Asset 和 Timeline 实例的第一步是选择 GameObject。

![](images/tl-no-selection.png)

_未选择 GameObject 时，Timeline 窗口提供说明_

如果选择了 GameObject 并且它不与 Timeline Asset 关联，则 Timeline 窗口提供创建新 Timeline Asset 的选项。此选项还会向选定的 GameObject 添加 Playable Director 组件并创建 Timeline 实例。

![](images/tl-create-timeline-asset.png)

_点击创建，创建一个 Timeline Asset，一个 Timeline 实例，并为选中的 GameObject_添加一个 Playable Director 组件

要使用 Timeline 窗口查看先前创建的 Timeline Asset，请选择 Project 窗口中的 Timeline Asset，然后打开 Timeline 窗口。

Timeline 窗口显示与 Timeline Asset 关联的轨道和片段，但没有与场景中 GameObject 的轨道绑定。此外，Timeline Playback Controls 被禁用，并且没有 Timeline 播放头。

![](images/tl-selected-in-project.png)

在 Project 窗口中选择的 _Timeline Asset 显示其轨道和片段，但没有轨道绑定。 Timeline Playback Controls 已禁用。_

Timeline 窗口使用 Timeline 实例将轨道绑定保存到场景中的 GameObject，而不是 Timeline Asset。有关项目、场景、Timeline 资源和 Timeline 实例之间关系的详细信息，请参阅[Timeline 资源和实例主题](tl-overview.md)。

## 创建子 Timeline

[要创建子 Timeline ](wf-subtimeline.md)，请将与 Timeline 实例关联的 GameObject 拖动到另一个 Timeline 实例中。用户拖入的 Timeline 实例将成为父 Timeline 实例或主 Timeline 实例。与 GameObject 关联的 Timeline 实例成为子 Timeline 实例。

![](images/tl-nesttl-main-timeline.png)

_将链接到 Timeline 实例 (BoardTL) 的 GameObject 拖到另一个 Timeline 实例 (NestTL) 中，以在控制轨道上创建一个子 Timeline 实例作为控制片段_

## 编辑子 Timeline

要编辑子 Timeline 实例，请双击包含子 Timeline 实例的控制片段。

Timeline 窗口切换到子 Timeline 实例，由 Timeline 标题指示，该标题是父 Timeline 实例的名称和 GameObject，后跟子 Timeline 实例的名称和 GameObject。

![](images/tl-boardtl-sub-timeline.png)

_Timeline 标题表明用户正在编辑子 Timeline 实例_

查看子 Timeline 时，使用**本地**或**全局**按钮将 Timeline 标尺从本地时间更改为全球时间。本地或全局按钮记录在[Timeline Selector 主题](tl-selector-instance.md)中，因为它与选择 Timeline 实例相关。
