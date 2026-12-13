# 制作人形动画

此工作流程演示了如何使用 Timeline 实例为人形模型设置动画，使其向左转并开始行走。

尽管此工作流程使用人形机器人，但可以将此动画方法用于任何 GameObject。

此工作流程使用名为 `DefaultMale` 的人形模型和来自 [游戏序列示例 ](samp-gameplay-demo.md) 的动画源资源作为示例。有关 Timeline 包中可用示例以及如何将这些示例导入到其项目中的信息，请参阅 [Timeline Samples](samp-overview.md)]。

此工作流程从一个 Timeline 实例开始，该实例具有绑定到 `DefaultMale` 人形模型的空动画轨道。

![](images/tl-human-start.png)

_链接到 Timeline 实例 (`HumanTL`) 的 `DefaultMale` 人形模型，具有绑定到同一模型的空动画轨道_

在制作人形模型动画时，此工作流程演示了如何执行以下操作：
1. [添加并定位动画片段](#addclips)。
1. [匹配片段偏移](#matchclips)。
1. [在片段之间创建混合](#blendclips)。
1. [手动调整片段偏移量，减少脚步滑移](#reduceslide)。

<a name="addclips"></a>
## 添加并定位动画片段

1. 从其项目中，将动画源资源拖到动画轨道中以添加新的动画片段。

 拖动源资源会在同一轨道上添加动画片段。 动画片段的持续时间与源资产匹配。

1. 要在内容视图中定位、调整大小或修剪动画片段，请选择**混合模式**作为编辑模式。

 有[三种编辑模式](clip-overview.md)影响 Timeline 窗口的编辑行为。当 Timeline 窗口处于**混合模式**时，可以拖动以定位、修剪和混合片段。

 用户还可以选择动画片段来修改 Inspector 窗口中的 [动画片段属性 ](insp-clip-anim.md)，包括其开始、结束和持续时间。

 ![](images/tl-mix-mode-turnleft-clip.png)

 _混合模式（红色）是选定的编辑模式。 `TurnLeft` 片段定位于从第 0 帧开始。_

1. 添加第二个动画片段。此工作流程添加一个行走片段 (`Walk`)，定位该片段，使其在第一个片段之后立即开始，并调整第二个片段的大小以包含一个循环。

 ![](images/tl-human-all-clips.png)

 _带有 `TurnLeft` 和 `Walk` 动画片段_ 的动画轨道

1. 播放 Timeline 实例。在此示例中，`DefaultMale` 动画在每个动画片段之间跳转，因为它在每个片段末尾的位置和旋转与下一个动画片段开始时的位置和旋转不匹配。

 ![](images/spec-human-before-match.png)

 _PH0__ 在 `TurnLeft` 动画片段（结束于第 105 帧 (A)）和 `Walk` 动画片段（开始于帧 106 (B) 的幽灵模型）之间跳转_

<a name="matchclips"></a>
## 匹配片段偏移

要修复片段之间的动画跳跃，请匹配每个动画片段的偏移量。 Timeline 窗口提供了[匹配偏移量的不同方法](clip-match.md)。此工作流程演示了如何将动画片段与上一个片段进行匹配。

在此工作流程中，要将 TurnLeft 片段与上一个片段匹配，请执行以下步骤：

1. 选择“左转”片段。

1. 单击鼠标右键​​选定的片段，然后从上下文菜单中选择“**与上一个片段匹配偏移**”。

 人形生物在第二个动画片段 (`Walk`) 开始处的位置和旋转与人形生物在第一个动画片段结束处的位置和旋转相匹配。

 ![](images/spec-human-after-match.png)

 `Walk` 动画片段开始处的重影 `DefaultMale`（从第 106 帧开始） (B)，与 `TurnLeft` 动画片段末尾处的 `DefaultMale` 的位置和旋转相匹配，该 `TurnLeft` 动画片段结束于第 105 帧 (A)_

1. 再次播放 Timeline 实例。
 尽管人形机器人的位置和旋转匹配，但两个动画片段之间仍然存在跳跃，因为人形机器人处于不同的姿势：
 * `TurnLeft` 动画片段结束时，双脚着地，双臂稍微抬起。
 * 在 `Walk` 动画片段开始时，左腿离开地面，手臂处于放松位置。

 要删除跳跃并在这两个姿势之间过渡，可以[创建一个 Blend](#blendclips)。

<a name="blendclips"></a>
## 在片段之间创建混合

创建混合以在两个不同的动画或姿势之间无缝混合。 Timeline 窗口包括许多不同的方法来[在动画片段之间创建混合](clip-blend.md)。

要创建混合，请移动动画片段直至其与另一个动画片段重叠。

用户可能需要调整动画片段的大小、混合区域、片段输入值以及每个 Blend Curves 的形状，以在两个姿势之间创建更平滑的过渡。

例如，在 `TurnLeft` 片段和 `Walk` 片段之间的过渡中，`Walk` 片段被重新定位为从第 83 帧开始。片段属性的其余部分与默认值保持不变。

![](images/tl-human-blend.png)

_重叠两个片段以在两个动画片段_ 之间创建平滑过渡

当 `TurnLeft` 片段过渡到 `Walk` 片段时，混合消除了姿势之间的明显跳跃。大多数身体部位之间的过渡看起来很自然，但在这种情况下，脚的不同位置之间的混合会导致不自然的滑动。

<a name="reduceslide"></a>
## 减少脚部滑动

要减少脚滑动，请手动调整动画片段的偏移量，以使脚的位置变化不太剧烈。

要手动调整偏移，请按照下列步骤操作：

1. 在 Timeline 窗口中选择动画片段，然后在 Inspector 窗口中展开**动画可播放资源**。

 ![](images/insp-clip-anim-playable-walk.png)

 _**动画可播放资源**属性包括 **片段 Transform 偏移**_

 在此示例中，为 X 位置。行走动画片段的 **片段 Transform 偏移** 的 Z 位置和 Y 旋转不为零，因为在此工作流程的前面执行了**与上一个片段的匹配偏移**。与上一个片段匹配将这些值设置为与上一个动画片段末尾处的人形机器人的根相匹配。

1. 选择动画片段后，使用以下方法之一：
 * 在 Inspector 窗口的 **Clip Transform Offsets** 下，更改相应 **Position** 属性的值。
 * 在 Inspector 窗口的 **Clip Transform Offsets** 下，启用移动工具。移动小控件出现在动画片段根部的 Scene 视图中。在 Scene 视图中，拖动“移动小工具”。

 ![](images/spec-scene-insp-move-gizmo.png)

 _启用移动工具 (A) 以查看移动小工具 (B)_
