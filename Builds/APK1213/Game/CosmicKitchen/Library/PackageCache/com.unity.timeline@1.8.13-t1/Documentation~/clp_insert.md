# 插入片段

Timeline 窗口支持根据 track 类型、点击位置，以及当前是否已选中某个 clip 或 track，使用不同方式插入 clips。在 Timeline 窗口中，插入 clips 是指添加 clip 并为其腾出空间，而不混合或替换相交的 clips。

要准确插入片段，请选择 Ripple 模式作为片段编辑模式，并定位 Timeline 播放头来设置插入点。在要插入片段的轨道的轨道菜单中选择**从动画片段添加**。

![使用 Ripple 模式（A）、Timeline 播放头（B）和 Track 菜单中的 Add From Animation Clip 来精确插入 clip](images/timeline_clips_view_inserting_before.png)

_使用波纹模式（A）、Timeline 播放头（B）和轨道菜单中的从动画片段中添加来插入精确片段_

在上面的示例中，Timeline 播放头就是插入点。也可以使用以下其他方式指定插入点：

* 在间隙内单击鼠标右键，并使用上下文菜单添加 clip。插入点就是单击鼠标右键的位置。
* 将 Source Asset（动画或音频）拖到 Clips 视图中的某个 track。插入点就是停止拖动的位置。

插入点的位置决定 clip 插入在哪里，以及它如何影响同一 track 上的其他 clips 和间隙：

* 如果插入点与某个 clip 相交，插入的 clip 会被添加到插入点。相交的 clip 以及所有后续 clips 和间隙都会在插入的 clip 之后被 ripple。
* 如果插入点位于间隙内，并且插入点与下一个 clip 之间有足够空间，则插入的 clip 会被添加到该间隙中。track 上的其他 clips 不受影响。
* 如果插入点位于间隙内，并且插入的 clip 与下一个 clip 重叠，则插入的 clip 会被添加到插入点。下一个 clip 以及所有后续 clips 和间隙都会被 ripple，以便容纳插入的 clip。

![例如，在 Timeline 播放头处，也就是片段 1A 和片段 1B 之间的空隙处插入一个片段，片段 1B 就会发生波纹状变形，以容纳 72 帧的行走片段。](images/timeline_clips_view_inserting_after.png)

_例如，在 Timeline 播放头处，也就是片段 1A 和片段 1B 之间的空隙处插入一个片段，片段 1B 就会发生波纹状变形，以容纳 72 帧的行走片段。_
