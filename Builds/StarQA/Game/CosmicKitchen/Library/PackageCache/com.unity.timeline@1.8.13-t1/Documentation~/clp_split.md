# 拆分片段

可以将一个 clip 拆分成两个相同的 clips，它们具有不同的起点、终点和持续时间。可以扩展 clip 的开头或结尾，以包含被拆分出去的动画或音频。也可以[重置 clip](clp_reset.md)，以撤销拆分和其他编辑。

要拆分 clip，请选择该 clip，将播放头定位到要拆分 clip 的位置，然后单击鼠标右键 clip 并选择 **Editing** &gt; **Split**，或按 S。任何与播放头相交的已选 clips 都会被拆分成单独的 clips。可以独立定位、修剪和编辑拆分后的 clips。

![选择要拆分的 clips，将播放头定位到要发生拆分的位置，然后按 S](images/timeline_clip_split_before.png)

_选择要拆分的 clips，将播放头定位到要发生拆分的位置，然后按 S_

![选中的 clips 会在每个 clip 与播放头相交的位置被拆分](images/timeline_clip_split_after.png)

_选中的 clips 会在每个 clip 与播放头相交的位置被拆分_

如果被拆分的 clip 是混合的一部分，或者拆分发生在混合内，Timeline 会将混合设置复制到拆分后的 clips。
