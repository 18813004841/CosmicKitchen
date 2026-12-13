# Timeline Asset 属性

使用 Inspector 窗口设置所选 Timeline Asset 的帧率、持续时间模式和固定长度。从 Project 窗口中选择 Timeline Asset 以查看其属性。

![](images/insp-tl-asset.png)

_Inspector 窗口当在 Project 窗口_ 中选择 Timeline Asset 时

|**属性**||**描述**|
|:---|:---|:---|
|**帧率**||设置 Timeline Asset 及其 Timeline 实例的参考帧率。更改帧率以将片段对齐到精确的帧。请注意，帧率只是视觉上的，对播放速度、关键帧、轨道或片段没有影响。<br/><br/>要设置帧率，请从下拉菜单中选择标准帧率，或在相邻字段中输入非标准帧率。Timeline 支持从 1e-6 到 1000 的帧率。<br/><br/>对于与 Timeline Asset 关联的 Timeline 实例，可以在 [Timeline Options](tl-options.md).| 中设置帧率。
|**持续时间模式**||选择 Timeline Asset 的持续时间是延伸到最后一个片段的末尾还是在特定时间或帧结束。|
||基于片段|根据最后一个片段的结尾设置 Timeline Asset 的长度。
||固定长度|将 Timeline Asset 的长度设置为特定的秒数或帧数。|
|**持续时间**||当持续时间模式设置为基于片段时，显示 Timeline Asset 的长度（以秒和帧为单位）。<br/><br/>当持续时间模式设置为固定长度时，将 Timeline Asset 的长度设置为特定的秒数或帧数。|
|**场景预览**||能够预览 Timeline 实例对场景的影响。建议始终启用场景预览。<br/><br/>禁用场景预览以将 Timeline 实例的更改应用到场景。由于禁用场景预览可能具有破坏性，因此 Inspector 窗口中会出现警告，并且 [Timeline Preview 切换](tl-preview.md) 上会出现警告图标。|
