# 片段编辑模式和 Clips 视图

使用 Clips 视图可以在轨道列表中的每个 track 上添加、定位和操作 clips。所选 clip 编辑模式决定添加、移动或删除 clips 时 clips 如何交互。

![Clip 编辑模式（A）和 Clips 视图（B）](images/timeline_clips_view.png)

_Clip 编辑模式（A）和 Clips 视图（B）_

## 片段和片段视图

在 Clips 视图中，每个 clip 都有一条彩色强调线，用于标识 clip 类型：

* 激活片段为绿色。
* 动画片段为蓝色。
* 音频片段为橙色。
* 控制片段为青绿色。
* Playable 片段为白色。

基于数据的 clip（例如动画片段或音频片段）会显示箭头，指示该 clip 已被修剪，从而排除了其源动画、波形或其他数据的一部分。例如，如果动画片段只使用完整关键帧动画的一部分，白色箭头表示关键帧动画在 clip 开始之前或结束之后仍然存在。

![小箭头（圈出部分）表示 clip 定义的区域开始之前或结束之后存在数据](images/timeline_clips_arrows.png)

_小箭头（圈出部分）表示 clip 定义的区域开始之前或结束之后存在数据_

要调整 clip 大小并查看其隐藏数据，可以单击鼠标右键 clip 并从上下文菜单中选择 **Match Content**，也可以选择 clip 并在 Inspector 窗口中修改其 clip 时间设置属性。调整 clip 大小时，所选 clip 编辑模式决定周围 clips 如何受影响。

## 片段编辑模式

选择 clip 编辑模式，用于决定在 Clips 视图中添加、定位和修剪 clips 的方式，或在 Inspector 窗口中修改 clip 时间设置属性时的行为。有三种 Clip 编辑模式会影响大多数 clip 编辑功能：Mix 模式（默认）、Ripple 模式和 Replace 模式。

![Clip 编辑模式包括 Mix（默认且已选中）、Ripple 和 Replace 模式](images/timeline_zoomed_clip_edit_modes.png)

_clip 编辑模式包括 Mix（默认且已选中）、Ripple 和 Replace 模式_

也可以临时在 clip 编辑模式之间切换。例如，如果想在定位 clips 时临时使用 Ripple 模式来偏移某个 track 的内容，这会很有用。要临时在 clip 编辑模式之间切换，请按住以下键盘按键：

* 按住 1 临时切换到 Mix 模式。
* 按住 2 临时切换到 Ripple 模式。
* 按住 3 临时切换到 Replace 模式。

### 混合模式

使用 Mix 模式可以添加、定位和修剪 clips，而不移动或替换相邻 clips。Mix 模式会在相交的 clips 之间创建混合。Mix 模式是默认 clip 编辑模式。

![Timeline 窗口中选择了 Mix 模式作为 clip 编辑模式。位置光标（圈出部分）指示拖动哪里来定位 clip。](images/timeline_mix_mode_position_cursor.png)

_Timeline 窗口中选择了 Mix 模式作为 clip 编辑模式。位置光标（圈出部分）指示拖动哪里来定位 clip。_

在 Mix 模式中，当将鼠标悬停在 Clips 视图中选中的 clip 上时，光标会变化以指示可执行的操作。该操作取决于鼠标悬停在 clip 的哪个部分：

* 当悬停在选中 clip 的开头时，光标会变为 trim cursor。trim cursor 指示可拖动以修剪 clip 开头的区域。
* 当悬停在选中 clip 的中间时，光标会变为位置光标，并指示可拖动以定位 clip 的区域。
* 当悬停在选中 clip 的结尾时，光标会变为 trim cursor。trim cursor 指示可拖动以修剪 clip 结尾的区域。

在 Mix 模式中，如果拖动以修剪或定位 clip，并且它与另一个 clip 相交，光标会变为指向正在创建的混合的白色箭头。根据混合是创建在 clip 开头、clip 结尾，还是同时创建在开头和结尾，会有三种可能的光标。

![白色箭头光标表示将 Clip 2A 向右拖动会在 clip 结尾处，在 Clip 2A 和 Clip 2B 之间创建混合。](images/timeline_mix_mode_blend_arrow.png)

_白色箭头光标表示将 Clip 2A 向右拖动会在 clip 结尾处，在 Clip 2A 和 Clip 2B 之间创建混合。_

### 波纹模式

使用 Ripple 模式可以添加、定位和修剪 clip，同时影响同一 track 上后续 clips。在 Ripple 模式中定位或修剪 clips 会保留后续 clips 之间的间隙。

![Timeline 窗口中选择了 Ripple 模式作为 clip 编辑模式。位置光标（圈出部分）指示拖动哪里来定位 clip。](images/timeline_ripple_mode.png)

_Timeline 窗口中选择了 Ripple 模式作为 clip 编辑模式。位置光标（圈出部分）指示拖动哪里来定位 clip。_

在 Ripple 模式中，当将鼠标悬停在 Clips 视图中选中的 clip 上时，光标会变化以指示可执行的操作。这些操作和区域与 Mix 模式类似：

* 当悬停在选中片段的夹头时，将会设置修剪光标。修剪光标指示可拖动相对于夹头夹头的区域。
* 当悬停在 clip 的中间时，光标会变为位置光标，并指示可拖动以定位 clip 的区域。
* 当悬停在片段的结束时，将会成为修剪光标。修剪光标指示可拖动相对于片段结束片段的区域。

在 Ripple 模式中，当单击并拖动以修剪或定位 clip 时，光标会切换为指向受影响 clips 和间隙的黄色箭头。黄色线表示 ripple point。当拖动以修剪 clip 时，左右拖动会更改选中 clip 的持续时间，并重新定位 ripple point 之后的后续 clips 和间隙。

![例如，黄色箭头光标表示在 Ripple 模式中修剪 Clip 2A 的开头会更改 clip 持续时间，并影响 ripple point 之后的 clips 和间隙：Clip 2B 和 Clip 2C。](images/timeline_ripple_mode_yellow_arrow.png)

_例如，黄色箭头箭头表示在 Ripple 模式中修剪 Clip 2A 的开头会更改 clip 持续时间，并影响波纹点后面的 clip 和间隙：Clip 2B 和 Clip 2C。_

### 替换模式

使用 Replace 模式可以添加、定位和修剪 clip，同时切割或替换相交的 clips。

![Timeline 窗口中选择了 Replace 模式作为 clip 编辑模式。位置光标（圈出部分）指示拖动哪里来定位 clip。](images/timeline_replace_mode.png)

_Timeline 窗口中选择了 Replace 模式作为 clip 编辑模式。位置光标（圈出部分）指示拖动哪里来定位 clip。_

在 Replace 模式中，当将鼠标悬停在 Clips 视图中选中的 clip 上时，光标会变化以指示可执行的操作。这些操作和区域与 Mix 模式类似：

* 当悬停在选中片段的夹头时，将会设置修剪光标。修剪光标指示可拖动相对于夹头夹头的区域。
* 当悬停在 clip 的中间时，光标会变为位置光标，并指示可拖动以定位 clip 的区域。
* 当悬停在片段的结束时，将会成为修剪光标。修剪光标指示可拖动相对于片段结束片段的区域。

在 Replace 模式中，当拖动以定位 clip 时，clip 会变为半透明，以便查看重叠的 clips。如果正在定位的 clip 与其他 clips 重叠，光标会变为红色箭头，红色 replacement lines 会指示每个重叠发生的位置。释放 clip 会在每个红色重叠处切割底层 clip。


在 Replace 模式中，修剪 clip 与定位 clip 类似。当拖动以修剪 clip 且它与另一个 clip 相交时，光标会变为红色箭头，红色 replacement line 会指示重叠发生的位置。释放修剪会在红色 replacement line 处切割相交的 clip。
