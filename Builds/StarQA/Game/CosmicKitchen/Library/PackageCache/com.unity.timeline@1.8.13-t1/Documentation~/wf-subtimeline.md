# 创建一个子 Timeline 实例

此工作流程演示了如何通过将一个 Timeline 实例嵌套在另一个 Timeline 实例中来创建单个过场动画。

此工作流程使用[游戏序列示例](samp-gameplay-demo.md)。有关 Timeline 包中可用示例以及如何将这些示例导入到其项目中的信息，请参阅 [Timeline Samples](samp-overview.md)]。

为了演示如何组合两个 Timeline 实例，该工作流程分为以下主要任务：
1. [设置主 Timeline 实例](#setupinstance)。
1. [Add a 控制轨道 and create a Sub-Timeline 实例](#subtimeline)。
1. [调整控制片段](#adjclip)。
1. [播放结果](#playresult)。

<a name="setupinstance"></a>
## 设置主 Timeline 实例

此工作流程演示了如何组合两个 Timeline 实例来创建单个过场动画。默认情况下，在游戏序列演示场景中，`CanSubTimeline` 子 Timeline 实例已与 `GameplaySequence` Timeline 实例组合。

在演示如何组合两个 Timeline 实例之前，请删除子 Timeline 实例。为此，请按照下列步骤操作：

1. 加载 `GameplaySequence` 场景并打开 Timeline 窗口中的 `GameplaySequence` Timeline 实例。

 请参阅[游戏序列演示](samp-gameplay-demo.md)，了解如何加载 `GameplaySequence` 场景并显示 `GameplaySequence` Timeline 实例的步骤。

1. 在 Timeline 窗口中，展开道具轨道组。

 道具轨道组包含激活 `Table` 和 `Can` GameObject 并为其设置动画的轨道。 Props Track 组还包含嵌套 `CanSubTimeline` Timeline 实例的 `Can Sub-Timeline` Control 轨道。此 Timeline 实例在 `Can` GameObject 弹起并从桌子上掉落时对其进行动画处理。

 ![](images/tl-props-expanded.png)
 _Props Track 组在 Timeline 窗口中展开，并选择了 Can Sub-Timeline 轨道_

 由于此工作流程演示了如何组合两个 Timeline 实例，因此用户应该删除嵌套的 `CanSubTimeline` Timeline 实例。

1. 要删除嵌套的 `CanSubTimeline` Timeline 实例，请删除 `Can Sub-Timeline` 控制轨道。

 要删除 `Can Sub-Timeline` 控制轨道，请从其轨道头中选择更多 (⋮) 菜单，然后选择**删除**。这是从 Timeline 实例中删除轨道的一种方法。 Timeline 窗口包括其他方法[删除轨道](trk-delete.md)。

<a name="subtimeline"></a>
## 添加控制轨道并创建子 Timeline 实例

要将 `CanSubTimeline` Timeline 实例嵌套在 `GameplaySequence` Timeline 实例中，请执行以下操作：

1. 在场景中，选择与将成为主 Timeline 实例的 Timeline 实例关联的 GameObject。

 在此工作流程中，`GameplaySequence` 是主 Timeline 实例。它与 `Timeline` GameObject 相关。

 ![](images/hier-timeline-go.png)

 _选择 `Timeline` GameObject 以在 Timeline 窗口_ 中显示 `GameplaySequence` Timeline 实例

1. 当 Timeline 窗口显示 `GameplaySequence` Timeline 实例时，启用锁定图标。

 锁定后，当选择 GameObject 时 Timeline 窗口不会更改。这使得设置或修改 Timeline 实例变得更加容易。

1. 将控制轨道添加到道具轨道组。

 为此，请单击 Prop Track 组名称旁边的**添加**(**+**) 按钮，然后选择**控制轨道**。

 ![](images/tl-props-add-menu.png)

 _Prop Track 组名称旁边的添加按钮 (A)。_

 在 Prop Track 的末尾添加了一个新的控制轨道。用户可能需要滚动 Timeline 窗口才能查看新的控制轨道。

 控制轨道是用于添加粒子系统、Prefab 实例、ITimeControl 脚本或嵌套 Timeline 实例的特殊轨道。

1. 在场景层次结构中，找到与要嵌套的 Timeline 实例关联的 GameObject。

 在此工作流程中，用户想要嵌套与 `CanSubTimeline` GameObject 关联的 `CanSubTimeline` Timeline 实例。此 GameObject 位于 `Table` 层次结构内。

 ![](images/hier-cansubtimeline-go.png)

 _CanSubTimeline 与 CanSubTimeline GameObject_ 关联

1. 选择 `CanSubTimeline` GameObject 并将其拖动到用户添加到道具轨道组的控制轨道中。

 Timeline 窗口将控制片段放置在用户释放 `CanSubTimeline` GameObject 的位置。 控制片段设置为与 `CanSubTimeline` Timeline 实例相同的大小。

 当一个 Timeline 实例嵌套在另一个 Timeline 实例中时，嵌套的实例称为子 Timeline 实例。

 ![](images/tl-props-control-clip.png)

 **(A)** 使用控制片段。<br/> 控制轨道 **(B)** 控制片段中的向下箭头表示控制片段包含子 Timeline 实例。<br/>

1. 要查看子 Timeline 实例，请双击其控制片段。

 **本地**或**全局**按钮指示 Timeline 标尺是显示子 Timeline 实例的本地时间还是主 Timeline 实例的全局时间。

 当编辑子 Timeline 实例时，Timeline 标题会显示 Timeline 和子 Timeline 实例的面包屑列表。可以有许多嵌套的子 Timeline 实例。

 ![](images/anno-tl-sub-timeline.png)

 **(A)** 本地或全局按钮。<br/>**(B)** 具有面包屑列表或嵌套子 Timeline 实例的子 Timeline 实例。<br/>

 用户无法更改子 Timeline 实例的持续时间。必须返回主 Timeline 实例并更改控制片段的持续时间才能更改子 Timeline 实例的持续时间。

1. 在 Timeline 选择器旁边的面包屑列表中单击主 Timeline 实例的名称，以返回到主 Timeline 实例。

<a name="adjclip"></a>
## 调整控制片段

创建子 Timeline 实例后，用户可能需要重新定位其控制片段以确保主 Timeline 实例和子 Timeline 实例中的动画之间的平滑过渡。

例如，在此工作流程中，当角色撞到桌子时，`TableBase` 动画轨道会在子 Timeline 控制并为罐头制作动画之前先对桌子进行动画处理。

为了确保这两个动画之间的平滑过渡，必须将控制片段重新定位到桌子开始移动时。为此，请按照下列步骤操作：

1. 在 Timeline 实例中，为 Can 子 Timeline 选择控制片段。

 ![](images/insp-can-subtimeline.png)

 _CanSubTimeline 控制片段的属性显示在 Inspector 窗口_ 中

1. 将控制片段的 **Start** 设置为帧 833。

 这是 `StaticCan` 激活片段处于活动状态时的最后一帧。这也是 `TableBase` 关键帧动画开始时的帧。

<a name="playresult"></a>
## 播放结果

要正确预览整个过场动画，包括具有循环慢跑动画的 `Player` 角色，请单击 [在游戏视图中播放](https://docs.unity3d.com/Manual/GameView.html)。

如果尝试在 Timeline 窗口中预览此动画，则 `Player` 角色在大部分过场动画中都会以 T 字姿势显示，因为 `jog` 动画器状态仅在运行时可用。
