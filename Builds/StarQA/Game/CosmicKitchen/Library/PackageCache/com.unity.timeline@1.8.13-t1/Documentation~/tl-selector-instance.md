# Timeline Selector

使用 Timeline Selector 选择要在 Timeline 窗口中查看、修改或预览的 Timeline 实例。要选择 Timeline 实例，请单击 Timeline Selector 并从当前场景中的 Timeline 实例列表中进行选择。

![](images/anno-tl-selector.png)

**(A)**Timeline Selector 和 Timeline 实例的菜单。菜单用复选标记指示选定的 Timeline 实例。<br/>**(B)**Timeline 标题。<br/>

每个菜单项和 Timeline 标题显示当前场景中 Timeline Asset 及其关联的 GameObject 的名称。例如，名为 `GroundATL` 的 Timeline Asset 与 `Ground` GameObject 关联。在本例中，Timeline 标题显示 `GroundATL (Ground)`。

## 子 Timeline 实例

当编辑子 Timeline 实例时，Timeline 标题会显示 Timeline 和子 Timeline 实例的面包屑列表。**本地**或**全局**按钮指示 Timeline 标尺是显示本地时间还是全球时间。

![](images/anno-tl-sub-timeline.png)

**(A)** 本地或全局按钮。<br/>**(B)** 子 Timeline 实例。<br/>

## 在本地时间和全球时间之间切换

使用**本地**或**全局**按钮将 Timeline 标尺从全球时间更改为本地时间并返回。此选项仅在用户编辑子 Timeline 实例时出现。

![](images/tl-sub-local.png)

_本地显示相对于子 Timeline 的 Timeline 标尺_

单击“**本地**”将 Timeline 标尺切换为全球时间。全局时间相对于主 Timeline 实例中子 Timeline 的控制片段。例如，如果控制片段放置在主 Timeline 上的第 70 帧，则在编辑子 Timeline 时，Timeline 标尺从第 70 帧开始。

![](images/tl-sub-global.png)

_全局显示相对于主 Timeline 的 Timeline 标尺_

单击**全局**将 Timeline 标尺切换为本地时间。本地时间是相对于子 Timeline 的。这意味着编辑子 Timeline 时 Timeline 标尺从零开始。
