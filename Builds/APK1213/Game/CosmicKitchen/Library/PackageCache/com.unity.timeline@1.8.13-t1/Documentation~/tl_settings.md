# Timeline 设置

使用 Timeline 设置可以选择 Timeline 窗口和 Timeline Asset 设置，例如测量单位、持续时间模式、音频波形和窗口吸附设置。

![单击 Timeline 窗口中的齿轮图标以查看 Timeline 设置菜单](images/timeline_cog_menu.png)

_单击 Timeline 窗口中的齿轮图标以查看 Timeline 设置菜单_

## Time Unit

选择 **Frames**、**Timecode** 或 **Seconds**，将 Timeline 窗口设置为以该格式显示时间。Timecode 会以秒显示时间，秒以下值以帧显示。

## Duration Mode

使用 **Duration Mode** 设置 Timeline Asset 的持续时间是延伸到最后一个 clip 的结尾（**Based On Clips**），还是在特定时间或帧处结束（**Fixed Length**）。当 **Duration Mode** 设置为 **Fixed Length** 时，请使用以下方法之一更改 Timeline Asset 的长度：

* 在 Project 窗口中选择 Timeline Asset，并使用 Inspector 窗口以秒或帧设置 Duration。
* 在 Timeline 窗口中拖动 timeline 上的蓝色 marker。蓝色 marker 表示 Timeline Asset 的结尾。蓝线表示 Timeline Asset 的持续时间。

![Timeline Asset 的持续时间（A）和结束 marker（B）](images/timeline_duration_mode.png)

_Timeline Asset 的持续时间（A）和结束 marker（B）_

## Frame Rate

选择 **Frame Rate** 下的一个选项，以设置 Timeline ruler 的测量单位。更改 Frame Rate 可将 clips 对齐到精确帧，但更改 Frame Rate 只是视觉上的，不会影响播放速度、关键帧、tracks 或 clips。列出的标准帧率包括：Film (24 fps)、PAL (25 fps)、NTSC (29.97 fps)、30、50 或 60。

Timeline 支持从 1e-6 到 1000 的自定义帧率。要设置自定义帧率，必须使用 [Timeline Asset 设置](insp_tl.md) 中的 **Frame Rate** 属性。当 Timeline Asset 设置为自定义帧率时，Custom 菜单项会启用，并自动为 Timeline 实例选中。Custom 菜单项会在括号中显示自定义帧率。

## Show Audio Waveforms

启用 **Show Audio Waveforms** 可绘制所有音频 track 上所有音频 clip 的波形。例如，在手动定位脚步声音频片段与人形角色行走的动画片段时，可以使用音频波形作为参考。禁用 **Show Audio Waveform** 可隐藏音频波形。**Show Audio Waveforms** 默认启用。

## Enable Audio Scrubbing

**Enable Audio Scrubbing** 可在拖动 Timeline 播放头时播放音频。

禁用 **Enable Audio Scrubbing** 可在拖动 Timeline 播放头时停止播放音频。禁用后，Timeline 只会在 [Timeline Playback mode](tl_play_cntrls.md#playbutton) 中播放音频。

## Snap to Frame

启用 **Snap to Frame** 可按帧操作 clips、预览 Timeline 实例、拖动 Timeline 播放头，以及定位 Timeline 播放头。禁用 **Snap to Frame** 可使用子帧。**Snap to Frame** 默认启用。

例如，当 **Snap to Frame** 被禁用，并且拖动 Timeline 播放头时，它会在帧之间移动播放头。[播放头位置](tl_play_cntrls.md#playheadlocation)的格式会根据 Timeline 窗口设置为 **Seconds**、**Timecode** 还是 **Frames** 而不同：

* 当 Timeline 窗口设置为 **Frames** 时，播放头位置显示帧和子帧。例如，8 帧和 34 子帧会显示为 8.34。
* 当 Timeline 窗口设置为 **Timecode** 时，播放头位置显示秒、帧和子帧。例如，6 秒、17 帧和 59 子帧会显示为 6:17 [.59]。
* 当 Timeline 窗口设置为 **Seconds** 时，播放头位置显示秒。例如，6.5 秒会显示为 6:50。

在子帧级别操作 clip、预览 Timeline 实例和定位播放头，对于尝试将动画和效果与音频同步很有用。许多高端音频处理软件产品会以子帧精度创建音频波形。

## Edge Snap

启用 **Edge Snap** 选项，可以在定位、修剪和创建混合时 snap clips。

启用后，当 clip 的开头或结尾被拖动到距离 Timeline 播放头、同一 track 上 clip 的开头或结尾、另一条 track 上 clip 的开头或结尾，或整个 Timeline 实例的开头或结尾 10 像素以内时，Timeline 窗口会将其 snap。start guide 或 end guide 会以白色重绘，表示 clip 已 snap 到另一个 clip 或 Timeline 播放头的 edge。

禁用 **Edge Snap** 可以创建更精确的混合、ease-ins 或 ease-outs。**Edge Snap** 默认启用。
