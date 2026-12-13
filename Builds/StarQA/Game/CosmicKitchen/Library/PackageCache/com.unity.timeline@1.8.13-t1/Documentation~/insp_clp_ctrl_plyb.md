# 控制片段 Playable Asset 属性

使用 Inspector 窗口可以更改控制片段的 Playable Asset 属性。要查看控制片段的 Playable Asset 属性，请在 Timeline 窗口中选择控制片段，并在 Inspector 窗口中展开 **Control Playable Asset**。

![Inspector 窗口显示所选控制片段的 **Control Playable Asset** 属性](images/timeline_inspector_control_clip_playable.png)

_Inspector 窗口显示所选控制片段的 **Control Playable Asset** 属性_

## Source GameObject

使用 **Source Game Object** 可以选择带有 Particle System、嵌套 Timeline 实例或 ITimeControl Script 的 GameObject，供所选控制片段使用。更改 **Source Game Object** 会更改控制片段控制的对象。

## Prefab

使用 **Prefab** 可以选择在 Timeline 实例于 Play Mode 中播放时要实例化的 Prefab。选择 Prefab 后，**Source Game Object** 属性的标签会更改为 **Parent Object**。

在 Play Mode 中，Prefab 会实例化为 **Parent Object** 的子对象。虽然 Prefab 会在 Timeline 实例开始时实例化，但 Prefab 只会在控制片段期间激活。当控制片段结束时，Prefab 实例会被停用。

## Control Activation

启用 **Control Activation**，可在控制片段播放时激活 **Source Game Object**。禁用此属性，可在整个 Timeline 实例期间激活 **Source Game Object**。

**Control Activation** 属性只影响控制嵌套 Timeline 实例或 Particle System 的控制片段。

## Post Playback

启用 **Control Activation** 时，使用 **Post Playback** 属性可以设置主 Timeline 停止播放后，嵌套 Timeline 实例的激活状态。**Post Playback** 属性只影响嵌套 Timeline 实例。

|**Post-Playback State**|**描述**|
|:---|:---|
|**Active**|在嵌套 Timeline 实例播放完成后激活 Source Game Object。|
|**Inactive**|在嵌套 Timeline 实例播放完成后停用 Source Game Object。|
|**Revert**|将 Source Game Object 还原为嵌套 Timeline 实例开始播放之前的激活状态。|


## 高级属性

根据控制片段控制的是 Playable Director、Particle System 还是 ITimeControl Script，使用高级属性可以选择额外功能。高级属性不适用于所有控制片段。

|**属性**|**描述**|
|:---|:---|
|**Control Playable Directors**|如果 Source Game Object 附加了 Playable Director，并且希望控制片段控制与该 Playable Director 关联的嵌套 Timeline 实例，请启用此属性。|
|**Control Particle Systems**|当控制片段包含 Particle System 时启用此属性。设置 Random Seed 属性的值可以创建独特且可重复的效果。|
|**Control ITimeControl**|启用此属性可以控制 Source GameObject 上的 ITimeControl scripts。要使用此功能，Source Game Object 必须具有实现 ITimeControl 接口的脚本。|
|**Control Children**|如果 Source Game Object 有一个子 GameObject，且该子 GameObject 带有 Playable Director、Particle System 或 ITimeControl Script，并且希望控制片段控制此子组件，请启用此属性。<br /><br />例如，如果 Source Game Object 是一个作为父对象包含另一个带 Particle System 的 GameObject 的 GameObject，启用此属性可让控制片段控制子 GameObject 上的 Particle system。|
