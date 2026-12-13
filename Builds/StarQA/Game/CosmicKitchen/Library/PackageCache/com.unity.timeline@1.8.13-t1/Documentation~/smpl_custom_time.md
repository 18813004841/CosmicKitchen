# Time Dilation Track 示例

这种类型的 track 可用于在 clip 持续期间调整 Unity 的全局 `Time.timeScale`。最常见的用途是创建子弹时间（bullet-time）风格效果。此示例演示了以下内容：

* 创建自定义 TrackMixer PlayableBehaviour，用于执行 clip 值的自定义混合处理。
* 在 PlayableBehaviour 中设置和还原 Unity 全局值。
* 如何支持自定义 clips 上的混合和外推。
* 提供自定义 clip 数据，可使用 PlayableBehaviour 模板通过内联 Curve Editor 制作动画。

## 用法

使用 Add Track 菜单在 timeline 中创建 TimeDilationTrack，该菜单位于 Timeline.Samples 子菜单下。向 track 添加 clips，并使用 inspector 为 clip 设置缩放值，或使用内联 Curve Editor 为缩放值制作动画。clips 也可以重叠，以在 clips 之间创建过渡。
