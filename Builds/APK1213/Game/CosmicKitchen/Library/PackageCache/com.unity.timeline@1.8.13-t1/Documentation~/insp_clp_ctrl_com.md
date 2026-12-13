# 控制片段通用属性

使用 Inspector 窗口可以更改控制片段的通用属性。控制片段只能在控制轨道中创建。控制片段是一种特殊 clip，根据创建控制片段的方式，它可以控制嵌套 Timeline 实例、Particle System、Prefab 实例或 ITimeControl Script：

* 如果从带有 Playable Director 组件且该组件关联 Timeline Asset 的 GameObject 创建控制片段，则控制片段控制嵌套 Timeline 实例。如果该 GameObject 作为父对象包含其他关联多个 Timeline Asset 的 GameObject，则控制片段会控制多个 Timeline 实例。
* 如果从带有 Particle System 组件的 GameObject 创建控制片段，则控制片段控制 Particle System。
* 如果从链接到 Prefab 的 GameObject 创建控制片段，则控制片段控制 Prefab 实例。
* 如果从带有实现 ITimeControl 接口的脚本的 GameObject 创建控制片段，则控制片段控制 ITimeControl Script。

控制片段的通用属性包括其名称和 Clip Timing 属性。并非所有通用属性都适用于所有类型的控制片段。

![在 Timeline 窗口中选择控制片段时的 Inspector 窗口](images/timeline_inspector_control_clip_common.png)

_在 Timeline 窗口中选择控制片段时的 Inspector 窗口_

## Display Name

Timeline 窗口中显示的控制片段名称。

## Clip Timing 属性

使用 **Clip Timing** 属性可以定位和更改控制片段的持续时间。

大多数时间设置属性同时以秒 (s) 和帧 (f) 表示。指定秒时，**Clip Timing** 属性接受小数值。指定帧时，属性只接受整数值。例如，如果尝试在帧 (f) 字段中输入 12.5，Inspector 窗口会将该值设置为 12 帧。

根据[所选 clip 编辑模式](clp_about.md)，更改控制片段的 **Start**、**End** 或 **Duration** 可能会在同一 track 上创建 insert 或 replace clips。不能在控制片段之间创建混合。

|**属性:**|**描述:**|
|:---|:---|
|**Start**|控制片段开始的帧或时间（以秒为单位）。更改 Start 会更改控制片段在 Timeline Asset 中其 track 上的位置。<br />更改 Start 也会影响 End。更改 Start 会将 End 设置为新的 Start 值加上 Duration。|
|**End**|控制片段结束的帧或时间（以秒为单位）。<br />更改 End 也会影响 Start。更改 End 会将 Start 设置为新的 End 值减去 Duration。|
|**Duration**|clip 的持续时间，以帧或秒为单位。<br />更改 Duration 也会影响 End。更改 Duration 会将 End 设置为 Start 值加上新的 Duration。|
|**Clip In**|设置控制片段从何处开始播放的偏移。Clip In 属性只影响 Particle Systems 和嵌套 Timeline 实例。|
|**Speed Multiplier**|影响控制片段播放速度的速度倍数。此值必须大于 0。Speed Multiplier 属性只影响 Particle Systems 和嵌套 Timeline 实例。|
