# 音频片段属性

使用 Inspector 窗口可以更改音频片段的属性。这些属性包括名称、时间设置、播放速度、混合属性、音频媒体和循环选项。

![在 Timeline 窗口中选择音频片段时的 Inspector 窗口](images/timeline_inspector_audio_clip.png)

_在 Timeline 窗口中选择音频片段时的 Inspector 窗口_

## Display Name

Timeline 窗口中显示的音频片段名称。这不是 Unity 用于波形的音频文件名称。有关音频文件属性的信息，请参阅下方的 **Audio Playable Asset**。

## Clip Timing 属性

使用 **Clip Timing** 属性可以定位音频片段、更改持续时间、更改 ease-in 和 ease-out 持续时间，并调整播放速度。

大多数时间设置属性同时以秒 (s) 和帧 (f) 表示。指定秒时，**Clip Timing** 属性接受小数值。指定帧时，属性只接受整数值。例如，如果尝试在帧 (f) 字段中输入 12.5，Inspector 窗口会将该值设置为 12 帧。

根据[所选 clip 编辑模式](clp_about.md)，更改 **Start**、**End** 或 **Duration** 可能会混合、ripple 或 replace 同一 track 上的音频片段。

|**属性**|**描述**|
|:---|:---|
|**Start**|clip 开始的帧或时间（以秒为单位）。更改 Start 属性会更改 clip 在 Timeline Asset 中其 track 上的位置。<br />更改 Start 也会影响 End。更改 Start 会将 End 设置为新的 Start 值加上 Duration。|
|**End**|clip 结束的帧或时间（以秒为单位）。<br />更改 End 也会影响 Start。更改 End 会将 Start 设置为新的 End 值减去 Duration。|
|**Duration**|clip 的持续时间，以帧或秒为单位。<br />更改 Duration 也会影响 End。更改 Duration 会将 End 设置为 Start 值加上新的 Duration。|

## Blend Curves

使用 **Blend Curves** 可以自定义 outgoing 和 incoming 音频片段之间的 fade-in 和 fade-out。有关如何混合 clips 和自定义 Blend Curves 的详细信息，请参阅[混合 clips](clp_blend.md)。

对音频片段执行 easing-in 或 easing-out 时，使用 **Blend Curves** 自定义音频片段 fade-in 或 fade-out 的 curve。详情请参阅[对 clips 进行 easing-in 和 easing-out](clp_ease.md)。

## Audio Playable Asset

使用 **Audio Playable Asset** 属性可以选择音频片段使用的音频文件，并设置所选音频片段是循环（启用 **Loop**）还是播放一次（禁用 **Loop**）。
