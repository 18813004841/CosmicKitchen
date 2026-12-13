# Video Track 示例

Video Track 示例提供一条可在 Timeline 中播放 video clips 的 track。它演示如何执行以下操作：

* 在自定义 clips 中使用内置混合、速度和 clip-in 功能。
* 使用 `ClipEditor` 自定义 clip 绘制。
* 使用混合器 PlayableBehaviour 执行前瞻操作。
* 使用 `PlayableBehaviour` 管理 `UnityEngine.Object` 生命周期（`VideoPlayer`）。
* 使用 ExposedReferences 从 `PlayableAsset` 引用场景中的组件。

## 用法

将导入的视频从 Project 窗口拖放到 timeline 上。系统会创建 video track 和 clip。video clip 有多个 playback 选项，包括指定用于渲染 video 的 camera，以及用于重定向音频的 Audio Source。

如果未指定 camera，则会使用场景中的 main camera。如果未指定 Audio Source，音频会直接播放（即没有 3D 音频）。

## 已知问题

* video track 支持 video 的 ease-in 和 ease-out，但 videos 之间的混合不会产生预期结果。
* 编辑包含 video clips 的 timeline 可能导致 clip 闪烁或发生意外变化。
* Looping 包含 video clips 的 timeline 可能导致 video 不同步。
