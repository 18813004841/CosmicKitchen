# Inspector 窗口中的 Timeline 属性

Inspector Window 会显示所选 GameObject 的信息，包括所有附加组件及其属性。本节记录选择一个或多个 Timeline Asset、轨道、片段或其组合时，Inspector Window 中出现的属性。

如果选择单个 Timeline Asset、track 或 clip，Inspector Window 会显示所选 Asset、track 或 clip 的属性。例如，如果选择动画片段，Inspector Window 会显示该动画片段的[通用属性](insp_clp_anim_com.md)和[Playable Asset 属性](insp_clp_anim_plyb.md)]。

![在 Timeline 窗口中选择动画片段时的 Inspector 窗口](images/timeline_inspector_animation_clip_common.png)

_在 Timeline 窗口中选择动画片段时的督察窗口_

如果选择多个 Timeline Asset、tracks 或 clips，Inspector 窗口会显示两个部分：一个部分包含应用于整个选择的属性，另一个部分包含分别应用于每个选中对象的通用属性。

例如，如果选择一条轨道上的音频片段和另一条轨道上的两个动画片段，Inspector Window 会包含 **Multiple Clip Timing** 属性和 **Clip Timing** 属性：

* 使用 **Multiple Clip Timing** 属性可以将选择作为一组更改其 **Start** 或 **End**。例如，如果将 **Start** 更改为第 30 帧，所选 clips 会从第 30 帧开始。这会将第一个 clip 的开头移动到第 30 帧，其余选中 clips 会相对于第一个 clip 放置，并保留选中 clips 之间的间隙。
* 使用 **Clip Timing** 属性可以更改每个选中 clip 的通用属性。如果选中的 clips 对同一属性具有不同值，该值会以短横线（"-"）表示。如果将短横线改为某个值，它会为所有选中 clips 设置该值。例如，如果将 **Ease In Duration** 从短横线改为 10 帧，则每个选中 clip 的 ease in 都会更改为 10 帧。

![在 Timeline 窗口中选择多条 tracks 上的多个 clips 时的 Inspector 窗口](images/timeline_inspector_multiple_selection.png)

_在 Timeline 窗口中选择多条轨道上的多个片段时的 Inspector 窗口_

如果选择没有通用属性，Inspector 窗口会提示缩小选择范围。例如，如果在 Timeline 窗口中选择动画轨道和音频片段，系统会提示缩小选择范围：

![选择没有通用属性时 Inspector 窗口中的消息](images/timeline_inspector_narrow_selection.png)

_选择没有通用属性时 Inspector 窗口中的消息_
