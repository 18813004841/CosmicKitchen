# 定制示例

自定义示例示例包括轨道组、轨道、片段、标记、信号和操作，演示如何扩展和自定义 Unity 的 Timeline。

要导入 Customization Samples 场景并打开其 Timeline 实例，请执行以下操作：

1. [将自定义示例 sample](samp-overview.md)导入到其项目中。
1. 在 Project 窗口中，转到 `Assets/Samples/Timeline/<version>/Customization Samples/Demo/Scenes`，其中 `<version>` 是用户安装的 Timeline 包版本。
1. 双击名为 `Timeline_CustomTracks` 的场景。
1. 要打开 Timeline 实例，请在 Hierarchy 窗口中选择 `Timeline` GameObject。名为 `CustomTracks` 的 Timeline 实例显示在 Timeline 窗口中。
1. 如果 Timeline 窗口未打开，请转至**窗口** &gt; **排序** &gt; **Timeline**。

![CustomTracks Timeline 实例](images/tl-samp-ct-instance.png)

_`CustomTracks` 与 `Timeline` GameObject_ 关联的 Timeline 实例

此示例使用 `CustomTracks` Timeline 实例来演示不同的自定义标记、轨道、脚本和菜单项。这些自定义内容作为单个序列播放，带有来自自定义文本轨道的标题和来自自定义注释标记的注释。

该 Timeline 实例中的主要定制如下：

* [注释标记](#annosamp)：此自定义标记注释自定义轨道、文本、视频和动画片段。这些标记放置在标记轨道、自定义轨道和动画轨道上。
* [时间膨胀轨道](#timesamp)：此自定义轨道创建时间膨胀效果，减慢动画以进行强调。
* [视频轨道](#videosamp)：此自定义轨道播放视频片段。
* [文本轨道](#textsamp)：此自定义轨道使用 TextMeshPro 组件描述带有标题的其他自定义轨道。
* [Tween track](#tweensamp)：此自定义轨道提供了可用于简单变换运动的轨道。

<a name="annosamp"></a>
## 注释标记

此自定义标记可以注释自定义轨道、文本、视频和动画片段。这些标记放置在标记轨道、自定义轨道和动画轨道上。

自定义注释标记使用脚本覆盖默认 Timeline 标记行为和 USS（Unity 样式表）以默认标记外观。还有用于添加菜单项的自定义脚本，这些菜单项添加注释标记并从剪贴板复制文本。

<a name="timesamp"></a>
## 时间膨胀轨道

时间膨胀轨道提供了调整 Unity 的 `Time.timeScale` 全局的轨道和片段脚本。修改此全局的最常见用法是创建时间扭曲效果，其中动画减慢以进行强调。这被称为**子弹时间**效应。

此示例演示了如何：

* 创建一个自定义 TrackMixer `PlayableBehaviour` 来执行片段值的自定义混合。
* 在 `PlayableBehaviour` 中设置和恢复 Unity 全局值。
* 支持自定义片段的混合和推断。
* 使用 Curves 视图和 `PlayableBehaviour` 模板对自定义片段数据进行动画处理。

＃＃＃ 用法

选择**添加**(**+**) 菜单 ![](images/button-add-track-menu.png) 并选择 **Timeline.Samples** &gt; **时间膨胀轨道**以添加新的时间膨胀轨道。

将片段添加到轨道，并使用 Inspector 窗口设置片段的时间刻度值。用户还可以使用 Timeline 窗口中的 Curves 视图来设置时间刻度的动画。混合片段以创建过渡。


<a name="videosamp"></a>
## 视频轨道示例

视频轨道示例提供了播放视频片段的轨道。此示例演示了如何：

* 通过自定义片段使用混合、速度和片段。
* 使用多个 `ClipEditor` 来自定义片段绘图。
* 使用混合器 `PlayableBehaviour` 执行前瞻操作。
* 使用 `PlayableBehaviour` 管理 `UnityEngine.Object` 生命周期 (`VideoPlayer`)。
* 使用 ExusedReferences 引用 `PlayableAsset` 中的场景组件。

＃＃＃ 用法

将导入的视频从 Project 窗口拖到 Timeline 实例中以创建视频轨道和视频片段。

视频片段提供了多个播放选项，包括选择哪个摄像机渲染视频以及哪个音频源播放音频。如果未指定摄像机，则视频片段使用主摄像机。如果未指定音频源，则直接播放音频。

视频播放选项是在 Inspector 窗口中为每个片段设置的。要查看这些选项，请选择视频片段并展开**视频可播放资源**。

### 已知问题

* 视频轨道支持缓入和缓出，但不支持视频之间的混合，并且可能会产生意想不到的结果。
* 使用视频片段编辑 Timeline 实例可能会导致混合结果闪烁或意外更改。
* 使用视频片段循环 Timeline 实例可能会导致视频不同步。


<a name="textsamp"></a>
## 文本轨道

文本轨道需要 TextMeshPro 包。文本轨道提供显示字幕或其他类似类型消息的轨道和片段脚本。

此示例演示了如何：

* 在自定义轨道中注册自定义属性。
* 使用混音器 (`PlayableBehaviour`) 执行自定义片段混合。
* 通过 `PlayableBehaviour` 模板对 Curves 视图中的自定义片段属性进行动画处理。
* 使用 `ClipEditor` 对片段中的更改做出反应。


<a name="tweensamp"></a>
## Transform 补间轨道示例

Transform Tween Track 提供了用于两点之间简单变换运动的轨道。本轨道演示了如何：

* 创建自定义片段、自定义轨道和混音器。
* 使用 PlayableGraph API 转换 GameObject。
* 使用 `ClipEditor` 自定义片段。

＃＃＃ 用法

使用 Transform Tween 轨道进行简单的变换运动。所有平移均沿直线进行，但可以通过动画曲线控制速度。 Tween 轨道绑定到​​用户要移动的场景 `Transform`。

|**属性**|**描述**|
|:---|:---|
| **起始地点**|场景中的 GameObject，可玩对象用作起始参考。该参考是起始位置、旋转或两者。如果“开始位置”设置为空，则 Transform 在可玩游戏开始时使用其自己的位置、旋转或两者。 |
| **结束地点**|场景中的 GameObject，可玩对象用作结束参考。该参考是结束位置、旋转或两者。如果“结束位置”设置为 null，则当可玩游戏结束时，Transform 将使用自己的位置、旋转或两者。 |
| **补间位置**| Transform 的位置是否改变。 |
| **补间旋转**| Transform 的旋转是否改变。 |
