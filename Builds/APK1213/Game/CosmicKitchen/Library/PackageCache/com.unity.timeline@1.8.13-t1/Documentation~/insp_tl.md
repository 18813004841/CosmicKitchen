# 设置 Timeline Asset 属性

使用 Inspector 窗口可以为所选 Timeline Asset 设置帧率、持续时间模式和 fixed length。从 Project 窗口中选择 Timeline Asset 可查看其属性。

![在 Project 窗口中选择 Timeline Asset 时的 Inspector 窗口](images/timeline_inspector_timeline.png)

_在 Project 窗口中选择 Timeline Asset 时的 Inspector 窗口_

|**属性**||**描述**|
|:---|:---|:---|
|**Frame Rate**||设置 Timeline Asset 及其 Timeline 实例的参考帧率。更改 Frame Rate 可将 clips 对齐到精确帧，但更改 Frame Rate 只是视觉上的，不会影响播放速度、关键帧、tracks 或 clips。<br /><br/>Timeline 支持以下标准帧率：24 (PAL)、25 (NTSC)、30、50 和 60。Timeline 还支持从 1e-6 到 1000 的自定义帧率。<br /><br />要设置自定义帧率，请为 Frame Rate 属性输入非标准帧率。在 [Timeline Settings](tl_settings.md) 菜单中，Custom 菜单项会启用，并自动为 Timeline 实例选中。Custom 菜单项会在括号中显示自定义帧率。|
| **Duration Mode**||选择 Timeline Asset 的持续时间是延伸到最后一个 clip 的结尾，还是在特定时间或帧处结束。|
||Based On Clips|基于最后一个 clip 的结尾设置 Timeline Asset 的长度。|
||Fixed Length|将 Timeline Asset 的长度设置为特定数量的秒或帧。|
| **Duration**||当 Duration Mode 设置为 Based on Clips 时，显示 Timeline Asset 的长度，以秒和帧表示。<br /><br/>当 Duration Mode 设置为 Fixed Length 时，将 Timeline Asset 的长度设置为特定数量的秒或帧。|
