# 匹配片段偏移

每个动画片段都包含关键帧动画或运动，用于绑定到动画轨道的 GameObject 或人形角色制作动画。

当向动画轨道添加动画片段时，它的关键帧动画或运动不会自动从上一个 clip 结束的位置开始。关键帧动画或运动也不会在下一个 clip 开始的位置结束。默认情况下，每个动画片段都从 Timeline 实例开始处 GameObject 或人形角色的位置和旋转开始。

![由三个动画片段组成的动画序列。](images/timeline_match_prematch_clips.png)

_由三个动画片段组成的动画序列。_

例如，三个动画片段创建了一个动画序列：先是站立的人形角色开始奔跑，然后向左转，最后停下。

每个动画片段都从 Timeline 实例开始处人形角色的位置和旋转开始，如下方 Scene 视图中红色箭头所示。三个动画片段，Stand2Run、RunLeft 和 Run2Stand，分别结束于绿色、蓝色和黄色箭头处。

![](images/timeline_match_prematch_scene.png)

为了让动画序列在继承动画片段以下之间无缝对接，必须将每个动画片段与前一个片段或下一个片段匹配。匹配片段会为每个动画片段添加位置和旋转偏移。位置和旋转偏移名为 **Clip Transform Offsets**，并且[可以手动设置多个](insp_clp_anim_plyb.md)，也可以自动设置两个。部分说明如何自动匹配或动画片段。

## 匹配两个片段

要匹配两个片段之间的片段偏移，请单击鼠标右键要匹配的动画片段。从上下文菜单中选择 **Match Offsets to Previous Clip** 或 **Match Offsets to Next Clip**。

![将动画片段与下一个 clip 匹配](images/timeline_match_clip_two.png)

_将动画片段与下一个片段匹配_

例如，单击鼠标右键名为“RunLeft”的中间动画片段，并选择 **Match Offsets To Next Clip**，将其偏移匹配到下一个片段。

对于单个动画片段匹配偏移时，不需要先选择该动画片段，但必须单击鼠标右键要匹配的动画片段。例如，如果单击鼠标右键一个未选中的动画片段，Timeline 会匹配被单击的片段，并忽略已选中的动画片段。

上下菜单只显示被单击动画片段可用的匹配选项。例如，如果被单击动画片段**之前**有间隙，则只有 **Match Offsets to Next Clip** 菜单项可用。

## 匹配多个片段

要匹配多个片段的片段偏移，请选择要匹配的相邻动画片段，并单击鼠标右键其中一个选中的片段。从上下文菜单中选择 **Match Offsets to Previous Clip** 或 **Match Offsets to Next Clip**。

例如，选择“RunLeft”和“Run2Stand”片段。单击鼠标右键其中一个选中的片段，并选择“**与上一个片段匹配偏移**”，将“RunLeft”片段与前一个“Stand2Run”片段匹配，将“Run2Stand”与前一个“RunLeft”片段匹配。
