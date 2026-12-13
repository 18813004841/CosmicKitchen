# Curves 视图

使用 Curves 视图查看和编辑音频轨道、无限片段和动画片段的动画曲线。 Curves 视图与 Animation 窗口中的[曲线模式](https://docs.unity3d.com/Manual/animeditor-AnimationCurves.html) 类似。

![](images/anno-curves-view.png)

**(A)**Curves 视图切换。<br/>**(B)** 具有动画曲线的属性列表，称为动画属性列表。<br/>**(C)**Curves 视图。<br/>**(D)** 使用动画属性列表底部的双线来调整 Curves 视图垂直大小。<br/>

## Curves 视图与动画片段

使用 Curves 视图查看无限片段和动画片段中的动画曲线并对其执行基本编辑。这些编辑包括添加关键帧、修改关键帧、调整切线以及更改关键帧之间的插值。

要查看无限片段或动画片段的动画曲线，请启用轨道头中的 Curves 视图切换。

如果为动画轨道启用 Curves 视图切换而不选择动画片段，则 Curves 视图将显示第一个动画片段的动画曲线。

![](images/tl-curves-anim-clip.png)

_Curves 视图切换 (A) 显示或隐藏所选动画片段的 Curves 视图 (B)_

<a name="animwindow"></a>
## 在 Animation 窗口中查看和编辑

对于具有导入动画的动画轨道，不会显示 Curves 视图切换。要查看和编辑导入的动画片段的关键帧动画，请单击鼠标右键动画片段并从上下文菜单中选择“**在动画窗口中编辑**”。用户还可以双击动画片段。

当 Animation 窗口出现时，它链接到 Timeline 窗口。当处于链接模式时，Animation 窗口显示“链接”按钮以及正在查看或编辑的动画片段的名称。

![](images/anim-window-locked.png)

_Animation 窗口链接到 Timeline 窗口，由链接按钮和动画片段名称指示。本例中的片段是 `(Read-Only)`，这意味着它可以查看但不能编辑。_

单击“链接”按钮可停止查看或编辑动画片段，并从链接模式中释放 Animation 窗口。用户还可以关闭 Animation 窗口以将其从链接模式中释放。

<a name="curvesviewaudiotrack"></a>
## Curves 视图带音频轨道

对于音频轨道，Curves 视图显示音频轨道的可动画化属性的动画曲线。可以为以下音频轨道属性设置动画：
* 空间混合
* 立体声声像
* 体积

每个可设置动画的属性都是根据其关键帧值、每个音频片段的值、每个音频源的值或每个值的组合来计算的。有关每个可动画属性的更多信息，请参阅[音频轨道属性](insp-trk-audio.md)。

![](images/tl-curves-audio-track.png)

_Curves 视图切换 (A) 显示或隐藏音频轨道 (B) 的可动画化属性_

当为音频轨道的属性设置动画时，建议用户选择音频轨道，锁定 Timeline 窗口，然后锁定 Inspector 窗口。锁定 Timeline 窗口和 Inspector 窗口后，可以使用 Inspector 窗口中的音频轨道属性添加和编辑关键帧值。使用 Timeline 播放头、播放头控件或键盘快捷键在关键帧之间导航。
