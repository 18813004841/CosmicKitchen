# Timeline Options

使用 Timeline Options 选择 Timeline Asset 设置，例如测量单位、持续时间模式、是否显示标记以及 Timeline 帧率。用户还可以访问 Timeline 首选项。

![](images/tl-gear-icon.png)

_单击 Timeline 窗口中的齿轮图标可查看 Timeline Options 菜单_

Timeline Options 菜单中的项目适用于选定的 Timeline Asset 并影响其 Timeline 实例。有关 Timeline Asset 和 Timeline 实例之间关系的更多信息，请参阅[Timeline Asset 和实例主题](tl-overview.md)。

## 首选项页面

选择打开“首选项”窗口并访问“Timeline 首选项”。Timeline 首选项是适用于 Timeline 窗口的设置，无论选择 Timeline Asset 或 Timeline 实例如何。有关更多信息，请参阅[Timeline 首选项](tl-preferences.md)。

## 帧、Timecode 或秒

选择**帧**、**Timecode** 或**秒**将选定的 Timeline Asset 设置为以该格式显示时间。Timecode 以秒为单位显示时间，以帧为单位显示亚秒值。

## 持续时间模式

使用**持续时间模式**设置 Timeline Asset 的持续时间是延伸到最后一个片段的末尾（**基于片段**），还是在特定时间或帧结束（**固定长度**）。

![](images/anno-duration-mode.png)

_Timeline Asset 持续时间模式设置为固定长度_

**(A)**Timeline Asset。<br/> 的长度 **(B)** 指示 Timeline Asset。<br/> 结尾的蓝色标记

当**持续时间模式**设置为**固定长度**时，使用以下方法之一更改 Timeline Asset 的长度：

* 选择 Project 窗口中的 Timeline Asset 并使用 Inspector 窗口设置持续时间（以秒或帧为单位）。
* 在 Timeline 窗口中，拖动 Timeline 上的蓝色标记。蓝色标记表示 Timeline Asset 的末尾。蓝线表示 Timeline Asset 的持续时间。

## 显示标记

使用**显示标记**选项来展开或折叠 Timeline 标记轨道。此选项可切换轨道列表](trk-list-overview.md) 中的 [Timeline 标记] 开关。

使用 Timeline 标记轨道和其他专用标记轨道来添加和管理[标记和信号](trk-list-overview.md)。

## 帧率

在**帧率**下选择标准帧率之一，以设置 Timeline 标尺的测量单位。更改帧率以在精确帧处对齐片段，但更改帧率只是视觉效果，对播放速度、关键帧、轨道或片段没有影响。

Timeline 支持从 1e-6 到 1000 的自定义帧率。要设置自定义帧率，必须使用 [Timeline Asset 设置](insp-tl-asset.md) 中的**帧率**属性。当 Timeline Asset 设置为自定义帧率时，会自动为 Timeline 实例选择自定义。自定义菜单项在括号中显示自定义帧率。
