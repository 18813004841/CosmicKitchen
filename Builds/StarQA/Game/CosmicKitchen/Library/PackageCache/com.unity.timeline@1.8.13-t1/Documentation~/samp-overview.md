# Timeline 示例

Timeline 包包含示例项目，演示如何使用和自定义轨道、片段、标记和菜单项。

![](images/pkg-import-samples-182.png)

_1.8.2 版的 Timeline 包列出了可用的 Timeline 示例项目。示例项目首先添加到版本 1.5._ 的 Timeline 包中

导入示例项目：

1. 展开“包管理器”窗口中的“Timeline”条目。
1. 选择当前安装的 Timeline 包。
1. 展开 **Samples** 或选择 **Samples** 选项卡以显示可用 Timeline 示例项目的列表。
1. 单击要导入的示例旁边的“**导入**”。如果已经导入了示例，请单击“**重新导入**”将示例重新导入到其项目中。重新导入样本时，用户对样本、其资源、场景和文件所做的任何更改都将被原始样本覆盖。

“包管理器”窗口将示例文件导入或重新导入到 Project 窗口中的 `Assets/Samples/Timeline/<version>`，其中 `<version>` 是已安装的 Timeline 包版本。

根据示例的不同，其资源、场景和文件的位置可能有所不同。有关详细信息，请参阅每个 Timeline 示例的专用主题。Timeline 包包含以下 Timeline 示例：

|**示例**|**描述**|
|:---|:---|
|[自定义示例](samp-custom-samples.md) |此示例项目包括一个具有不同自定义轨道的 Timeline 实例，用于演示时间膨胀、视频、文本、补间和角色动画。此示例还包括一个用于注释片段和轨道以及轨道组的自定义标记。<br/><br/>使用此示例项目中的示例作为用户自己的 Timeline 轨道自定义的基础。
|[游戏序列演示](samp-gameplay-demo.md) |此示例项目包括一个具有多个轨道组、轨道、动画角色、效果和摄像机开关的 Timeline 实例，演示如何使用 Unity 的 Timeline 创建过场动画。<br/><br/>此过场动画的特点是一个慢跑的角色 (`Player`) 与另一个角色 (`Character2`) 发生碰撞。然后 `Character2` 角色撞到桌子，导致罐子掉落并在地板上弹跳。 `Character2` 角色向 `Player` 角色做出手势，后者在过场动画结束时继续慢跑。|
