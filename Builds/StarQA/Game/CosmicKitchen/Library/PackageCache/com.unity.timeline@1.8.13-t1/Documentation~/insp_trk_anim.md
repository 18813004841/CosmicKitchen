# 动画轨道属性

使用 Inspector 窗口可以更改动画轨道的名称、设置如何应用 track 偏移、应用 Avatar Mask，并设置当[匹配 clip 偏移](clp_match.md) 时默认修改哪些 transforms。

![在 Timeline 窗口中选择动画轨道时的 Inspector 窗口](images/timeline_inspector_animation_track.png)

_在 Timeline 窗口中选择动画轨道时的 Inspector 窗口_

|**属性**||**描述**|
|:---|:---|:---|
|**Display Name**||Timeline 窗口和 Playable Director 组件中显示的动画轨道名称。Display Name 适用于 Timeline Asset 及其所有 Timeline 实例。|
|**Track Offsets**||向所选动画轨道上每个动画片段的开始应用位置和旋转偏移。位置和旋转偏移从特定位置和旋转开始，或从相对于状态机或另一个 Timeline 实例的位置和旋转开始。|
||Apply Transform Offsets|使每个动画片段中的动画从特定位置和旋转偏移开始。使用 Move 和 Rotate 工具，以及 Position 和 Rotation 字段，设置起始位置和旋转。|
||Apply Scene Offsets|使被制作动画的 GameObject 从场景中的当前位置和旋转开始。使用此模式可以构建在状态机与 Timeline 实例之间，或在另一个 Timeline 实例与当前 Timeline 实例之间过渡的 Timeline 实例。|
||Auto (deprecated)|如果加载的是 2018.3 之前构建的场景或项目，Track Offsets 会自动设置为 Auto (deprecated)。这是用于向后兼容的特殊模式。<br /><br />打开旧项目后，请选择另一个 Track Offsets mode，因为 Auto (deprecated) 偏移会禁用关键帧动画录制。|
||Move tool|启用 Move tool 可在 Scene 视图中显示 Move Gizmo。使用 Move Gizmo 可以可视化定位 transform 偏移。定位 Move Gizmo 会更改 Position 属性。<br /><br />Move tool 只在 Track Offsets 设置为 Apply Transform Offsets 时出现。|
||Rotate tool|启用 Rotate tool 可在 Scene 视图中显示 Rotate Gizmo。使用 Rotate Gizmo 可以可视化旋转 track 偏移。旋转 Rotate Gizmo 会更改 Rotation 属性。<br /><br />Rotate tool 只在 Track Offsets 设置为 Apply Transform Offsets 时出现。|
||Position|设置 X、Y 和 Z 坐标中的 track 位置偏移。Position 字段只在 Track Offsets 设置为 Apply Transform Offsets 时出现。|
||Rotation|设置 X、Y 和 Z 坐标中的 track 旋转偏移。Rotation 字段在 Track Offsets 设置为 Apply Transform Offsets 时出现。|
|**Apply Avatar Mask**||启用 Avatar Mask。启用后，Timeline 会基于所选 Avatar Mask 应用该 track 上所有动画片段的动画。|
||Avatar Mask|选择应用到动画轨道上所有动画片段的 Avatar Mask。<br />Avatar Mask 定义所选动画轨道上的动画片段会为哪些人形身体部位制作动画。被遮罩的 body parts 会由 Timeline Asset 中的其他动画轨道 s 制作动画。<br /><br />例如，可以使用 Avatar Mask 将动画轨道上的下半身动画与 [Override 动画轨道](wf_mask.md) 上的上半身动画组合起来。|
|**Default Offset Match Fields**||展开后显示一系列复选框，用于选择在动画片段之间[匹配 clip 偏移](clp_match.md) 时匹配哪些 transforms。<br /><br />Default Offset Match Fields 为同一 track 上的所有动画片段设置默认匹配选项。使用 [Animation Playable Asset 属性](insp_clp_anim_plyb.md) 可以覆盖每个动画片段的这些默认值。|
