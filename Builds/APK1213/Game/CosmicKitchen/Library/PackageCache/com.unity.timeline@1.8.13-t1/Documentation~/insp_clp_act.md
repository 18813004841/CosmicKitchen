# 激活片段属性

使用 Inspector 窗口可以更改激活片段的名称及其 **Clip Timing**。

![在 Timeline 窗口中选择激活片段时的 Inspector 窗口](images/timeline_inspector_activation_clip.png)

_在 Timeline 窗口中选择激活片段时的 Inspector 窗口_

## Display Name

Timeline 窗口中显示的激活片段名称。默认情况下，每个激活片段都命名为“激活”。

## Clip Timing 属性

使用 **Clip Timing** 属性可以更改激活片段的位置和持续时间。

大多数时间设置属性同时以秒 (s) 和帧 (f) 表示。指定秒来修改 **Clip Timing** 属性时，接受所有小数值。指定帧时，只接受整数值。例如，如果尝试在帧 (f) 字段中输入 12.5，它会被设置为 12 帧。

根据[所选 clip 编辑模式](clp_about.md)，更改 **Start**、**End** 或 **Duration** 可能会 ripple 或 replace 同一 track 上的激活片段。

|**属性**|**描述**|
|:---|:---|
|**Start**|clip 开始的帧或时间（以秒为单位）。<br />更改 Start 也会影响 End。更改 Start 会将 End 设置为新的 Start 值加上 Duration。|
|**End**|clip 结束的帧或时间（以秒为单位）。<br />更改 End 也会影响 Start。更改 End 会将 Start 设置为新的 End 值减去 Duration。|
|**Duration**|clip 的持续时间，以帧或秒为单位。<br />更改 Duration 也会影响 End。更改 Duration 会将 End 设置为 Start 值加上新的 Duration。|
