# 设置间隙外推

间隙外推是指动画轨道如何近似处理动画片段之前和之后间隙中的动画数据。

在动画片段之间的间隙中外推动画数据，主要目的是避免动画异常。根据绑定到动画轨道的 GameObject 不同，这些异常可能表现为 GameObject 在两个变换之间跳变，或人形角色在不同姿势之间跳变。

每个动画片段都有两个间隙外推属性：

* **Pre-Extrapolate**，控制如何近似处理动画片段之前间隙中的动画数据。
* **Post-Extrapolate**，控制动画片段之后间隙中的动画数据如何延伸。

默认情况下，Timeline 会将两个外推属性都设置为 **Hold**。这会将动画片段之前的间隙设置为第一帧上的动画，将动画片段之后的间隙设置为最后一帧上的动画。每个间隙都会保持特定帧上的动画。动画片段前后的图标会指示所选外推模式。

![](images/tl-extrap-pre-post-hold.png)

_图标指示前外推和后外推模式_

当动画轨道包含两个动画片段之间的间隙时，默认由左侧片段的 **Post-Extrapolate** 属性设置间隙外推。如果间隙左侧片段的 **Post-Extrapolate** 属性设置为 **None**，则由右侧片段的 **Pre-Extrapolate** 属性设置间隙外推。动画片段前后的图标会指示某个间隙的外推来自左侧片段的 **Post-Extrapolate** 属性，还是来自右侧片段的 **Pre-Extrapolate** 属性。

![](images/tl-extrap-two-tracks.png)

**(A)** 间隙外推来自左侧片段的 Post-Extrapolate 属性。<br/>**(B)** 间隙外推来自右侧片段的 Pre-Extrapolate 属性。

若要更改 Pre-Extrapolate 和 Post-Extrapolate 属性，请选择动画片段，并使用 Inspector 窗口中的 Animation Extrapolation 属性。

![](images/insp-pre-post-extrap.png)

_使用 Pre-Extrapolate 和 Post-Extrapolate 为所选动画片段设置外推模式_

当以下任一条件为真时，Pre-Extrapolate 属性会隐藏：

* 动画片段之前的间隙由上一个片段的 Post-Extrapolation 模式设置。
* 动画片段之前没有间隙。

使用 Pre-Extrapolate 属性可以设置所选动画片段之前间隙的间隙外推。下表描述每种前外推模式。

|**图标/名称**|**描述**|
|:---|:---|
|**None**<br/>（无图标）|关闭前外推。在所选动画片段之前的间隙中，GameObject 使用 Scene 中的变换、姿势或状态。例如，如果要在 Scene 中 GameObject 的运动与动画片段之间创建缓入，请选择 **None**。请参阅[对片段应用缓入和缓出](clip-ease.md)。|
|![](images/icon-gap-hold.png)<br/>**Hold**<br/>（默认）|在所选动画片段之前的间隙中，绑定到动画轨道的 GameObject 使用动画片段开始处指定的值。|
|![](images/icon-gap-loop.png)<br/>**Loop**|关闭前外推。在所选动画片段之前的间隙中，GameObject 使用 Scene 中的变换、姿势或状态。例如，如果要在 Scene 中 GameObject 的运动与动画片段之间创建缓入，请选择 **None**。有关详细信息，请参阅[对片段应用缓入和缓出](clip-ease.md)。|
|![](images/icon-gap-pingpong.png)<br/>**Ping Pong**|在所选动画片段之前的间隙中，绑定到动画轨道的 GameObject 会先正向重复整个动画，然后反向重复整个动画。使用 **Clip In** 属性可以偏移循环起点。更改 **Clip In** 属性会影响正向循环时的循环起点，以及反向循环时的循环终点。|
|![](images/icon-gap-continue.png)<br/>**Continue**|在所选动画片段之前的间隙中，绑定到动画轨道的 GameObject 会根据其源资源设置保持或循环动画。例如，如果所选动画片段使用运动文件 `Recorded(2)` 作为源资源，并且 `Recorded(2)` 设置为 **Loop**，则选择 **Continue** 会根据 `Recorded(2)` 的 Loop Time 设置循环动画。|

使用 Post-Extrapolate 属性可以设置所选动画片段之后间隙的间隙外推。下表描述每种后外推模式。

|**图标/名称**|**描述**|
|:---|:---|
|**None**<br/>（无图标）|关闭后外推。在所选动画片段之后的间隙中，GameObject 使用 Scene 中的变换、姿势或状态。例如，如果要在动画片段与 Scene 中 GameObject 的运动之间创建缓出，选择 **None** 会很有用。有关详细信息，请参阅[对片段应用缓入和缓出](clip-ease.md)。|
|![](images/icon-gap-hold.png)<br/>**Hold**<br/>（默认）|在所选动画片段之后的间隙中，绑定到动画轨道的 GameObject 使用动画片段结束处指定的值。|
|![](images/icon-gap-loop.png)<br/>**Loop**|在所选动画片段之后的间隙中，绑定到动画轨道的 GameObject 会以正向循环方式重复整个动画：从开始到结束。若要偏移循环起点，请使用 **Clip In** 属性。|
|![](images/icon-gap-pingpong.png)<br/>**Ping Pong**|在所选动画片段之后的间隙中，绑定到动画轨道的 GameObject 会先正向重复整个动画，然后反向重复整个动画。使用 **Clip In** 属性可以偏移循环起点。更改 **Clip In** 属性会影响正向循环时的循环起点，以及反向循环时的循环终点。|
|![](images/icon-gap-continue.png)<br/>**Continue**|在所选动画片段之后的间隙中，绑定到动画轨道的 GameObject 会根据其源资源设置保持或循环动画。例如，如果所选动画片段使用运动文件 `Recorded(2)` 作为源资源，并且 `Recorded(2)` 设置为 **Loop**，则选择 **Continue** 会根据 `Recorded(2)` 的 Loop Time 设置循环动画。|
