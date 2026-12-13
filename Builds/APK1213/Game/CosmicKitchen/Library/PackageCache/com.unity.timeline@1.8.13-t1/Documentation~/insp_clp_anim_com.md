# 动画片段通用属性

使用 Inspector 窗口可以更改动画片段的通用属性。动画片段的通用属性包括其名称、时间设置、播放速度、混合属性和外推设置。

![在 Timeline 窗口中选择动画片段时的 Inspector 窗口](images/timeline_inspector_animation_clip_common.png)

_在 Timeline 窗口中选择动画片段时的 Inspector 窗口_

## Display Name

Timeline 窗口中显示的动画片段名称。

## Clip Timing 属性

使用 **Clip Timing** 属性可以定位动画片段、更改持续时间、更改 ease-in 和 ease-out 持续时间、选择外推模式，并调整播放速度。

大多数时间设置属性同时以秒 (s) 和帧 (f) 表示。指定秒时，**Clip Timing** 属性接受小数值。指定帧时，属性只接受整数值。例如，如果尝试在帧 (f) 字段中输入 12.5，Inspector 窗口会将该值设置为 12 帧。

根据[所选 clip 编辑模式](clp_about.md)，更改 **Start**、**End** 或 **Duration** 可能会混合、ripple 或 replace 同一 track 上的动画片段。

|**属性**|**描述**|
|:---|:---|
|**Start**|clip 开始的帧或时间（以秒为单位）。更改 Start 会更改 clip 在 Timeline Asset 中其 track 上的位置。<br />更改 Start 也会影响 End。更改 Start 会将 End 设置为新的 Start 值加上 Duration。|
|**End**|clip 结束的帧或时间（以秒为单位）。<br />更改 End 也会影响 Start。更改 End 会将 Start 设置为新的 End 值减去 Duration。|
|**Duration**|clip 的持续时间，以帧或秒为单位。<br />更改 Duration 也会影响 End。更改 Duration 会将 End 设置为 Start 值加上新的 Duration。|
|**Ease In Duration**|设置 clip ease in 所需的秒或帧数。如果 clip 开头与另一个 clip 重叠并混合，则 Ease In Duration 不能编辑，而是显示 clips 之间混合的持续时间。请参阅[混合 clips](clp_blend.md)。|
|**Ease Out Duration**|设置 clip ease out 所需的秒或帧数。如果 clip 结尾与另一个 clip 重叠并混合，则 Ease Out Duration 不能编辑，而是显示 clips 之间混合的持续时间。在这种情况下，请修剪或定位 clip 来更改 clips 之间混合的持续时间。请参阅[混合 clips](clp_blend.md)。|
|**Clip In**|设置 source clip 应从何处开始播放的偏移。例如，要播放 30 秒动画片段的最后 10 秒，请将 Clip In 设置为 20 秒。|
|**Speed Multiplier**|Clip 播放速度的倍数。此值必须大于 0。更改此值会更改 clip 的持续时间。|

## Animation Extrapolation

使用 **Animation Extrapolation** 属性可以设置动画片段前后的间隙外推。术语**间隙外推**指动画轨道如何近似或延伸 track 上动画片段之前、之间和之后间隙中的动画数据。

用于[设置动画片段之间间隙外推](clp_gap_extrap.md) 的属性有两个。**Pre-Extrapolate** 属性仅对动画片段显示。

|**属性**|**描述**|
|:---|:---|
|**Pre-Extrapolate**|控制动画片段之前间隙中的动画数据如何近似。Pre-Extrapolate 属性会影响动画片段的 easing-in。|
|**Post-Extrapolate**|控制动画片段之后间隙中的动画数据如何延伸。Post-Extrapolate 属性会影响动画片段的 easing-out。|


## Blend Curves

使用 **Blend Curves** 可以自定义 outgoing 和 incoming 动画片段之间的过渡。有关如何混合 clips 和自定义 Blend Curves 的详细信息，请参阅[混合 clips](clp_blend.md)。

对 clips 执行 easing-in 或 easing-out 时，使用 **Blend Curves** 自定义动画片段 ease-in 或 ease-out 的 curve。详情请参阅[对 clips 进行 easing-in 和 easing-out](clp_ease.md)。
