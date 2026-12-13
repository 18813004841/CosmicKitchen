# 修剪片段

修剪片段会切除片段开头或结尾的一部分。若要修剪片段，请选择 Mix 编辑模式，将鼠标悬停在片段开头或结尾，直到修剪光标出现，然后拖动修剪光标以修改片段的开头或结尾。

如果修剪动画片段、音频片段或控制片段，这会选择该片段使用的源资源部分。

例如，修剪动画片段的开头可修改其开始位置和偏移。这会选择要使用的源资源部分。修剪动画片段的结尾可修改其持续时间。如果动画片段的源资源是关键帧动画，请使用 Curves 视图显示源资源中未使用的部分。

![](images/tl-clip-trim-start.png)

**(A)**Curves 视图。<br/>**(B)** 如果动画片段、音频片段或控制片段定义的区域只使用了其源资源的一部分，则该片段会显示白色箭头，表示片段开始之前或结束之后存在未使用内容。<br/>**(C)** 修剪掉的关键帧动画会显示在动画片段之外。<br/>

修剪片段是非破坏性的。再次修剪片段即可修改其开头或结尾，以包含先前修剪时切除的动画、音频波形或其他源内容。也可以[重置片段](clip-reset.md)以撤销修剪和其他编辑。

## 使用 Inspector 窗口修剪

可以选择片段，以在 Inspector 窗口中显示其[片段属性](insp-clip.md)。使用 **Start**、**End**、**Duration** 和 **Clip In**（偏移）属性可以将片段修改为精确值。

![](images/insp-clip-timing.png)

_通过在 Inspector 窗口中调整 Start、End、Duration 和 Clip In 属性来定位和修剪片段_

## 使用 Timeline 播放头修剪

可以根据 Timeline 播放头的位置修剪片段。若要使用播放头修剪，请执行以下操作：

1. 将播放头定位到要修剪的片段内部。
2. 单击片段的鼠标右键，然后选择 **Editing** &gt; **Trim Start** 或 **Editing** &gt; **Trim End**。

**Trim Start** 会将片段开头修剪到播放头位置。**Trim End** 会将片段结尾修剪到播放头位置。

![](images/tl-playhead-trim-before.png)

_例如，将 Timeline 播放头移动到片段内部_

![](images/tl-playhead-trim-after.png)

_单击片段的鼠标右键并选择 **Editing** &gt; **Trim Start**，以将片段开头修剪到播放头位置_

如果选择了多个轨道上的片段，Timeline 只会修剪与播放头相交的所选片段。

<a name="trimloop"></a>
## 修剪为保持或循环片段

如果将动画片段、音频片段或控制片段的结尾修剪到超过其源资源结尾的位置，额外的片段区域会保持或循环其内容。

当额外片段区域循环时，整个源资源会循环。每个完整循环会依次标记为 L1、L2、L3，依此类推。如果源资源是录制的关键帧动画，也可以在 Curves 视图中查看循环的动画曲线。

例如，名为 `EndRotation` 的动画片段设置为循环。将 `EndRotation` 片段的结尾修剪到超过 `Recorded(2)` 源资源结尾的位置，会循环其内容。

![](images/tl-clip-trim-loop.png)

_`EndRotation` 片段循环一次，由 L1 表示。其动画曲线会循环，并以白色绘制。_

额外片段区域是保持还是循环，取决于[动画片段属性](insp-clip-anim.md)或[音频片段属性](insp-clip-audio.md)中的 **Loop** 属性。

对于[控制片段](insp-clip-control.md)，决定额外片段区域是保持还是循环的属性取决于该片段控制的是 Sub-Timeline 实例、Particle System、Prefab 实例，还是 ITimeControl Script。

<a name="trimspecial"></a>
## 循环片段的特殊修剪选项

Timeline 窗口为带循环的片段提供特殊修剪选项。这些特殊修剪选项会移除或补全最后一个不完整循环。

例如，一个动画片段设置为循环，其持续时间略长于源资源长度的两倍。这会生成包含一个完整循环和一个不完整循环的 Walk 片段。

![](images/tl-walk-loop-before.png)

_L1 表示完整循环。该片段在第二个不完整循环 L2 的中间结束。_

若要扩展片段结尾并补全不完整循环，请单击片段的鼠标右键并选择 **Editing** &gt; **Complete Last Loop**。若要在最后一个完整循环处修剪片段，请单击片段的鼠标右键并选择 **Editing** &gt; **Trim Last Loop**。

![](images/tl-walk-loop-complete.png)

_**Complete Last Loop** 的结果_

![](images/tl-walk-loop-trim.png)

_**Trim Last Loop** 的结果_
