# 混合片段

混合同一轨道上的两个片段，可以在两个动画片段、两个音频片段或两个 Playable 片段之间创建平滑过渡。若要混合两个片段，请选择 Mix 编辑模式，并定位或修剪其中一个片段，直到它与相邻片段重叠。

![](images/tl-clip-blend-area.png)

**(A)**Mix 编辑模式。<br/>**(B)** 混合区域显示传出片段与传入片段之间的过渡。<br/>

在混合中，第一个片段称为**传出片段**，第二个片段称为**传入片段**。传出片段过渡到传入片段的区域称为**混合区域**。混合区域设置过渡的持续时间。

虽然内容视图将混合区域表示为一条线性曲线，但片段之间的过渡实际上由两条 Blend Curves 组成。传出片段的 Blend Curves 称为 **Blend Out** 曲线。传入片段的 Blend Curves 称为 **Blend In** 曲线。默认情况下，每条 Blend Curves 都会自动设置为缓入缓出曲线。

在 Inspector 窗口中，如果 **Ease In Duration** 或 **Ease Out Duration** 属性会影响混合，则其标签会变为 **Blend In Duration** 或 **Blend Out Duration**。当标签显示为 **Blend In Duration** 或 **Blend Out Duration** 时，无法编辑混合持续时间属性，因为混合区域的持续时间只能在内容视图中编辑。

![](images/insp-blend-curves.png)

**(A)** 由于此片段与下一个片段之间存在混合，**Ease Out Duration** 属性变为 **Blend Out Duration**。<br/>
**(B)** 使用 Blend Curves 自定义片段之间的过渡。<br/>

使用 Inspector 窗口中的 **Blend Curves** 可以更改 **In** 标记的 Blend In 曲线或 **Out** 标记的 Blend Out 曲线的形状。Inspector 窗口一次只能编辑一个片段的属性。不能同时自定义同一混合区域中使用的两条 Blend Curves。

若要自定义 Blend Out 曲线或 Blend In 曲线，请使用下拉菜单从 **Auto** 切换到 **Manual**。选择 **Manual** 后，Inspector 窗口会显示 Blend Curves 预览。单击 Curve Preview 可在 Inspector 窗口中打开 Curve Editor。

![](images/insp-blend-curve-editor.png)

**(A)**Curve Preview。<br/>**(B)** 单击 Curve Editor 标题可展开或最小化 Curve Editor。<br/>**(C)** 使用 Curve Editor 菜单可最小化、最大化 Curve Editor，或在其自己的 Preview 窗口中打开 Curve Editor。<br/>

使用 Curve Editor 自定义 Blend Curves 的形状。默认情况下，Blend Curves 在曲线开头和曲线结尾各包含一个关键帧。Curve Editor 提供以下几种修改 Blend Curves 的方法：

* 从 Curve Editor 底部选择形状模板。可用的形状模板取决于正在修改的是 Blend In 曲线还是 Blend Out 曲线。
* 双击 Blend Curves 上的某个位置以添加新关键帧。
* 选择关键帧，并使用其切线手柄调整关键帧之间的插值。
