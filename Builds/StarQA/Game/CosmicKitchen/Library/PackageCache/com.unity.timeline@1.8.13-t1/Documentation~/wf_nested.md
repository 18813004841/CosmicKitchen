# 嵌套 Timeline 实例

Timeline 支持嵌套 Timeline 实例。嵌套 Timeline 实例指添加在另一个 Timeline 实例内的 Timeline 实例。**主 Timeline 实例** 指包含其他 Timeline 实例的主 Timeline 实例或父 Timeline 实例。

如果有一个大型团队负责项目的不同方面，并且希望他们协作处理同一个影片或过场动画，嵌套 Timeline 实例会很有用。

例如，正在开发一款解谜游戏，开场影片中角色走入画面，同时游戏棋盘上的棋子移动到位。可以为角色走入画面创建一个主 Timeline 实例。可以为游戏棋盘动画创建另一个 Timeline 实例。然后，可以将游戏棋盘动画嵌套到角色走入画面的主 Timeline 实例中。

![主 NestTL Timeline 实例包含角色行走和主题音乐。控制轨道会为游戏棋盘动画嵌套 BoardTL Timeline 实例。](images/workflow_nesting_done.png)

_主 NestTL Timeline 实例包含角色行走和主题音乐。控制轨道会为游戏棋盘动画嵌套 BoardTL Timeline 实例。_

通过创建带有嵌套 Timeline 实例的主 Timeline 实例，不同团队可以处理不同动画，然后将这些动画组合到一个主 Timeline 中。在解谜游戏示例中，一个团队可以处理角色 Timeline 实例，另一个团队可以处理游戏棋盘动画。

当有两个 Timeline 实例，并且想将一个实例嵌套到另一个中时，请打开想作为主 Timeline 实例的 Timeline 实例。为了确保 Timeline 窗口不会在选择 GameObject 时切换，请单击 lock 图标。

在场景中找到与要嵌套到主 Timeline 实例内的 Timeline 实例关联的 GameObject。将该 GameObject 拖到 Timeline 窗口的 Clips 视图中。

Timeline 窗口会创建控制轨道，并将控制片段放置在放下 GameObject 的位置。控制片段会设置为与 Timeline 实例相同的大小。当控制片段包含嵌套 Timeline 实例时，其名称旁边会出现向下箭头。要从主 Timeline 编辑嵌套 Timeline 实例，请双击其控制片段。

![双击控制片段，以从主 Timeline 内部编辑嵌套的 BoardTL Timeline 实例](images/workflow_nesting_double_click.png)

_双击控制片段，以从主 Timeline 内部编辑嵌套的 BoardTL Timeline 实例_

嵌套 Timeline 实例名称旁边会出现警示图标，因为 Timeline 播放头位于嵌套 Timeline 的范围之外。Timeline 还会禁用 Timeline 播放头控件。

编辑嵌套 Timeline 实例时，不能更改嵌套 Timeline 实例的持续时间。必须返回主 Timeline 实例，并更改控制片段的持续时间，才能更改嵌套 Timeline 实例的持续时间。要返回主 Timeline，请单击主 Timeline 实例的名称。

Timeline 窗口处于此状态，是因为默认情况下，主 Timeline 实例中控制片段的大小决定嵌套 Timeline 实例何时处于激活状态。使用以下方法之一可更改此状态并编辑嵌套 Timeline 实例：

* 单击 Timeline ruler，将 Timeline 播放头移动到嵌套 Timeline 内。这会启用编辑和 Timeline Playback Controls。
* 在主 Timeline 实例中，在双击控制片段之前，将 Timeline 播放头移动到控制片段内。
* 在主 Timeline 实例中，选择控制片段，并在 Inspector 窗口中禁用 Control Activation 属性。

![禁用 Control Activation 属性，使嵌套 Timeline 实例在主 Timeline 实例的整个持续时间内保持激活状态。](images/workflow_nesting_control_disabled.png)

_禁用 Control Activation 属性，使嵌套 Timeline 实例在主 Timeline 实例的整个持续时间内保持激活状态。_
