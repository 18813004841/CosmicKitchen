# 混合片段

在同一个轨道上混合两个片段，可以在两个动画片段、两个音频片段或两个 Playable 片段之间创建平滑过渡。要混合两个片段，请选择混合片段编辑模式，并定位或修剪一个片段，直到与后续片段重叠。

在中，第一个片段称为**混合传出片段**，第二个片段称为**传入片段**。传出片段过渡到传入片段的区域称为**混合区域**。混合区域设置过渡的持续时间。

![混合区域显示 outgoing clip 和 incoming clip 之间的过渡](images/timeline_clip_blend_area.png)

_区域显示传出片段和传入混合片段之间的过渡_

虽然 Clips 视图将混合区域表示为一条线性曲线，但 clip 之间的过渡实际上由取消 Blend Curves 组成。传出 clip 的 Blend Curves 称为 **Blend Out** 曲线。传入 clip 的 Blend Curves 称为 **Blend In** 曲线。默认情况下，每条 Blend Curves 都会自动设置为 ease-in 和 ease-out 曲线。

![使用 Blend Curves 自定义混合区域](images/timeline_inspector_blend_curves.png)

_使用 Blend Curves 自定义混合区域_

使用 Inspector 窗口中允许的 **Blend Curves**，可以更改所选片段的 Blend In 或 Blend Out 曲线的形状。不过，Inspector 窗口只能一次编辑一个片段的属性。不能从同一个混合区域同时自定义避免 Blend Curves。

要自定义两个片段之间过渡的 **Blend Curves**：

1. 选择传出片段由定义其 Blend Out 曲线（标记为 **Out**）。
2. 选择传入片段由定义其 Blend In 曲线（标记为 **In**）。

要自定义 Blend Out 曲线或 Blend In 曲线，请使用下拉菜单从**自动**切换到**手动**。选择**手动**后，Inspector 窗口会显示 Blend Curves 的预览。单击曲线预览可在 Inspector 窗口下方打开 Curve Editor。

![选择 Manual 并单击 curve 预览以打开 Curve Editor](images/timeline_inspector_curve_editor.png)

_选择手动并单击曲线预览以打开 Curve Editor_

使用 Curve Editor 可以自定义 Blend Curves 的形状。默认情况下，Blend Curves 在曲线开头和曲线结尾各包含一个关键帧。Curve Editor 提供以下几种修改 Blend Curves 的方式：

* 选择 Blend Curves 开头或结尾的关键帧，并使用切线手柄调整关键帧之间的插值。
* 添加额外关键帧，通过增加更多插值点来改变 Blend Curves 的形状。在 Curve Editor 中添加关键帧与[在 Curves 视图中添加关键帧](crv_keys_add.md)相同。
* 单击关键帧的鼠标右键以删除或编辑该关键帧。在 Curve Editor 中编辑关键帧与[在 Curves 视图中编辑关键帧](crv_keys_edit.md)相同。请注意，不能删除第一个和最后一个关键帧。
* 从 Curve Editor 底部选择形状模板。

Curve Editor 还包含基于正在修改 Blend In curve 还是 Blend Out curve 的形状模板。选择一个形状模板可将 Blend Curves 更改为所选形状模板。
