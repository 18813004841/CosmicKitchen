# 定位片段

要定位 clip，请选择 Mix 模式作为 clip 编辑模式。选择一个 clip，并将鼠标悬停在 clip 中间。当光标变为位置光标时，单击并拖动 clip 到新位置。

拖动时，黑线表示正在定位的 clips 选择。Timeline ruler 会显示正在定位的选中 clips 的开始时间和结束时间。

![选择 Mix 模式（A）。选择并拖动以定位 clip（B）。](images/timeline_clips_positioning.png)

_选择 Mix 模式（A）。选择并拖动以定位 clip（B）。_

默认情况下，当坐标以定位片段时，片段视图中会启用 Snap to Frame 和 Edge Snap。可以在 [Timeline Settings](tl_settings.md) 菜单中更改这些捕捉设置。

也可以将 clip 移动到另一个相同类型的 track。将 clip 从当前 track 拖出，白色虚影会指示 clip 将被移动到哪里。如果将 clip 拖到无法放置的位置，虚影会变成红色，表示不能在该区域释放 clip。例如，不能将 clip 拖到没有 track 的位置。

![如果尝试将 clip 移动到无效区域，正在移动的选择的虚影会以红色绘制](images/timeline_clips_position_invalid.png)

_如果尝试将 clip 移动到无效区域，正在移动的选择的虚影会以红色绘制_

可以定位同一 track 上的 clips 选择，也可以定位不同 tracks 上的 clips 选择。不限于一次只定位一个 clip。当在多个 tracks 上定位 clips 选择时，同样适用 edge snapping 规则和无效区域限制。

## 使用 Inspector 窗口定位片段

可以使用[Inspector 窗口定位片段](insp_clp.md)。要使用 Inspector 窗口定位片段，请选择一个片段，并使用 Inspector 窗口中的 Clip Timing 属性更改其 **Start** 属性。

![动画片段的 Clip Timing 属性](images/timeline_clips_anim_clip_timing.png)

_动画片段的片段定时属性_

更改开始值对相邻 clips 的影响取决于所选的 clip 编辑模式。

## 在不同片段编辑模式中定位片段

并不限于在选择 Mix 模式作为 clip 编辑模式时定位 clips。也可以在 Ripple 模式和 Replace 模式中定位 clips。区别在于每个 clip 编辑模式对 clips 被移动所在 tracks 上相邻 clips 的影响：

* 在 Mix 模式中定位 clips 会在相交的 clips 之间创建混合。
* 在 Ripple 模式中定位片段会波纹后续片段，同时保留片段之间的间隙。
* 在替换模式中定位片段会剪切或替换相交的片段。

## 使用 Timeline 播放头定位片段

可以通过在 Timeline 播放头位置插入帧来定位 clips。为此，请将 Timeline 播放头移动到要插入帧的位置。

![要从第 40 帧开始插入帧，请将 Timeline 播放头移动到第 40 帧](images/timeline_playhead_insert_before.png)

_要从第 40 帧开始插入帧，请将 Timeline 播放头移动到第 40 帧_

在片段视图上方的 Timeline 标尺上单击 Timeline 播放头的鼠标右键，选择**插入** &gt; **帧**，然后选择帧数。

![要插入 25 帧，请单击 Timeline 播放头的鼠标右键，并选择 **Insert** &gt; **Frame**，然后选择 25 帧](images/timeline_playhead_insert_menu.png)

_要插入 25 帧，请单击 Timeline 播放头的鼠标右键，并选择**插入** &gt; **帧**，然后选择 25 帧_

这会在 Timeline 播放头位置向 Timeline Asset 插入帧。插入帧只需重新定位在 Timeline 播放头位置**之后**开始的片段。

![只有在 Timeline 播放头之后开始的 clips 会被移动。在此示例中，在第 40 帧插入 25 帧会影响 Clip 1B、Clip 2B 和 Clip 2C。](images/timeline_playhead_insert_100_after.png)

_只有在 Timeline 播放头之后开始的 clips 会被移动。在此示例中，在第 40 帧插入 25 帧会影响 Clip 1B、Clip 2B 和 Clip 2C。_
