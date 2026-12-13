# Text Track 示例

_此 track 需要在项目中安装 TextMeshPro package。_

这种类型的 track 可用于使用 TextMeshPro Text 组件在屏幕上显示不同消息。它非常适合字幕等用途。它演示了以下内容：

* 在自定义 track 中注册自定义可预览属性。
* 使用混合器 PlayableBehaviour 执行 clips 的自定义混合处理。
* 提供自定义 clip 数据，可使用 PlayableBehaviour 模板通过内联 Curve Editor 制作动画。
* 使用 ClipEditor 响应 clip 中的变化。

## 用法

要使用此自定义 track，请将 TextMeshPro Text 组件拖到 Timeline 的 Hierarchy 视图中。系统会创建 TextTrack，并使用 track 上下文菜单创建 clips。选择 clip 后，可以在 inspector 中修改 Message、FontSize 和 Color 等 clip 属性。clips 可以重叠以创建过渡。
