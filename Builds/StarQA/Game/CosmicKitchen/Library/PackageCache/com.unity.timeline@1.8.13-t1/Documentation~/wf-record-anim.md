# 录制基本动画

此工作流程演示了如何将动画直接录制到 Timeline 实例。

在录制动画之前，必须为要设置动画的 GameObject 添加一个空动画轨道 ](trk-add.md)。用户还必须确保要设置动画的 GameObject 具有 [Animator](https://docs.unity3d.com/Manual/class-Animator.html) 组件。

1. 要为 GameObject 创建动画轨道并将动画器组件添加到 GameObject，请将 GameObject 拖到轨道列表中的空白区域，然后从上下文菜单中选择**添加动画轨道**。

 ![](images/tl-add-anim-trk.png)

 _将 GameObject 拖到轨道列表中并选择添加动画轨道_

 Timeline 窗口创建一个绑定到 GameObject 的空动画轨道。 Timeline 窗口将 Animator 组件添加到 GameObject。

2. 在动画轨道的轨道标题中，单击“录制”按钮以启用“录制”模式。

 ![](images/tl-anim-clip-rec-button.png)

 _单击空轨道上的“录音”按钮以启用录音模式_

 当轨道处于“录制”模式时，轨道的片段区域会显示为红色，并且“录制”按钮会闪烁。

 当直接录制到空动画轨道时，将创建一个**无限片段**。无限片段是包含通过 Timeline 窗口录制的基本关键帧动画的片段。

 ![](images/tl-anim-clip-recording.png)

 _Timeline 窗口处于记录模式_

 在记录模式下，对 GameObject 的可动画属性的任何修改都会在 Timeline 播放头的位置添加一个关键帧。

3. 要开始创建动画，请将 Timeline 播放头移动到第一个关键帧的位置，然后执行以下操作之一：

 * 在 Inspector 窗口中，更改 GameObject 的可动画属性的值。这会为属性添加一个关键帧及其更改后的值。关键帧出现在无限片段中。
 * 在 Scene 视图中，移动、旋转或缩放 GameObject。这会自动为用户更改的属性添加关键帧。无限片段中出现一颗钻石。

 ![](images/insp-red-transform-props.png)

 _红色背景表示 Timeline 处于记录模式_

 ![](images/tl-rec-anim-diamonds.png)

 _添加的关键帧类似于无限片段中的钻石。这个无限片段有两个关键帧。_

4. 将播放头移动到不同的位置并更改 GameObject 的动画属性。在每个位置，Timeline 窗口都会为任何更改的属性向无限片段添加一个菱形，并向其关联的动画曲线添加一个关键帧。

5. 在录制模式下，可以单击鼠标右键可设置动画属性的名称来执行其他关键帧操作，例如添加关键帧而不更改其值、更新关键帧的值、跳转到下一个或上一个关键帧以及删除关键帧。例如，要为 GameObject 的位置添加关键帧而不更改其值，请单击鼠标右键 **Position** 并从上下文菜单中选择 **Add Key**。

 ![](images/insp-key-menu.png)

 _单击鼠标右键可设置动画的属性的名称以对该属性的动画曲线执行关键帧操作_

6. 完成动画后，单击闪烁的录制按钮以禁用录制模式。

 无限片段在 Timeline 窗口中显示为摄影表。用户无法在此视图中编辑关键帧。使用[Curves 视图编辑关键帧](curves-overview.md)。用户还可以双击无限片段并使用 Animation 窗口编辑关键帧。

 ![](images/tl-rec-anim-dopesheet.png)

 _无限片段显示为摄影表_

7. 保存场景或项目以保存 Timeline Asset 和无限片段。 Timeline 窗口将无限片段中的关键帧动画保存为源资源。源资源名为 `Recorded` 并保存为项目中 Timeline Asset 的子资源。

 对于每个额外记录的无限片段，Timeline 窗口从 `(1)` 开始按顺序对每个片段进行编号。例如，名为 `BoardTL` 的 Timeline Asset 具有三个录制的无限片段：`Recorded`、`Recorded (1)` 和 `Recorded (2)`。如果删除 Timeline Asset，其录制的片段也会被删除。

 ![](images/prog-recorded-clips.png)

 _录制的片段保存在项目中的 Timeline Asset 下_

 无限片段无法在 [内容视图](clip-overview.md) 中定位、修剪或分割，因为它没有定义的大小：它跨越整个动画轨道。要对无限片段执行片段操作，必须[将其转换为片段轨道](wf-convert-infinite.md)。
