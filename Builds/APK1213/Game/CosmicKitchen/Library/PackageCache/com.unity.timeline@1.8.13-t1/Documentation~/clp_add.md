# 添加片段

Timeline 窗口支持使用不同方式向 tracks 添加 clips，具体取决于 track 类型、点击位置，以及当前是否已选中某个 clip 或 track。

添加 clip 的最快方式是在 track 内的空白区域单击鼠标右键，然后从上下文菜单中选择相应的 Add 选项。根据 track 的不同，可用于添加 clip 的选项也会变化。

![用于添加激活片段的上下文菜单](images/timeline_clips_view_adding.png)

_用于添加激活夹的上下文菜单。_

还可以通过其他方式添加 clips：

* 从轨道头的轨道菜单中选择一个片段选项，在 Timeline 播放头所在位置添加片段。
* 将动画源资源从 Project 窗口拖到 Timeline 窗口中的空白区域，以自动创建动画轨道并添加动画片段。
* 将动画源资源从 Project 窗口拖到 Timeline 窗口中的现有轨道，以向相同添加轨道动画片段。
* 将音频源资源从 Project 窗口拖到 Timeline 窗口中的空白区域，以自动创建音频轨道并添加音频片段。
* 拖动带有 PlayableDirector 组件的 GameObject，以创建呼叫的 Timeline 实例。这会自动创建控制轨道，并为呼叫的 Timeline 实例添加控制片段。
* 将 Prefab 从 Project 窗口拖到 Timeline 窗口中的空白区域，向 Timeline 实例添加 Prefab 实例。这会自动创建控制轨道，并为 Prefab 实例添加控制片段。
* 拖动带有粒子组件的 GameObject，以向 Timeline 实例添加效果。这会自动创建控制轨道，并根据粒子效果的持续时间添加控制片段。

添加片段时，[选定的片段编辑模式](clp_about.md)会决定增加片段如何与周围片段交互。例如，如果在混合模式下添加动画片段或音频片段，并且增加片段与同一轨道上的某个片段相交，Timeline 会[创建混合](clp_blend.md)。
