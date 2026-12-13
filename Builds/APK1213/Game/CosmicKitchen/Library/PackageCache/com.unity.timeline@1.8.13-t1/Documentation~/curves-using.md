# 使用 Curves 视图

本主题总结了如何使用 Curves 视图导航、显示和隐藏动画曲线。本主题中描述的功能类似于 Animation 窗口中的 [曲线模式](https://docs.unity3d.com/Manual/animeditor-AnimationCurves.html)]。

## 导航 Curves 视图

使用以下方法之一对 Curves 视图中的动画曲线和关键帧进行平移、缩放、调整大小或框定：

* 要平移，请单击鼠标中键并拖动，或按住 Alt（macOS：Option）并拖动。
* 要垂直缩放，请移动滚轮，或按住 Alt（macOS：Option），单击鼠标右键并拖动。
* 要水平缩放，请按住 Control（macOS：Command）并垂直缩放。
* 要调整 Curves 视图的大小，请拖动将 Curves 视图与轨道列表中的下一个轨道分开的双线。
* 要仅构建选定的动画曲线或选定的关键帧，请按 F。
* 要构建所有动画曲线或关键帧，请按 A。

用户还可以[使用 Zoombar](clip-pan-zoom.md) 平移、缩放内容视图并调整其大小。

## 显示和隐藏动画曲线

对于选定的动画片段，Curves 视图包括带有动画曲线的属性的分层列表。展开、折叠、选择和取消选择此列表中的属性，以过滤 Curves 视图中出现的动画曲线。

例如，要仅显示 GameObject 位置的 X 轴动画曲线，请执行以下操作：
1. 单击 **Position** 父属性旁边的三角形以显示其子属性。
2. 选择 **Position.x** 属性。
3. 按 F 为 **Position.x** 属性绘制动画曲线。

![](images/tl-curves-position-x.png)

_Curves 视图显示 Position.x 属性的动画曲线_

有多种方法可以展开、折叠、选择和取消选择动画曲线：

* 单击父属性的折叠部分（三角形）可展开和折叠其子属性列表。
* 按住 Shift 并单击以选择连续的属性。
* 按住 Control（macOS：Command）并单击以选择不连续的属性。
* 按住 Control（macOS：Command）并单击选定的属性以取消选择它。
