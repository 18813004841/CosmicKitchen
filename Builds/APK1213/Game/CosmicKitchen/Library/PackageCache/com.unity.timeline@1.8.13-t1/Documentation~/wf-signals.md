# 使用脚步标记和信号

此工作流程演示如何使用 Timeline 标记、信号资源和 Signal Receiver 组件来播放足迹的音频源。

此工作流程使用名为 `DefaultMale` 的人形模型和来自 [游戏序列示例 ](samp-gameplay-demo.md) 的动画源资产来实现步行和步行到慢跑循环。有关 Timeline 包中可用示例以及如何将这些示例导入到其项目中的信息，请参阅 [Timeline Samples](samp-overview.md)]。

为了演示如何使用标记和信号，该工作流程分为以下主要任务：
1. [设置 Timeline 实例](#setupinstance)。
1. [添加文件、资产和组件](#addfiles)。
1. [决定在何处添加标记](#addwhere)。
1. [为第一个左足迹添加标记和信号](#add1stleft)。
1. [为第一个右足迹添加标记和信号](#add1stright)。
1. [为剩余足迹添加标记和信号](#addrem)。
1. [预览并调整每个标记](#playadjust)。

<a name="setupinstance"></a>
## 设置 Timeline 实例

要遵循此工作流程，请创建一个具有单个轨道的 Timeline 实例，该轨道通过步行周期或角色的脚偶尔接触地板的任何动画来为角色设置动画。用户还可以使用 [Animate a humanoid](wf-anim-human.md) 工作流程的结果。

此工作流程中的 Timeline 实例名为 `SignalsTL`，有一个绑定到 `DefaultMale` 模型的动画轨道。动画轨道以步行循环开始，并融入步行到慢跑循环。 Timeline 实例与一个名为 `Timeline` 的空 GameObject 关联。

![](images/tl-signal-start.png)

_此工作流程使用 Timeline 实例 (SignalsTL) 以及 `DefaultMale` 模型先走后慢跑_

<a name="addfiles"></a>
## 添加文件、资产和组件

在添加标记和信号之前，根据用户希望 Timeline 实例与之交互的内容，用户可能需要向项目添加其他文件、资源和组件。

例如，此工作流程根据 `DefaultMale` 角色的哪只脚接触地板来播放两个不同音频源之一。在添加标记和信号来播放足迹之前，必须执行以下操作：

1. [将音频文件](#addaudio)添加到其项目中。
2. [在 `LeftFoot` 中添加 Audio Source](#leftsrc)，播放左脚步声音频文件。
3. [在 `RightFoot` 中添加 Audio Source](#rightsrc)，播放右脚步声音频文件。

<a name="addaudio"></a>
### 将音频文件添加到其项目中

此工作流程使用名为 `footsteps1.wav` 和 `footsteps2.wav` 的音频文件。这些是从免版税网站下载的免费软件脚步声。

在项目中使用音频文件之前，必须将它们添加到 `Assets` 文件夹中。可以使用以下方法之一来执行此操作：
* 使用其操作系统将音频文件复制或移动到项目文件夹中的 `Assets` 文件夹。
* 将文件从操作系统拖到 Project 窗口中的 `Assets` 文件夹中。
* 在 Project 窗口中，选择 `Assets` 文件夹，然后单击鼠标右键并从上下文菜单中选择“**导入新资源**”。使用显示的“导入”对话框选择要移动到 `Assets` 文件夹的文件。

为了使其资产保持井井有条，建议用户在 `Assets` 文件夹中为每种类型的资产、文件或资源创建其他文件夹。例如，可以创建一个名为 `Audio` 的文件夹来存储音频文件。 Unity 可识别 `Assets` 文件夹内子文件夹中的资源和文件。

![](images/proj-signals-audio.png)

_音频文件 `footsteps1.wav` 和 `footsteps2.wav` 被复制或移动到 `Assets` 文件夹内的 `Audio` 文件夹_

<a name="leftsrc"></a>
### 为左足迹添加音频源

将音频文件添加到项目后，添加音频源组件以播放 `LeftFoot` 的音频文件。

1. 在场景层次结构中，导航并选择 `DefaultMale` 角色层次结构中的 `LeftFoot`。

 ![](images/hier-leftfoot.png)

 _`LeftFoot` 在 `DefaultMale` 层次结构_中选择

2. 选择 `LeftFoot` 后，在 Inspector 窗口中单击添加组件。
3. 从组件列表中，选择**音频** &gt; **音频源**。
4. 在音频片段字段中，选择选择器（圆圈）并选择 `LeftFoot` 接触地板时要播放的音频文件。
5. 在 `LeftFoot` 的音频源组件中，禁用 **Play On Awake**，以便音频源在切换到 [游戏视图中的播放模式](https://docs.unity3d.com/Manual/GameView.html) 时不会自动播放。

 ![](images/insp-leftfoot-audiosrc.png)

 _`LeftFoot` 的音频源，已选择音频文件并禁用“唤醒时播放”_

<a name="rightsrc"></a>
### 添加正确脚步声的音频源

在 `LeftFoot` 具有音频源组件后，请按照相同的步骤操作，但对于 `RightFoot` 除外。

1. 在场景层次结构中，导航并选择 `DefaultMale` 角色层次结构中的 `RightFoot`。

 ![](images/hier-rightfoot.png)

 _`RightFoot` 在 `DefaultMale` 层次结构_中选择

2. 选择 `RightFoot` 后，在 Inspector 窗口中单击添加组件。
3. 从组件列表中，选择**音频** &gt; **音频源**。
4. 在音频片段字段中，选择选择器（圆圈）并选择 `RightFoot` 接触地板时要播放的音频文件。
5. 在 `RightFoot` 的音频源组件中，禁用 **Play On Awake**，以便音频源在切换到 [游戏视图中的播放模式](https://docs.unity3d.com/Manual/GameView.html) 时不会自动播放。

 ![](images/insp-rightfoot-audiosrc.png)

 _`RightFoot` 的音频源，已选择音频文件并禁用“唤醒时播放”_

<a name="addwhere"></a>
## 决定在哪里添加标记

导入音频文件并创建音频源组件后，下一步是添加在特定时间点播放这些音频源的 Timeline 标记。

在 Timeline 窗口中，可以将 Timeline 标记添加到与 GameObject 关联的任何轨道。添加 Timeline 标记的最合适轨道取决于用户希望这些标记与之交互的内容。

在此工作流程中，用户希望这些 Timeline 标记播放已添加到 `LeftFoot` 和 `RightFoot` GameObject 的音频源。这些 GameObject 位于 `DefaultMale` 层次结构中。因此，用户应该将 Timeline 标记添加到绑定到 `DefaultMale` 层次结构的动画轨道。

<a name="add1stleft"></a>
## 为第一个左脚步声添加标记和信号

在此步骤中，在 `DefaultMale` 动画轨道上为第一个左脚步声添加标记、设置其属性，并创建 Signal Asset。还需要向 `DefaultMale` GameObject 添加 Signal Receiver 组件。

1. 将 Timeline 播放头移动到 `DefaultMale` 角色的左脚第一次接触地板的位置。播放头位置字段显示时间（以帧为单位）。在此工作流程中，左脚在第 27 帧首次接触地板。

1. 在 `DefaultMale` 动画轨道的轨道头上，单击 More 菜单 (⋮)，然后选择 **Add Signal Emitter**。这会在 Timeline 播放头所在位置向动画轨道添加 Timeline 标记。

 添加 Timeline 标记时，可以为要添加的 Timeline 标记选择 Signal Emitter 类型。默认情况下，Signal Emitter 类型是唯一可用的发射器类型。

 当添加 Timeline 标记时，它会被自动选择，并且其属性显示在 Inspector 窗口中。如果 Inspector 窗口不显示 Timeline 标记属性，请单击 Timeline 标记将其选中。

 ![](images/insp-first-left.png)

 _Inspector 窗口带有“创建信号”和“添加 Signal Receiver”按钮_

 在 Timeline 窗口中，请注意此 Timeline 标记是用警告图标绘制的。这表明 Timeline 标记尚未链接到 Signal Asset。

 ![](images/tl-signal-warning.png)

 _Timeline 标记已添加到 `DefaultMale` 动画轨道并带有警告图标_

1. 要删除警告图标，可以创建新的 Signal Asset 或将标记与现有的 Signal Asset 相关联。在此工作流程中，由于用户尚未为左脚创建 Signal Asset，因此请执行以下操作之一：
 * 如果其项目不包含信号资源，Inspector 窗口会提示用户单击**创建信号**按钮。
 * 如果其项目至少包含一个 Signal Asset，请从 **Emit Signal** 下拉菜单中选择 **Create Signal**。

 将出现一个对话框，提示用户输入正在创建的信号资产的名称和位置。用户还可以指定标签来识别信号资产。

1. 将名称命名为 Signal Asset，选择位置，然后单击 **Save**。

 Signal Asset 定义 Timeline 标记和 Signal Receiver 之间的关系。可以为许多不同的 Timeline 标记多次重复使用 Signal Asset。

 此工作流程将 Signal Asset 命名为 `LeftFootSignal.Signal`，以将其与右脚的 Signal Asset 区分开来，并与 `LeftFoot` GameObject 区分开来。

 此工作流程还将信号资产保存到 `Assets` 文件夹内名为 `Signals` 的文件夹中。 `Signals` 文件夹是可选的。它用于组织 Assets 文件夹中的资源。

1. 单击 **添加 Signal Receiver** 创建并定义 Signal Receiver 组件。

 Signal Receiver 组件将添加到绑定到具有所选 Timeline 标记的轨道的 GameObject 中。在此工作流程中，Signal Receiver 组件被添加到 `DefaultMale` GameObject 中。

 选择 Timeline 标记后，Inspector 窗口显示与 Signal Receiver 组件相同的属性，但 **接收器组件 on** 属性除外。

 Signal Receiver 属性中的表包括信号列和反应列。信号列列出了 Signal Receiver 接收的信号。反应列定义了收到信号时执行的操作。

 ![](images/insp-first-left-signal.png)
 _废话_

 **(A)** 带有 Signal Receiver 组件 <br/> 的 GameObject**(B)** 反应类型<br/>**(C)** 目标函数<br/>**(D)** 反应目的地<br/>

1. 在反应列中，选择**编辑器和运行时**作为反应类型。这可确保 Signal Receiver 在 Timeline 预览、编辑器播放模式和运行时期间对发出的信号做出反应。

1. 在反应类型下方，选择接收信号的 GameObject。由于此 Signal Receiver 旨在播放与 `LeftFoot` 关联的足迹音频源，因此选择 `LeftFoot` 作为反应目标，而不是 `DefaultMale`。

1. 要定义反应，请单击**无功能**并选择**音频源** &gt; **Play()** 以从音频源组件播放脚步声。

 定义反应选择调用哪个方法以及从哪个组件调用。可用的方法取决于添加到接收信号的 GameObject 的组件。

 在此工作流程中，`Play()` 方法不接受参数。如果选择接受参数的方法，则参数将列在选择的组件和函数下方。

1. 最后，确保禁用 **Retroactive** 和 **Emit Once**。默认情况下禁用这些属性。

<a name="add1stright"></a>
## 添加第一个右足迹的标记和信号

在此步骤中，将添加一个标记，设置其属性，并为第一个右侧足迹定义 Signal Asset。这些步骤被简化了，因为它们类似于为第一个左足迹添加[标记和信号](#add1stleft)。

1. 将 Timeline 播放头移动到 `DefaultMale` 角色的右脚第一次接触地板的位置。在此工作流程中，右脚在第 64 帧首先接触地板。

1. 在 `DefaultMale` 动画轨道的轨道头上，单击更多菜单 (⋮) 并选择 **添加 Signal Emitter**。这会将 Timeline 标记添加到动画轨道的 Timeline 播放头位置。

 当添加 Timeline 标记时，它会被自动选择，并且其属性显示在 Inspector 窗口中。如果 Inspector 窗口不显示 Timeline 标记属性，请单击 Timeline 标记将其选中。

1. 在 Inspector 窗口中，确保禁用 **Retroactive** 和 **Emit Once**。默认情况下禁用这些属性。

1. 在 Inspector 窗口中，要从 Timeline 标记中删除警告图标并创建新的 Signal Asset，请从 **Emit Signal** 下拉菜单中选择 **Create Signal**。

 将出现一个对话框，提示用户输入正在创建的信号资产的名称和位置。用户还可以指定标签来识别信号资产。

1. 将 Signal Asset 命名为 `RightFootSignal.Signal`，以区别于左脚的 Signal Asset，并区别于 `RightFoot` GameObject。选择一个位置并单击“**Save**”。

 此工作流程将信号资产保存到 `Assets` 文件夹内名为 `Signals` 的文件夹中。 `Signals` 文件夹是可选的。它用于组织 Assets 文件夹中的资源。

 Save `RightFootSignal.Signal` 时，新行将添加到表的 Signal Receiver 属性中。用户不必添加新的 Signal Receiver 组件，因为当为左脚创建第一个信号时，该组件已添加到 `DefaultMale` GameObject 中。

1. 在 `RightFootSignal` 行的“反应”列中，选择**编辑器和运行时**作为反应类型，并选择 `RightFoot` GameObject 作为反应目标。

1. 单击**无功能**并选择**音频源** &gt; **Play()** 从音频源组件播放脚步声。

 ![](images/insp-first-right-signal.png)
 _Inspector 窗口表示第一个右足迹 Timeline 标记_

<a name="addrem"></a>
## 添加额外足迹的标记和信号

在此步骤中，对于其他足迹，将根据接触地板的脚重复使用每个创建的 Signal Asset。这类似于在前面的步骤中添加标记和信号。

不同之处在于，用于播放任一脚步声的信号资源已经创建。将重用以前的资产，而不是创建新的信号资产。

1. 移动 Timeline 播放头直到角色的下一只脚接触地板。在此工作流程中，这发生在第 100 帧。

2. 在 `DefaultMale` 动画轨道的轨道头上，单击更多 (⋮) 菜单并选择 **从 Signal Asset** 添加 Signal Emitter。将显示对象选取器窗口，提示用户选择 Signal Asset。

3. 由于 `LeftFoot` 接触地板，因此选择 `LeftFootSignal` Signal Asset 并关闭“对象选取器”窗口。

 这会将 Signal Emitter 类型的新 Timeline 标记添加到 `DefaultMale` 动画轨道。新的 Timeline 标记被选中，其属性显示在 Inspector 窗口中。

 ![](images/insp-second-left.png)

 _Inspector 窗口用于第二个左足迹 Timeline 标记，它重用 LeftFootSignal Asset_

4. 对 `DefaultMale` 角色的 `LeftFoot` 或 `RightFoot` 接触地板的每个剩余帧重复这些步骤。

 ![](images/tl-signals-done.png)

 _SignalsTL Timeline 实例，带有每个脚接触的标记_

 例如，在此工作流程中，为前两个脚步添加 Timeline 标记后，`DefaultMale` 角色的任一脚接触地板的位置有四个附加帧：
 * `LeftFoot` 在第 100 帧（上面设置）
 * `RightFoot` 在第 137 帧
 * `LeftFoot` 在第 164 帧
 * `RightFoot` 在第 188 帧

<a name="playadjust"></a>
## 播放并调整每个标记

为 `DefaultMale` 角色的 `LeftFoot` 或 `RightFoot` 接触地板的每次出现添加标记后，单击 [Timeline Playback Controls](tl-play-ctrls.md) 中的“播放”按钮以预览结果。

当每只脚接触地板时，用户可能需要调整每个 Timeline 标记的位置，以确保足迹声音与每个足迹相对应。
