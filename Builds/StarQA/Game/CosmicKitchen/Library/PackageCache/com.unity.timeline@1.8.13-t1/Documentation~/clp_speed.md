# 更改片段播放速度

更改 clip 播放速度可以加速或减速其音频、运动、动画或粒子效果。更改 clip 播放速度会影响 clip 的持续时间。只能更改动画片段、音频片段和控制片段的播放速度。

要更改 clip 播放速度，首先选择 clip 编辑模式，以决定同一 track 上的其他 clips 如何受影响：

* 如果持续时间的变化导致两个 clips 彼此重叠：
 * 选择 Mix 模式来创建混合。
 * 选择 Replace 模式来切割或移除相交的 clips。
* 选择 Ripple 模式来重新定位被加速或减速的 clip 之后的 clips。Ripple 模式会保留 clips 之间的间隙。

选择 clip，并在 Inspector Window 中设置 **Speed Multiplier** 属性。**Speed Multiplier** 属性会以原始片段速度的倍数显示播放速度，因此 1 表示与原始片段相同的播放速度。

![Inspector 窗口中的 Speed Multiplier](images/timeline_inspector_clip_speed.png)

_检查员窗口中的速度倍增器_

例如，相当于动画片段的播放速度加倍，此时速度 **Speed Multiplier** 更改为 2。这可以通过将播放加倍，把 80 帧动画片段的持续时间更改为 40 帧。

还有其他方式可以更改 clip 的播放速度：

* 单击鼠标右键 clip 并选择 **Editing &gt; Double Speed**，将 clip 持续时间减半。clip 会以当前速度的两倍播放。短虚线和倍数表示一个已加速的 clip。将 clip 速度加倍会把 **Speed Multiplier** 属性设置为当前值的两倍。
* 单击鼠标右键 clip 并选择 **Editing &gt; Half Speed**，将 clip 持续时间加倍。clip 会以当前速度的一半播放。长虚线和倍数表示一个已减速的 clip。将 clip 速度减半会把 **Speed Multiplier** 属性设置为当前值的一半。
* 单击鼠标右键 clip 并选择 **Editing > Reset Speed**，将 clip 重置原始原始速度。这是 clip 的原始持续时间。重置 clip 速度粘贴 **Speed Multiplier** 属性设置为 1。

![短虚线和 2.00x 的倍数表示 clip 正以其原始速度的两倍播放](images/timeline_clip_double_speed.png)

_短虚线和 2.00x 的倍数表示 clip 正以其原始速度的两倍播放_
