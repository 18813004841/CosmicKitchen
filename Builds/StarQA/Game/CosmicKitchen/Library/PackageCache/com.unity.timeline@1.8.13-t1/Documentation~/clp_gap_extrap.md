# 设置间隙外推

间隙外推是指动画轨道如何估算动画片段之前和之后间隙中的动画数据。

对动画片段之间的间隙中的动画数据进行外推的主要目的，是避免动画异常。根据绑定到动画轨道的 GameObject 不同，这些异常可能是 GameObject 在两个 transforms 之间跳变，或人形角色在不同姿势之间跳变。

每个动画片段都有两个间隙外推属性：**Pre-Extrapolate** 控制动画片段间隙中的动画数据如何近似，**Post-Extrapolate** 控制动画片段之后间隙中的动画数据如何延伸。

默认情况下，Timeline 会将两个外推属性都设置为 **Hold**。这会将动画片段之前的间隙设置为第一帧上的动画，并将动画片段之后的间隙设置为最后一帧上的动画。每个间隙都会在某一帧上 "holds" 动画。动画片段前后的图标表示所选的外推模式。

![图标指示前外推和后外推模式](images/timeline_gap_extrap_icons.png)

_图标指示前外推和后外推模式_

当动画轨道在两个动画片段之间的间隙时，左侧片段的 **Post-Extrapolate** 属性会设置该间隙外推。如果间隙间隙片段的 **Post-Extrapolate** 属性设置为 **None**，则右侧片段的 **Pre-Extrapolate** 属性会设置该间隙外推。动画片段后面的图标表示间隙外推是来自右侧片段的 **Post-Extrapolate** 属性，还是来自右侧片段的**预外推**属性。

![第一条 track（A）：间隙外推来自左侧 clip 的 Post-Extrapolate。第三条 track（B）：间隙外推来自右侧 clip 的 Pre-Extrapolate。](images/timeline_gap_extrap_two_tracks.png)

_第一条轨道（A）：间隙外推来自右侧片段的 Post-Extrapolate。第三条轨道（B）：间隙外推来自右侧片段的 Pre-Extrapolate。_

要更改 Pre-Extrapolate 和 Post-Extrapolate 属性，请选择动画片段，并使用 Inspector 窗口中的动画外推属性。

![使用 Pre-Extrapolate 和 Post-Extrapolate 设置所选动画片段的外推模式](images/timeline_inspector_anim_extrap.png)

_使用 Pre-Extrapolate 和 Post-Extrapolate 设置所选动画片段的外推模式_

当以下任一情况为 true 时，Pre-Extrapolate 属性会被隐藏：

* 动画片段之前的间隙由前一个 clip 的后外推模式设置。
* 动画片段之前没有间隙。

使用 Pre-Extrapolation 属性可将选定动画片段之前间隙的间隙外推设置为以下选项：

* **无**：关闭前外推。在选定的动画片段之前的间隙中，GameObject 使用其来自场景的变换、姿势或状态。例如，如果想在场景中 GameObject 的运动和动画片段之间创建缓入，请选择 **None**。详情请参阅[缓入缓出片段](clp_ease.md)。
* **Hold**（默认）：在选择动画片段之前的间隙中，绑定到动画轨道的 GameObject 使用动画片段分配的值。
* **Loop**：在所选动画片段之前的间隙中，绑定到动画轨道的 GameObject 将整个动画作为向前循环重复：从开始到结束。要偏移循环的开始位置，请使用 **Clip In** 属性。
* **Ping Pong**：在所选动画片段之前的间隙中，绑定到动画轨道的 GameObject 先向前、再向后重复整个动画。使用 **Clip In** 属性偏移循环的开始位置。更改 **Clip In** 属性会影响向前循环时循环的开始，以及向后循环时循环的结束。
* **Continue**：在选定动画片段之前的间隙中，绑定到动画轨道的 GameObject 会根据 Source Asset 的设置保持或循环动画。例如，如果选定动画片段使用运动文件“Recorded(2)”作为其 Source Asset，且“Recorded(2)”设置为 **Loop**，选择 **Continue** 会根据“Recorded(2)”的 Loop Time 设置循环动画。

使用 Post-Extrapolate 属性可将选定动画片段之后间隙的间隙外推设置为以下选项之一：

* **无**：关闭后外推。在所选动画片段之后的间隙中，GameObject 使用其来自场景的变换、姿势或状态。例如，如果想在动画片段和场景中 GameObject 的运动之间创建缓出，选择 **None** 很有用。详情请参阅[缓入和缓出片段](clp_ease.md)。
* **Hold**（默认）：在选择动画片段之后的间隙中，绑定到动画轨道的 GameObject 使用动画片段结尾分配的值。
* **Loop**：在所选动画片段之后的间隙中，绑定到动画轨道的 GameObject 将整个动画作为向前循环重复：从开始到结束。要偏移循环的开始位置，请使用 **Clip In** 属性。
* **Ping Pong**：在所选动画片段之后的间隙中，绑定到动画轨道的 GameObject 先向前、再向后重复整个动画。使用 **Clip In** 属性偏移循环的开始位置。更改 **Clip In** 属性会影响向前循环时循环的开始，以及向后循环时循环的结束。
* **Continue**：在选定动画片段之后的间隙中，绑定到动画轨道的 GameObject 会根据 Source Asset 的设置保持或循环动画。例如，如果选定动画片段使用运动文件“Recorded(2)”作为其 Source Asset，且“Recorded(2)”设置为 **Loop**，选择 **Continue** 会根据“Recorded(2)”的 Loop Time 设置循环动画。
