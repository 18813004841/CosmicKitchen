# 使用无限片段录制基础动画

可以直接向动画轨道录制动画。直接向空动画轨道录制时，会创建一个 **Infinite clip**。

Infinite clip 是一种包含通过 Timeline 窗口录制的基础关键帧动画的 clip。Infinite clip 不能被定位、修剪或拆分，因为它没有定义大小：它会跨越整条动画轨道。

在创建 Infinite clip 之前，必须为要制作动画的 GameObject [添加一条空的动画轨道](trk_add.md)。

在轨道列表中，单击空动画轨道的红色圆形录制按钮，以启用录制模式。

![单击空 track 上的录制按钮以启用录制模式](images/timeline_workflow_record_button.png)

_单击空 track 上的录制按钮以启用录制模式_

当 track 处于录制模式时，该 track 的 clip 区域会以红色绘制，并显示 "Recording..." 消息，录制按钮会闪烁。

![录制模式中的 Timeline 窗口](images/timeline_workflow_recording.png)

_录制模式中的 Timeline 窗口_

处于录制模式时，对 GameObject 的任何可动画化属性的修改都会在 Timeline 播放头位置设置关键帧。

要开始创建动画，请将 Timeline 播放头移动到第一个关键帧的位置，并执行以下操作中的**一项**：

* 在 Inspector 窗口中，单击鼠标右键属性名称并选择 **Add Key**。这会为该属性添加动画关键帧，而不更改其值。Infinite clip 中会出现一个菱形标记，用于显示关键帧的位置。
* 在 Inspector 窗口中，更改 GameObject 的可动画化属性值。这会为该属性添加动画关键帧，并使用更改后的值。Infinite clip 中会出现一个菱形标记。
* 在 Scene 视图中，移动、旋转或缩放 GameObject。这会自动为更改的属性添加关键帧。Infinite clip 中会出现一个菱形标记。

![红色背景表示已向 clip 添加该属性的动画曲线](images/timeline_property_red.png)

_红色背景表示已向 clip 添加该属性的动画曲线_

![设置关键帧会向 Infinite clip 添加菱形标记](images/timeline_workflow_recording_diamonds.png)

_设置关键帧会向 Infinite clip 添加菱形标记_

将播放头移动到 Timeline 上的其他位置，并更改 GameObject 的可动画化属性。在每个位置，Timeline 窗口都会为任何已更改的属性向 Infinite clip 添加菱形标记，并向其关联的动画曲线添加关键帧。

处于录制模式时，可以单击鼠标右键可动画化属性名称，以执行插帧操作，例如在不更改值的情况下设置关键帧、跳转到下一个或上一个关键帧，以及移除关键帧。例如，要在不更改 GameObject 位置值的情况下为其设置关键帧，请单击鼠标右键 **Position**，并从上下文菜单中选择 **Add Key**。

![单击鼠标右键可动画化属性的名称以执行插帧操作](images/timeline_workflow_keyframing_menu.png)

_单击鼠标右键可动画化属性的名称以执行插帧操作_

完成动画后，单击闪烁的录制按钮以禁用录制模式。

Infinite clip 在 Timeline 窗口中显示为摄影表，但不能在此视图中编辑关键帧。请使用 [Curves 视图编辑关键帧](crv_keys_edit.md)。也可以双击 Infinite clip，并使用 Animation 窗口编辑关键帧。

![Infinite clip 显示为摄影表](images/timeline_workflow_dopesheet.png)

_Infinite clip 显示为摄影表_

保存场景或项目，以保存 Timeline Asset 和 Infinite clip。Timeline 窗口会将 Infinite clip 中的关键帧动画保存为源资源。源资源命名为 "Recorded"，并作为 Timeline Asset 的子项保存到项目中。

![录制的 clips 会保存在项目中的 Timeline Asset 下](images/timeline_workflow_clip_in_project.png)

_录制的 clips 会保存在项目中的 Timeline Asset 下_

对于每个额外录制的 Infinite clip，Timeline 窗口会从 "(1)" 开始按顺序为每个 clip 编号。例如，包含三个录制的 Infinite clips 的 Timeline Asset 会命名为 "Recorded"、"Recorded (1)" 和 "Recorded (2)"。如果删除 Timeline Asset，其录制的 clips 也会被移除。
