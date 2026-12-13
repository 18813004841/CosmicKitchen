# Timeline Preview 切换

Timeline **预览**开关可启用或禁用预览所选 Timeline 实例对场景的影响。默认情况下，Timeline **预览**处于打开状态。

当**预览**关闭时，会发生以下情况：
* 使用 Timeline Playback Controls 时，Timeline 预览被禁用。要预览场景，必须使用播放模式。
* 所有可录制轨道的录制均被禁用。
* 播放范围在 Timeline Playback Controls 和 Timeline 窗口中被禁用。
* 当在 TimelineWindow 类中的不同 `TimelineAsset` 对象之间切换时，不会在 `PlayableDirector` 上调用 `Stop()` 方法。

当在 [Timeline Asset Properties](insp-tl-asset.md) 中禁用**场景预览**选项时，预览切换不可用并显示警告图标。

![](images/tl-preview-off.png)

_预览不可用 (A)，因为场景预览已禁用_

当禁用“场景预览”选项时，如果其 Timeline 实例转换或修改 GameObject，这些更改将保存到场景中，这可能会导致场景数据发生意外更改。仅当手动编写了保存、恢复和保护场景数据的场景数据管理系统时，才应禁用“场景预览”选项。

启用“场景预览”选项可以预览 Timeline 实例对场景的影响。启用场景预览后，Timeline 窗口还会自动管理和保护场景及其场景数据。建议始终启用“场景预览”选项。
