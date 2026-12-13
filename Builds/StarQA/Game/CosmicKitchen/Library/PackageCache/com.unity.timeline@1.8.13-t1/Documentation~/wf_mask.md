# 使用动画覆盖轨道和 Avatar Mask

此任务演示如何使用 Animation Override track 和 Avatar Mask 替换动画轨道的上半身动画。使用此技术可以为人形角色制作动画，例如让其奔跑并携带物体。有关创建 Avatar Mask 的信息，请参阅 [Avatar Mask 窗口](https://docs.unity3d.com/Manual/class-AvatarMask.html)。

此任务假设已经[创建了 Timeline 实例](wf_instance.md)，其中有一个简单的动画片段，位于绑定到人形角色的动画轨道上：

![此示例使用绑定到简单 walk 动画的人形角色](images/timeline_masking_start.png)

_此示例使用绑定到简单 walk 动画的人形角色_

单击鼠标右键动画轨道，并从上下文菜单中选择 **Add Override Track**。名为 Override 0 的 Animation Override track 会链接到所选动画轨道。请注意，Animation Override track 并未绑定到 GameObject。由于 Override track 链接到上方的动画轨道，因此 Override track 绑定到同一个 GameObject，在此示例中为 DefaultMale 人形角色。

![要添加 Override track，请单击鼠标右键动画轨道，并从上下文菜单中选择 Add Override Track](images/timeline_masking_override.png)

_要添加 Override track，请单击鼠标右键动画轨道，并从上下文菜单中选择 Add Override Track_

从项目中将带有上半身动画的 Animation Clip 拖到 Override track。例如，拖入一个人形角色原地站立并挥动手臂的动画。定位并调整 clip 大小，使其匹配要覆盖的动画片段。

![Animation Override track 包含一个人形角色原地站立并挥动手臂（WavingArms）的动画片段。此 clip 已调整大小，以匹配父动画轨道的动画片段（RunForward）。](images/timeline_masking_waving.png)

_Animation Override track 包含一个人形角色原地站立并挥动手臂（WavingArms）的动画片段。此 clip 已调整大小，以匹配父动画轨道的动画片段（RunForward）。_

播放 Timeline 实例。在此示例中，WavingArms clip 会完全覆盖 RunForward clip。要将一个动画片段的下半身动画与另一个动画片段的上半身动画组合起来，请为 Animation Override track 指定 Avatar Mask。

从项目中，将一个遮罩下半身动画的 Avatar Mask 拖到 Inspector 窗口中的 Avatar Mask 属性。启用 **Apply Avatar Mask** 复选框。Avatar Mask 图标会出现在 track 名称旁边。

![在 Inspector 窗口中为 Animation Overview clip 指定了遮罩下半身动画的 Avatar Mask。这允许上半身动画通过。](images/timeline_masking_avatar_inspector.png)

_在 Inspector 窗口中为 Animation Overview clip 指定了遮罩下半身动画的 Avatar Mask。这允许上半身动画通过。_

播放 Timeline 实例。在此示例中，DefaultMale 人形角色使用来自 WavingArms clip 的上半身动画，以及来自 RunForward clip 的下半身动画。要临时禁用 Avatar Mask，请单击 Avatar Mask 图标。

![Avatar Mask 图标（红圈部分）在禁用时为灰色。WavingArms clip 会完全覆盖 RunForward clip。](images/timeline_masking_avatar_off.png)

_Avatar Mask 图标（红圈部分）在禁用时为灰色。WavingArms clip 会完全覆盖 RunForward clip。。_
