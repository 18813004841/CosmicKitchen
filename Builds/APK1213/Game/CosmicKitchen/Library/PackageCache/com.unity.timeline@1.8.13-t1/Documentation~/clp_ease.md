# 对片段应用缓入和缓出

对 clip 执行 ease-in 和 ease-out，可以在 clip 与周围的间隙之间创建平滑过渡。要创建 ease-in 或 ease-out 过渡，请选择一个 clip，并在 Inspector 窗口中设置 **Ease In Duration** 或 **Ease Out Duration**。

![使用 Ease In Duration 和 Ease Out Duration 平滑过渡进入和离开所选 clip。](images/timeline_inspector_ease_in_out.png)

_使用缓入持续时间和缓出持续时间平滑过渡进入并离开所选片段。_

根据 track 的不同，ease-in 和 ease-out 过渡会产生不同的效果：

* 在动画轨道或动画覆盖轨道上，对动画片段进行缓入，可在片段间隙中的动画与动画片段之间创建平滑过渡。对动画片段进行缓出，可在动画片段与片段之后间隙中的动画之间创建平滑过渡。关于哪些成分在动画片段之前决定间隙中发生什么动画，请参阅[设置间隙推外](clp_gap_extrap.md)。

* 在音频轨道上，对音频片段进行 ease-in 将使音频波形的音量淡入。对音频片段进行 ease-out 将使音频片段指定的音频波形的音量淡出。

* 在 Playable track 上，对 Playable 片段进行 ease-in 可以使 Playable 片段中的效果或脚本淡入。对 Playable 片段进行 ease-out 可以使 Playable 片段中的效果或脚本淡出。

![对动画片段进行 ease-in 和 ease-out，以在其动画和间隙之间过渡。Timeline 将 ease-in 和 ease-out 过渡表示为线性曲线。](images/timeline_clip_ease_in_out.png)

_对动画片段进行 ease-in 和 ease-out，以在其动画和间隙过渡之间。Timeline 将 ease-in 和 ease-out 过渡表示为线性曲线。_

虽然 Clips 视图将 ease-in 或 ease-out 端点表示为一条线性曲线，但每个 ease-in 或 ease-out 端点实际上都设置为逐渐 ease-in 或 ease-out 的曲线。要更改 ease-in 曲线（标记为 **In**）或 ease-out 曲线（标记为 **Out**）的形状，请使用 Inspector 窗口中的 **Blend Curves**。

![使用 Blend Curves 自定义 ease-in 或 ease-out 过渡](images/timeline_inspector_blend_curves.png)

_使用 Blend Curves 自定义缓入或缓出过渡_

请注意，**Blend Curves** 可能会影响在两个片段之间的混合的混合区域。**缓入持续时间**和**缓出持续时间**属性会指示 **Blend Curves** 影响的是缓入或缓出过渡，还是混合。例如，如果**缓出持续时间**可编辑，则 Blend Out 曲线（标记为**输出**）会影响缓出过渡使用的曲线。如果**缓出持续时间**不可编辑，则 Blend Out 曲线（标记为 **Out**）会影响混合中的传出片段之间的两个片段。

![Ease Out Duration 不可编辑，因此 **Out**curve 会影响两个 clips 之间的混合区域](images/timeline_inspector_ease_in_blend_out.png)

_Ease Out Duration 不可编辑，因此 **Out** 曲线会影响混合区域之间的两个片段_

自定义缓入或缓出过渡，请使用下拉菜单从**自动**切换到**手动**。选择**手动**后，Inspector 窗口会显示 Blend Curves 的预览。要单击曲线预览可在 Inspector 窗口下方打开 Curve Editor。

![选择 Manual 并单击预览以打开 Curve Editor](images/timeline_inspector_curve_editor.png)

_选择手动并点击预览以打开 Curve Editor_

Curve Editor 与[在片段之间进行混合](clp_blend.md)时用于自定义 Blend Curves 形状的编辑器相同。

使用动画片段创建 ease-in 或 ease-out 过渡时，动画片段会在其间隙与动画片段之间进行混合。以下因素会影响动画片段周围间隙中动画属性的值：

* 动画片段以及同轨上其他动画片段的[前外推和后外推设置](clp_gap_extrap.md)。
* 绑定到同一 GameObject 的其他动画轨道上的动画片段。
* Timeline Asset 远离，场景中 GameObject 的位置或动画。

## 间隙外推和缓和片段

要成功对动画片段进行 ease-in 或 ease-out，间隙外推不能基于正在 ease-in 或 ease-out 的动画片段设置。间隙外推必须设置为 **None**，或由另一个动画片段设置。

例如，以下缓入过渡没有效果，因为 Victory_Dance 片段的 Pre-Extrapolate 被设置为 **Hold**。这意味着缓入会在动画片段的第一帧和动画片段的其余部分之间创建过渡。

![间隙从动画片段（圈出部分）设置为 **Hold**。ease-in 过渡没有效果。](images/timeline_clip_ease_in_bad_gap.png)

_间隙从动画片段（圈出部分）设置为 **Hold**。ease-in 过渡没有效果。_

![要从 Idle clip 进行 ease-in，请将 Victory_Dance clip 的前外推设置为 **None**。ease-in 间隙会使用 Idle clip 的后外推模式（圈出部分）。](images/timeline_clip_ease_in_good_gap.png)

_要从空闲片段进行缓入，应对 Victory_Dance 片段的前外推设置为**无**。ease-in 间隙会使用空闲片段的后外推模式（圈出部分）。_

## 使用 ease-in 和 ease-out 覆盖动画轨道

使用绑定到相同 GameObject 的两个动画轨道，可以在两个动画片段之间创建平滑过渡。

例如，如果两个动画轨道绑定到​​相同的第二条轨道上的片段，并且包含缓入过渡，则该缓入过渡会在上一条轨道上的动画与第二条轨道上的动画之间创建平滑过渡。

在此示例中，第一条轨道上的动画片段是一个重复的空闲循环，其中人形角色 GameObject 保持不变。第二条轨道中的动画片段对 Victory_Dance 运动进行缓入，并缓出空闲循环。

要成功覆盖上一条 track 上的动画，第二条 track 的间隙外推必须设置为 **None**，这样间隙中的动画数据才会来自绑定到同一 GameObject 的上一条 track。ease-in 和 ease-out 过渡会使用这些动画数据。
