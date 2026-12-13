# 对片段应用缓入和缓出

对片段应用缓入和缓出，可以在片段与其周围间隙之间创建平滑过渡。若要创建缓入或缓出过渡，请选择一个片段，然后在 Inspector 窗口中设置 **Ease In Duration** 或 **Ease Out Duration**。

![](images/insp-ease-in-out.png)

_使用 Ease In Duration 和 Ease Out Duration 可平滑过渡到所选片段以及从所选片段过渡出来。_

缓入和缓出过渡会根据轨道产生不同效果：

* 在动画轨道或动画覆盖轨道上，对动画片段应用缓入可在片段之前间隙中的动画与该动画片段之间创建平滑过渡。从动画片段应用缓出可在动画片段与片段之后间隙中的动画之间创建平滑过渡。若要了解动画片段之前或之后的间隙中会出现哪种动画，请参阅[设置间隙外推](clip-gap-extrap.md)。
* 在音频轨道上，对音频片段应用缓入可使音频波形的音量淡入。从音频片段应用缓出可使该音频片段指定的音频波形音量淡出。
* 在 Playable 轨道上，对 Playable 片段应用缓入可使其自定义资源淡入。从 Playable 片段应用缓出可使其自定义资源淡出。

![](images/tl-clip-ease-in-out.png)

_对动画片段应用缓入和缓出，以在该动画及其间隙之间过渡_

虽然内容视图将每个缓入或缓出过渡表示为线性曲线，但默认情况下，每个过渡实际上都设置为渐变的缓入或缓出曲线。若要更改 **In** 标记的缓入曲线或 **Out** 标记的缓出曲线形状，请使用 Inspector 窗口中的 **Blend Curves**。

![](images/insp-ease-blend-curves.png)

_使用 Blend Curves 自定义缓入或缓出过渡_

若要自定义缓入或缓出过渡，请使用下拉菜单从 **Auto** 切换到 **Manual**。选择 **Manual** 后，Inspector 窗口会显示 Blend Curves 预览。单击曲线预览可在 Inspector 窗口下方打开 Curve Editor。

![](images/insp-curve-editor.png)

_选择 Manual 并单击预览以打开 Curve Editor_

Curve Editor 与[在片段之间混合](clip-blend.md)时用于自定义 Blend Curves 形状的编辑器相同。

请注意，**Blend Curves** 可能会影响两个片段之间用于混合的混合区域。如果 **Ease In Duration** 或 **Ease Out Duration** 属性会影响混合，则其标签会变为 **Blend In Duration** 或 **Blend Out Duration**。此外，当标签显示为 **Blend In Duration** 或 **Blend Out Duration** 时，无法编辑混合持续时间属性，因为混合区域的持续时间只能在 Clips 区域中编辑。

使用动画片段创建缓入或缓出过渡时，动画片段会在其间隙与动画片段之间混合。以下因素会影响动画片段周围间隙中已动画化属性的值：

* 动画片段以及同一轨道上其他动画片段的[前外推和后外推设置](clip-gap-extrap.md)。
* 绑定到同一 GameObject 的其他动画轨道上的动画片段。
* Timeline Asset 外部 Scene 中 GameObject 的位置或动画。
