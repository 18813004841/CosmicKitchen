# Timeline Playback Controls

要播放 Timeline 实例并控制 Timeline 播放头的位置，请使用 Timeline Playback Controls。

![Timeline Playback Controls](images/timeline_playback_controls.png)

_Timeline Playback Controls_

## Timeline Start 按钮

![](images/timeline_start_button.png)

要将 Timeline 播放头移动到 Timeline 实例的开始位置，请单击 Timeline Start 按钮，或按住 Shift 键并按逗号键 (,)。

## 上一帧按钮

![](images/timeline_previous_frame_button.png)

要将 Timeline 播放头移动到上一帧，请单击上一帧按钮，或按逗号键 (,)。

<a name="playbutton"></a>
## Timeline Play 按钮

![](images/timeline_play_button.png)

要在 Timeline Playback mode 中预览 Timeline 实例，请单击 Timeline Play 按钮，或按空格键。Timeline Playback mode 会执行以下操作：

* 从 Timeline 播放头的当前位置开始播放，并持续到 Timeline 实例结尾。如果启用了播放范围按钮，播放会限制在指定时间范围内。
* Timeline 播放头位置会沿 Timeline 实例移动。播放头位置字段会根据 [Timeline settings](tl_settings.md)，以帧、timecode 或秒显示 Timeline 播放头的位置。
* 要暂停播放，请再次单击 Timeline Play 按钮，或按空格键。
* 当播放到达 Timeline 实例结尾时，Wrap Mode 会决定播放是 hold、repeat 还是不执行任何操作。Wrap Mode 设置是 [Playable Director 组件](play_director.md) 的属性。

Timeline Playback mode 会在 Timeline 窗口中提供 Timeline 实例的预览。Timeline Playback mode 只是 [Game 视图中 Play Mode](https://docs.unity3d.com/Manual/GameView.html) 的模拟。

Timeline Playback mode 不支持音频播放。要预览带音频的 Timeline 实例，请在 [Playable Director 组件](play_director.md) 中启用 Play on Awake 选项，并在 Play Mode 中预览 game play。

## 下一帧按钮

![](images/timeline_next_frame_button.png)

要将 Timeline 播放头移动到下一帧，请单击下一帧按钮，或按句点键 (.)。

## Timeline End 按钮

![](images/timeline_end_button.png)

要将 Timeline 播放头移动到 Timeline 实例的结尾，请单击 Timeline End 按钮，或按住 Shift 键并按句点键 (.)。

<a name="playrange"></a>
## Play Range 按钮

![](images/timeline_play_range_button.png)

启用 **Play Range** 按钮可将播放限制在特定的秒或帧范围内。只有在 Timeline 窗口内预览 Timeline 实例时，才能设置播放范围。Unity 在 [Play Mode](https://docs.unity3d.com/Manual/GameView.html) 中会忽略播放范围。

Timeline ruler 会高亮显示播放范围，并使用白色标记指示其开始和结束。要修改播放范围，请拖动任一标记。

![启用播放范围（A），白色标记和高亮区域定义范围](images/timeline_play_range.png)

_启用播放范围（A），白色标记和高亮区域定义范围_

<a name="playheadlocation"></a>
## Timeline 播放头和播放头位置字段

Timeline 播放头指示 Timeline 窗口中正在预览的精确时间点。播放头位置字段会以帧或秒表示 Timeline 播放头的位置。

![播放头位置字段（A）和 Timeline 播放头（B）。Timeline 播放头也显示在 Zoombar 上。](images/timeline_playhead_location.png)

_播放头位置字段（A）和 Timeline 播放头（B）。Timeline 播放头也显示在 Zoombar （C）上。_

使用 [Zoombar 导航、滚动和缩放](clp_pan_zoom.md) Clips 视图。白线表示 Timeline 播放头相对于整个 Timeline 实例的位置。

要将 Timeline 播放头跳转到特定时间，请单击 Timeline ruler。也可以在播放头位置字段中输入时间值并按回车键。输入值时，会根据 Timeline settings 将帧转换为秒，或将秒转换为帧。例如，如果 Timeline ruler 以秒表示，帧率为每秒 30 帧，则在播放头位置字段中输入 180 会将 180 帧转换为秒，并将 Timeline 播放头移动到 6:00。要设置 Timeline 窗口使用的时间格式，请配置 [Timeline Settings](tl_settings.md)。

## 在 Local 和 Global 之间切换

使用 Local 或 Global 按钮可以将 Timeline ruler 从本地时间更改为全局时间。本地时间和全局时间仅在编辑嵌套 Timeline 实例时相关。

[要创建嵌套 Timeline 实例](wf_nested.md)，请将与 Timeline 实例关联的 GameObject 拖到另一个 Timeline 实例中。拖入的 Timeline 实例会成为主 Timeline 实例。与该 GameObject 关联的 Timeline 实例会成为嵌套 Timeline 实例。

![嵌套 Timeline 实例会作为控制轨道上的控制片段出现（红色轮廓）](images/timeline_nesting_example.png)

_嵌套 Timeline 实例会作为控制轨道上的控制片段出现（红色轮廓）_

要编辑嵌套 Timeline 实例，请双击包含嵌套 Timeline 实例的控制片段。Timeline 窗口会切换到嵌套 Timeline 实例，Timeline title 会指示这一点：它先显示主 Timeline 实例的名称和 GameObject，然后显示嵌套 Timeline 实例的名称和 GameObject。

![Timeline title 指示正在编辑嵌套 Timeline 实例（B）。Global 按钮（A）指示嵌套 Timeline 实例正使用全局时间显示。](images/timeline_nesting_editing.png)

_Timeline title 指示正在编辑嵌套 Timeline 实例（B）。Global 按钮（A）指示嵌套 Timeline 实例正使用全局时间显示。_

编辑嵌套 Timeline 实例时，单击 **Global** 可将 Timeline ruler 切换到本地时间。本地时间相对于嵌套 Timeline。这意味着 Timeline ruler 从零开始。

![本地时间中的嵌套 Timeline 实例。](images/timeline_nesting_local.png)

_本地时间中的嵌套 Timeline 实例。_

单击 **Local** 可查看 Timeline ruler 相对于嵌套 Timeline 在主 Timeline 实例中放置位置的显示方式。这意味着例如，如果控制片段放置在主 Timeline 的第 70 帧，则 Timeline ruler 会在嵌套 Timeline 实例的开始处从 70 帧开始。

![全局时间中的嵌套 Timeline 实例。](images/timeline_nesting_global.png)

_全局时间中的嵌套 Timeline 实例。_
