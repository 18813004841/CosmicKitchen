# 激活轨道属性

使用 Inspector 窗口可以更改激活轨道的名称，并设置其绑定的 GameObject 在 Timeline Asset 播放结束时的状态。

![在 Timeline 窗口中选择激活轨道时的 Inspector 窗口](images/timeline_inspector_activation_track.png)

_在 Timeline 窗口中选择激活轨道时的 Inspector 窗口_

|**属性**||**描述**|
|:---|:---|:---|
|**Display Name**||Timeline 窗口和 Playable Director 组件中显示的激活轨道名称。Display Name 适用于 Timeline Asset 及其所有 Timeline 实例。|
|**Post-playback state**||设置 Timeline Asset 停止播放时绑定 GameObject 的激活状态。Post-playback state 适用于 Timeline Asset 及其所有 Timeline 实例。|
||Active|Timeline Asset 播放完成时激活绑定的 GameObject。|
||Inactive|Timeline Asset 播放完成时停用绑定的 GameObject。|
||Revert|将绑定的 GameObject 还原为 Timeline Asset 开始播放之前的激活状态。<br /><br />例如，如果 Timeline Asset 播放完成时 GameObject 设置为停用状态，而 Timeline Asset 开始播放之前 GameObject 处于激活状态，则 GameObject 会还原为激活状态。|
||Leave As Is|将绑定 GameObject 的激活状态设置为 Timeline Asset 播放完成时的状态。<br /><br />例如，如果 Timeline Asset 播放完成时 GameObject 设置为停用状态，则 GameObject 保持停用状态。|
