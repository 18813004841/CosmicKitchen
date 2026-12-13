# 激活轨道属性

使用 Inspector 窗口更改激活轨道的名称，并在 Timeline Asset 播放完毕时设置其绑定的 GameObject 的状态。

![](images/insp-trk-act.png)

_Inspector 窗口在 Timeline 窗口_ 中选择激活轨道时

|**属性**||**描述**|
|:---|:---|:---|
|**显示名称**||Timeline 窗口和 Playable Director 组件中显示的激活轨道的名称。显示名称适用于 Timeline Asset 及其所有 Timeline 实例。默认设置为 ` 激活轨道 `。|
|**播放后状态**||设置 Timeline Asset 停止播放时绑定的 GameObject 的激活状态。播放后状态适用于 Timeline Asset 及其所有 Timeline 实例。
||Active|当 Timeline Asset 播放完毕时激活绑定的 GameObject。
||Inactive|当 Timeline Asset 播放完毕时，停用绑定的 GameObject。
||恢复|在 Timeline Asset 开始播放之前将绑定的 GameObject 恢复到其激活状态。<br/><br/> 例如，如果 Timeline Asset 完成播放且 GameObject 设置为非活动状态，并且 GameObject 在 Timeline Asset 开始播放之前处于活动状态，则 GameObject 恢复为活动状态。
||保持原样|将绑定的 GameObject 的激活状态设置为 Timeline Asset 完成播放时的状态。<br/><br/> 例如，如果 Timeline Asset 完成播放而 GameObject 设置为非活动，则 GameObject 保持非活动状态。
