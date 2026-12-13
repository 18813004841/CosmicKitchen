# 覆盖上半身动画

此工作流程演示了如何使用动画覆盖轨道和头像蒙版来替换动画轨道的上半身动画。例如，可以使用此技术来制作人形机器人在庆祝胜利时行走的动画。

此工作流程使用名为 `DefaultMale` 的人形模型和来自 [游戏序列示例 ](samp-gameplay-demo.md) 的动画源资源作为示例。有关 Timeline 包中可用示例以及如何将这些示例导入到其项目中的信息，请参阅 [Timeline Samples](samp-overview.md)]。

此工作流程从一个 Timeline 实例开始，该实例具有绑定到 `DefaultMale` 人形模型的动画轨道。动画轨道有一个动画片段，从第 0 帧开始，循环两次，持续时间为 216 帧。

![](images/tl-mask-start.png)

_`DefaultMale` 人形模型链接到 Timeline 实例 (`OverrideTL`)，动画轨道绑定到​​同一模型 (`DefaultMale`)，并带有循环两次的 Walk 动画片段。_

在此工作流程中，要添加动画覆盖轨道并覆盖上半身动画，请执行以下步骤：

1. 在动画轨道的轨道头中，单击**更多**(**⋮**) 菜单并选择**添加覆盖轨道**。名为 `Override 0` 的动画覆盖轨道链接到选定的动画轨道。

请注意，动画覆盖轨道未绑定到 GameObject。由于动画覆盖轨道链接到上面的动画轨道，因此覆盖轨道绑定到​​相同的 GameObject：`DefaultMale` 人形机器人。

![](images/tl-mask-override.png)

_带有动画覆盖轨道的动画轨道。更多 (⋮) 菜单图标以红色表示。_

2. 从其项目中，将带有上半身动画的动画源资源拖到 Override 轨道中。此工作流程使用 [游戏序列示例 ](samp-gameplay-demo.md) 中的 `Vct_Dnc_anim1` 动画源资源。

3. 定位片段并调整其大小，以选择要与“步行”片段组合的上半身动画。 Override 轨道上的动画片段也应与 Walk 片段的大小相匹配。

![](images/tl-celebrate-clip.png)

_动画覆盖轨道包含完整 `Vct_Dnc_anim1` 动画源资源（帧 630 到 846）的修剪部分。该片段还被定位并调整大小以匹配父动画轨道上的动画片段 (`Walk`)。_

4. 播放 Timeline 实例。胜利舞蹈片段 `Vct_Dnc_anim1` 完全覆盖 `Walk` 片段。要将动画片段中的下半身动画与“动画覆盖”片段中的上半身动画组合起来，必须为“动画覆盖”轨道指定一个头像蒙版。

5. 要指定头像遮罩，请选择覆盖轨道以查看其 [Inspector 窗口](insp-trk-anim.md) 中的轨道属性]。

![](images/insp-override-track-props.png)

_动画覆盖轨道的轨道属性与动画轨道相同_

6. 在 Inspector 窗口中，为 Avatar Mask 属性指定一个遮罩下半身动画的 Avatar Mask。如果没有遮盖下半身的头像面具，请参阅 [头像面具 window](https://docs.unity3d.com/Manual/class-AvatarMask.html) 了解如何创建头像面具。

指定下半身头像遮罩后，选择该遮罩并启用**应用头像遮罩**复选框。头像遮罩切换按钮出现在覆盖轨道名称旁边。

![](images/tl-avatar-mask-icon.png)

_在轨道头中，启用的 Avatar Mask 表示“Animation Override”轨道使用 Avatar Mask。_

7. 播放 Timeline 实例。在此示例中，`DefaultMale` 人形机器人使用 `Vct_Dnc_anim1` 片段中的上半身动画和 Walk 片段中的下半身动画。

要暂时禁用头像遮罩，请关闭头像遮罩开关。这与禁用 Inspector 窗口中的**应用头像蒙版**复选框相同。
