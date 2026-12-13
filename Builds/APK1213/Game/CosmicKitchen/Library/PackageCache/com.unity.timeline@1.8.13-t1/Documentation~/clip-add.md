# 添加片段

Timeline 窗口支持通过不同方式向轨道添加片段，具体取决于轨道类型、单击位置、拖动位置，以及是否已选择片段或轨道。

添加片段最快的方法是在轨道内的空白区域单击鼠标右键，然后从上下文菜单中选择相应的 Add 选项。根据轨道类型不同，可用于添加片段的选项也会变化。

![](images/tl-context-adding-act-clip.png)

_用于添加激活片段的上下文菜单。_

还可以通过其他方式添加片段：

* 从轨道头中的 More (⋮) 菜单选择片段选项，在 Timeline 播放头所在位置添加片段。
* 将动画源资源从 Project 窗口拖到 Timeline 窗口中的空白区域，以自动创建动画轨道并添加动画片段。
* 将动画源资源从 Project 窗口拖到 Timeline 窗口中的现有轨道，以向同一轨道添加动画片段。
* 将音频源资源从 Project 窗口拖到 Timeline 窗口中的空白区域，以自动创建音频轨道并添加音频片段。
* 拖动带有 `PlayableDirector` 组件的 GameObject，以创建 Sub-Timeline 实例。这会自动创建控制轨道，并为 Sub-Timeline 实例添加控制片段。
* 将 Prefab 从 Project 窗口拖到 Timeline 窗口中的空白区域，以向 Timeline 实例添加 Prefab 实例。这会自动创建控制轨道，并为 Prefab 实例添加控制片段。
* 拖动带有 Particle 组件的 GameObject，以向 Timeline 实例添加粒子效果。这会自动创建控制轨道，并为粒子效果的持续时间添加控制片段。

添加片段时，[所选编辑模式](clip-overview.md)决定添加的片段如何与周围和相交的片段交互。例如，如果在 Timeline 播放头所在位置添加动画片段，则添加的片段可能与同一轨道上的片段混合、波纹移动或替换这些片段。
