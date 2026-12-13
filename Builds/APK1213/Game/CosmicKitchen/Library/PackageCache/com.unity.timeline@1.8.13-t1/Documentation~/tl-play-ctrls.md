# Timeline Playback Controls

要播放 Timeline 实例并控制 Timeline 播放头的位置，请使用 Timeline Playback Controls 和播放头位置字段。

![](images/spec-playback-ctrls.png)

_Timeline Playback Controls 和播放头位置字段_

## ![](images/button-tl-start.png) Timeline 开始

要将 Timeline 播放头移动到 Timeline 实例的开头，请单击“Timeline 开始”按钮，或按住 Shift 键并按逗号 (,)。

## ![](images/button-tl-prev-frame.png) 上一帧

要将 Timeline 播放头移动到上一帧，请单击上一帧按钮，或按逗号 (,)。

<a name="playbutton"></a>
## ![](images/button-tl-play.png) Timeline 播放

要在“Timeline 播放”模式下预览 Timeline 实例，请单击“Timeline 播放”按钮，或按空格键。Timeline 播放模式执行以下操作：

* 从 Timeline 播放头的当前位置开始播放，并继续到 Timeline 实例的末尾。如果启用播放范围切换，则播放将限制在指定的时间范围内。
* Timeline 播放头沿着 Timeline 实例移动。播放头位置字段显示 Timeline 播放头的位置（以帧、Timecode 或秒为单位），具体取决于 [Timeline 设置](tl-options.md)。
* 要暂停播放，请再次单击“Timeline 播放”按钮，或按空格键。
* 当播放到达 Timeline 实例的末尾时，换行模式确定播放是否应保持、循环或不执行任何操作。换行模式属性位于 [Playable Director 组件](playable-director.md) 中。

Timeline 播放模式提供 Timeline 窗口中 Timeline 实例的预览。Timeline 播放模式只是[游戏视图中的播放模式](https://docs.unity3d.com/Manual/GameView.html)的模拟。

Timeline 播放模式不支持音频播放。要预览带有音频的 Timeline 实例，请启用 [Playable Director 组件](playable-director.md) 中的“唤醒时播放”选项，并在“播放”模式下预览游戏玩法。

## ![](images/button-tl-next-frame.png) 下一帧

要将 Timeline 播放头移动到下一帧，请单击“下一帧”按钮，或按句点 (.)。

## ![](images/button-tl-end.png) Timeline 结束

要将 Timeline 播放头移动到 Timeline 实例的末尾，请单击“Timeline 结束”按钮，或按住 Shift 键并按句点 (.)。

<a name="playrange"></a>
## ![](images/button-tl-play-range.png) 游戏范围

启用**播放范围**开关可在特定范围内连续循环播放。用户只能在预览 Timeline 窗口内的 Timeline 实例时设置播放范围。 Unity 忽略 [播放模式](https://docs.unity3d.com/Manual/GameView.html) 中的播放范围。

![](images/tl-play-range.png)

_使用循环点和突出显示区域定义范围启用播放范围_

**(A)** 已启用播放范围<br/>**(B)**Timeline 标尺突出显示播放范围并用循环点指示其开始和结束。要修改播放范围，请拖动播放范围的任一边框。<br/>

<a name="playheadlocation"></a>
## Timeline 播放头和播放头位置字段

Timeline 播放头指示在 Timeline 窗口中预览的确切时间点。播放头位置字段表示 Timeline 播放头的位置（以帧、Timecode 或秒为单位）。

![](images/tl-playhead-location.png)

_使用播放头位置字段移动 Timeline 播放头_

**(A)** 播放头位置字段<br/>**(B)**Timeline 播放头<br/>**(C)** 缩放栏上的 Timeline 播放头<br/>

使用 [Zoombar 导航、滚动和缩放 ](clip-pan-zoom.md) 内容视图。白线表示 Timeline 播放头相对于整个 Timeline 实例的位置。

要将 Timeline 播放头跳转到特定时间，请单击 Timeline 标尺。用户还可以在播放头位置字段中输入时间值，然后按 Enter。该值根据 [Timeline Options](tl-options.md)。

例如，如果 Timeline 标尺表示为秒，帧率为每秒 30 帧，则在播放头位置字段中输入 180 会将该值转换为秒并将 Timeline 播放头移动到 6:00。使用 [Timeline Options](tl-options.md) 设置时间格式并选择帧率。
