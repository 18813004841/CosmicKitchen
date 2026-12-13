# 音频轨道属性

使用 Inspector 窗口更改音频轨道的名称，并设置其音量、立体声声像和空间混合。用户还可以在 Curves 视图中对音频轨道属性 ](curves-overview.md#curvesviewaudiotrack) 进行动画处理。

![](images/insp-trk-audio.png)

_Inspector 窗口在 Timeline 窗口_ 中选择动画轨道时

|**属性**|**描述**|
|:---|:---|
|**显示名称**|显示在 Timeline 窗口和 Playable Director 组件中的音频轨道名称。显示名称适用于 Timeline Asset 及其所有 Timeline 实例。默认情况下，显示名称设置为 ` 音频轨道 `。
|**音量**|音频轨道的音量。该值为 0 到 1 之间的数字（默认）。当更改其默认值时，音频轨道上每个音频片段的音量将根据此音量值、[音频片段音量](insp-clip-audio.md) 以及绑定到音频轨道的 [音频源](https://docs.unity3d.com/Manual/class-AudioSource.html) 的音量] 进行计算。
|**立体声声相**|音频轨道的声相值。此属性仅对单声道或立体声音频片段有效。平移值是 -1 到 1 之间的数字，其中向左完全平移为 -1，向右完全平移为 1。默认情况下，平移设置为 0（居中）。对于单声道音频片段，默认值是向左完全平移或向右完全平移。<br/><br/>更改默认值后，将根据此平移值和绑定到音频轨道的 [音频源](https://docs.unity3d.com/Manual/class-AudioSource.html) 的平移来计算最终平移。
|**空间混合**|设置 3D 引擎对音频轨道的影响程度。 Spatial Blend 值是 0 到 1 之间的数字，其中 0 表示音频轨道完全 2D：音频使用其原始音频通道映射，并且不受 3D 引擎的影响。设置为完全 3D 时，所有音频通道都会混合为单声道，并根据距离和方向进行衰减。<br/><br/>默认情况下，空间混合设置为 0（完全 2D）。当更改其默认值时，音频轨道及其片段的空间混合将根据此属性以及绑定到音频轨道的 [Audio Source](https://docs.unity3d.com/Manual/class-AudioSource.html) 的空间混合进行计算。
