# 复制片段

在内容视图中可以通过多种方式复制片段：

* 选择一个或多个片段。在内容视图中单击鼠标右键，然后从上下文菜单中选择 **Duplicate**。
* 选择一个或多个片段。按住 Control（macOS：Command）并按 D 键。
* 单击未选中片段的鼠标右键，然后从上下文菜单中选择 **Duplicate**。

复制片段会复制每个选定片段，并将副本放置在同一轨道上最后一个片段之后。如果复制用于混合的片段，或复制由间隙分隔的片段，则混合或间隙也会被复制。

如果复制的动画片段使用录制的片段作为其源资源，则该录制的片段也会被复制。只有保存 Scene 或 Project 后，此副本才会显示在 Project 窗口中。例如，下图演示了复制名为 `Clip 2B` 的动画片段时会发生什么，该动画片段使用名为 `Recorded (3)` 的录制片段。

![](images/tl-dup-clip-before.png)

_选择 `Clip 2B`，按住 Control（macOS：Command）并按 D 键进行复制_

![](images/tl-dup-clip-after.png)

_复制的动画片段会放置在同一轨道的末尾。与 `Clip 2B` 关联的录制片段也会被复制。_

![](images/prog-dup-recorded-clip.png)

_保存 Scene 或 Project 后，新的 `Recorded (6)` 录制片段会显示在 Project 窗口中_
