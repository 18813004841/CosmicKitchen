# 定位片段

若要定位片段，请选择 Mix 模式作为编辑模式。选择片段并将鼠标悬停在其上。当光标为标准箭头光标时，单击并将片段拖到新位置。

拖动时，黑线会指示正在定位的片段选择范围。Timeline 标尺会显示正在定位的所选片段的开始时间和结束时间。

![](images/tl-clip-mix-positioning.png)

_选择 Mix 模式 (A)。选择并拖动以定位片段 (B)。_

默认情况下，在拖动以定位片段时，内容视图中会同时启用 Snap to Frame 和 Edge Snap。可以在 [Timeline Options](tl-options.md) 菜单中更改这些吸附设置。

也可以将片段移动到同类型的其他轨道。将片段拖离当前轨道时，白色残影会指示该片段将移动到的位置。如果将片段拖到无法放置的位置，残影会变为红色，表示不能在该区域释放片段。例如，不能将片段拖到没有轨道的位置。

![](images/tl-clip-position-invalid.png)

_如果尝试将片段移动到无效区域，正在移动的选择范围残影会绘制为红色_

可以定位同一轨道上的一组片段，也可以定位不同轨道上的一组片段。不局限于一次只定位一个片段。定位多个轨道上的一组片段时，也适用相同的边缘吸附规则和无效区域限制。

## 使用 Inspector 窗口定位片段

使用 [Inspector 窗口可以准确定位片段](insp-clip.md)。若要使用 Inspector 窗口定位片段，请选择片段，并使用 Clip Timing 属性更改其 **Start** 属性。

![](images/insp-clip-anim-timing.png)

_动画片段的 Clip Timing 属性_

更改 Start 值对相邻片段的影响取决于所选编辑模式。

## 在不同编辑模式中定位片段

并不局限于在选择 Mix 模式作为编辑模式时定位片段。也可以在 Ripple 模式和 Replace 模式中定位片段。差异在于，每种编辑模式对正在移动的片段所在轨道上的相邻片段有不同影响：

* 在 Mix 模式中定位片段，可在相交片段之间创建混合。
* 在 Ripple 模式中定位片段，可波纹移动后续片段，并保留片段之间的间隙。
* 在 Replace 模式中定位片段，可切割或替换相交片段。

## 使用 Timeline 播放头定位片段

可以通过在 Timeline 播放头位置插入帧来定位片段。为此，请执行以下步骤：

1. 将 Timeline 播放头移动到要插入帧的位置。

 ![](images/tl-playhead-insert-before.png)

 _例如，若要从第 40 帧开始插入帧，请将 Timeline 播放头移动到第 40 帧_

2. 在内容视图上方的 Timeline 标尺中单击 Timeline 播放头的鼠标右键，选择 **Insert** &gt; **Frame**，然后选择帧数。

 ![](images/tl-playhead-insert-menu.png)

 _若要插入 25 帧，请单击 Timeline 播放头的鼠标右键，然后选择 **Insert** &gt; **Frame** &gt; **25 Frames**_

 这会在 Timeline 实例中的 Timeline 播放头位置插入帧。插入帧只会重新定位在 Timeline 播放头位置之后开始的片段。

 ![](images/tl-playhead-insert-25-after.png)

 _在此示例中，在第 40 帧插入 25 帧会影响 Clip `1B`、Clip `2B` 和 Clip `2C`。_
