# 为人形角色制作动画

此任务演示如何使用 Timeline 实例和外部运动 clips 为人形角色制作动画。此工作流还演示如何匹配 clip 偏移、手动调整 clip 偏移，以及在 clips 之间创建混合，以尽量减少跳变和滑动。虽然此工作流使用人形角色，但可以将这种动画方法用于任何 GameObject。

此工作流假设已经创建了一个 Timeline 实例，其中有一条绑定到人形角色的空动画轨道。例如，DefaultMale 人形角色绑定到一条空动画轨道：

![DefaultMale 人形角色绑定到一条空动画轨道。](images/timeline_humanoid_start.png)

_DefaultMale 人形角色绑定到一条空动画轨道。_

从项目中将运动 clip 拖到动画轨道，以创建新的动画片段。例如，将 idle 姿势拖入作为第一个 clip，让人形角色从待机站姿开始。

要在 Clips 视图中定位、调整大小或修剪动画片段，请选择 **Mix 模式** 作为 clip 编辑模式。[三种不同的 clip 编辑模式](clp_about.md) 会改变 Timeline 窗口的编辑行为。当 Timeline 窗口处于 **Mix 模式** 时，可以拖动和修剪 clips 来创建混合。

![绑定到 DefaultMale 人形角色的动画轨道，其中 idle 姿势（Idle）作为其动画片段。Mix 模式（红圈部分）是所选 clip 编辑模式。](images/timeline_humanoid_idle.png)

_绑定到 DefaultMale 人形角色的动画轨道，其中 idle 姿势（Idle）作为其动画片段。Mix 模式（红圈部分）是所选 clip 编辑模式。_

添加第二个动画片段。此示例向动画轨道添加一个奔跑并向左转的 clip（名为 Run_Left），然后调整该 clip 的大小以包含一个循环，使 DefaultMale 奔跑并转身 180 度。

![带有 Idle clip 和 Run_Left clip 的动画轨道](images/timeline_humanoid_runleft.png)

_带有 Idle clip 和 Run_Left clip 的动画轨道_

播放 Timeline 实例。在此示例中，DefaultMale 人形角色会在每个动画片段之间跳变，因为第一个动画片段（A）结尾处人形角色的位置与下一个动画片段（B）开头处人形角色的位置不匹配。

![人形角色在第一个动画片段（结束于第 29 帧，红色箭头和方框）与第二个动画片段（开始于第 30 帧，带绿色箭头和方框的虚影）之间跳变](images/timeline_humanoid_before_match.png)

_人形角色在第一个动画片段（A，红色箭头和方框）与第二个动画片段（B，带绿色箭头和方框的虚影）之间跳变_

## 匹配片段

要修复 clips 之间的动画跳变，请匹配每个动画片段的偏移。Timeline 窗口提供了[匹配偏移的不同方法](clp_match.md)。在此示例中，Timeline 将第二个动画片段与前一个 clip 匹配。为此，请选择 Run_Left clip，单击鼠标右键并选择 **Match Offsets to Previous Clip**。

![单击鼠标右键并选择 Match Offsets to Previous Clip，将所选动画片段的偏移与前一个动画片段匹配](images/timeline_humanoid_match_menu.png)

_单击鼠标右键并选择 Match Offsets to Previous Clip，将所选动画片段的偏移与前一个动画片段匹配_

![匹配偏移后，第二个动画片段开头（b）处人形角色的位置和旋转与第一个动画片段结尾（A](images/timeline_humanoid_after_match.png)

_匹配偏移后，第二个动画片段开头（B）处人形角色的位置和旋转与第一个动画片段结尾（A）处人形角色的位置和旋转匹配_

再次播放 Timeline 实例。虽然人形角色的位置和旋转已匹配，但两个动画片段之间仍然有跳变，因为人形角色处于不同姿势。在第一个动画片段结尾，人形角色直立站立且双脚并拢。在第二个动画片段开头，人形角色身体前倾且双脚分开。

## 混合片段

[创建混合](clp_blend.md) 可以移除两个姿势之间的跳变并创建过渡。调整 clips 的大小、混合区域、Clip In 以及每条 Blend Curves 的形状，以在两个姿势之间创建过渡。

![选择 Mix 模式后，可以在两个 clips 之间创建混合（红圈部分），从而在两个动画之间创建平滑过渡。](images/timeline_humanoid_blend.png)

_选择 Mix 模式后，可以在两个 clips 之间创建混合（红圈部分），从而在两个动画之间创建平滑过渡。_

当 Idle clip 过渡到 Run_Left clip 时，混合会移除姿势之间明显的跳变。大多数身体部位之间的过渡看起来自然，但在此示例中，脚部不同位置之间的混合会导致不自然的脚步滑移。

## 减少脚步滑移

要减少脚步滑移，请手动调整动画片段的偏移，使脚的位置变化不那么剧烈。要手动调整偏移，请在 Timeline 窗口中选择动画片段。在 Inspector 窗口中展开 **Animation Playable Asset**。

![选择动画片段。在 Inspector 窗口中展开 **Animation Playable Asset**（红圈部分），以查看 **Clip Transform Offsets**。](images/workflow_inspector_animation_clip_playable.png)

_选择动画片段。在 Inspector 窗口中展开 **Animation Playable Asset**（红圈部分），以查看 **Clip Transform Offsets**。_

旋转和位置 **Clip Transform Offsets** 不为零，因为执行 **Match Offsets to Previous Clip** 已经将这些值设置为匹配前一个动画片段结尾处人形角色的根（hips）。

在 **Clip Transform Offsets** 下，启用 Move tool。Move Gizmo 会出现在 Scene 视图中，位于动画片段的根处。

![启用 Move tool（Inspector 窗口，A），以在 Scene 视图中显示 Move Gizmo（B）](images/timeline_humanoid_manual.png)

_启用 Move tool（Inspector 窗口，A），以在 Scene 视图中显示 Move Gizmo（B）_

使用以下方法之一手动调整动画片段的偏移位置：

* 在 Scene 视图中拖动 Move Gizmo。
* 在 Inspector 窗口中，在 **Clip Transform Offsets** 下更改相应 **Position** 属性的值。
