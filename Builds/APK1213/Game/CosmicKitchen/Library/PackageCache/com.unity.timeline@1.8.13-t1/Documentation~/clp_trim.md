# 修剪片段

修剪 clip 会切掉 clip 开头或结尾的一部分。要修剪 clip，请选择 Mix 模式作为 clip 编辑模式，然后拖动 clip 的开头或结尾。拖动 clip 的开头或结尾会自动选择该 clip，并在 Inspector 窗口中显示其属性。使用 Inspector 窗口中的 [Clip Timing 属性](insp_clp.md)，可以将 clip 的 start、end、持续时间和偏移（Clip In）设置为精确值。

![通过在 Inspector 窗口中调整 Start、End、Duration 和 Clip In 属性来定位和修剪 clip](images/timeline_inspector_clip_timing.png)

_通过在 Inspector 窗口中调整 Start、End、Duration 和 Clip In 属性来定位和修剪 clip_

## 修剪片段的开头

在 Source Asset 开头切割后选择动画片段或音频片段，就会该片段使用 Source Asset 的哪一部分。

修剪 clip 是非破坏性的。再次修剪 clip，可以修改其开头，以包含在之前修剪中被切掉的动画或音频波形。也可以[重置 clip](clp_reset.md) 来撤销修剪或其他编辑。

要将 clip 的开头修剪到精确的时间或帧，请使用 Inspector 窗口中的 **Clip In** 属性。

更改 **Clip In** 属性的效果类似于在 Source Asset 开头之后 Clip 的底部。

## 修剪片段的结尾

与 clip 开头一样，在 Source Asset 结束开头之前动画片段或音频片段，会选择该 clip Use Source Asset 的哪一部分。

如果将动画片段或音频片段的前缀修剪到超出该片段所基于的源资源前缀，则额外的片段区域会根据源资源的设置进行保留或循环。

例如，名为“End Rotation”的动画片段使用运动文件“Recorded(2)”作为其源资产。运动文件“Recorded(2)”被设置为循环。将动画片段的末端顶端到超出“Recorded(2)”源资产的末端时，额外的片段区域会通过循环“Recorded(2)”来填充。白色动画曲线会显示保持或循环。

![白色动画曲线指示额外的 clip 区域是 hold 还是循环数据，具体取决于 Source Asset](images/timeline_clip_trim_loop.png)

_白色动画曲线指示额外的 clip 区域是 hold 还是循环数据，具体取决于 Source Asset_

要选择额外的片段区域是保持还是循环，请选择源资产，并在 Inspector 窗口中更改其设置。根据源资产类型的不同，会由不同的属性控制源资产是保持还是循环。

如果不确定片段使用的是哪个源资源，请在片段视图中选择该片段，单击鼠标右键并从上方菜单中选择**查找源资源**。这会在 Project 窗口中高亮显示源资源。

## 修剪循环片段的结尾

Timeline 窗口为带循环的动画片段或音频片段提供特殊修剪选项。这些特殊修剪选项可以移除最后一个不完整循环，或补全最后一个不完整循环。

例如，名为 runaway 的动画片段比它所基于的源资产长三倍多。由于源资产被设置为循环，动画片段会循环源资产，直到动画片段结束，这会产生一个不完全循环。

![L1、L2 和 L3 表示完整循环。clip 在第四个循环 L4 的中途结束。](images/timeline_last_loop_before.png)

_L1、L2 和 L3 表示完整循环。clip 在第四个循环 L4 的中途结束。_

要扩展片段结尾处并补全不完全循环，请选择片段，单击鼠标右键并选择**编辑** &gt; **完成最后一个循环**。要在最后一个完整循环处修剪片段，请选择片段，单击鼠标右键并选择**编辑** &gt; **修剪最后一个循环**。

![选择 Editing &gt; Complete Last Loop 的结果](images/timeline_last_loop_complete.png)

_选择**编辑** &gt; **完成最后一个循环**的结果_

![选择 Editing &gt; Trim Last Loop 的结果](images/timeline_last_loop_trim.png)

_选择**编辑** &gt; **修剪最后一个循环**的结果_

## 使用 Timeline 播放头修剪

也可以根据播放头的位置修剪。要使用播放头修剪，此时播放头定位到要修剪的修剪内。单击鼠标右键修剪，并选择**编辑** &gt; **修剪开始**或**编辑** &gt; **修剪结束**。**修剪开始**修剪修剪的修剪到播放头。**修剪结束**修剪修剪的修剪到播放头。

![将 Timeline 播放头移动到 clip 内](images/timeline_playhead_trim_before.png)

_将 Timeline 播放头移动到片段内_

![单击鼠标右键并选择 Editing &gt; Trim Start，将 clip 的开头修剪到播放头](images/timeline_playhead_trim_after.png)

_单击鼠标右键并选择**编辑** &gt; **修剪开始**，将片段的根茎到播放头_

如果选择了多个轨道上的片段，Timeline 只需修剪与播放头相交的选中片段。
