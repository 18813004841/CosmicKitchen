# 动画片段 Playable Asset 属性

使用 Inspector 窗口可以更改动画片段的 Playable Asset 属性。这些属性包括手动应用位置和旋转 clip 偏移的控件，以及覆盖默认 clip matching 的选项。

要查看动画片段的 Playable Asset 属性，请在 Timeline 窗口中选择动画片段，并在 Inspector 窗口中展开 **Animation Playable Asset**。

![Inspector 窗口显示所选动画片段的 **Animation Playable Asset** 属性](images/timeline_inspector_animation_clip_playable.png)

_Inspector 窗口显示所选动画片段的 **Animation Playable Asset** 属性_

## Animation Clip

使用 **Animation Clip** 可以更改动画轨道上该 clip 使用的 Source Asset。Source Asset 可以是[录制的 Infinite clip](wf_rec_anim.md)，也可以是[外部运动 clip](wf_char_anim.md)。

## Clip Transform Offsets

使用 **Clip Transform Offsets** 区域可以向所选动画片段手动应用位置和旋转偏移。Clip Transform Offsets 下方的工具和属性提供两种基于所选 source 手动应用偏移的方法：

|**属性:**|**描述:**|
|:---|:---|
|**Move tool**|在 Scene 视图中显示 Move Gizmo。使用 Move Gizmo 可以手动定位所选动画片段的 clip 偏移。使用 Move Gizmo 会更改 Position 坐标。|
|**Rotate tool**|在 Scene 视图中显示 Rotate Gizmo。使用 Rotate Gizmo 可以手动旋转所选动画片段的 clip 偏移。使用 Rotate Gizmo 会更改 Rotation 坐标。|
|**Position**|以 X、Y 和 Z 坐标手动设置 clip 偏移。默认情况下，Position 坐标设置为零，并且相对于 [track 偏移](insp_trk_anim.md)。|
|**Rotation**|围绕 X、Y 和 Z 轴手动设置 clip 旋转偏移。默认情况下，Rotation 轴设置为零，并且相对于 [track 偏移](insp_trk_anim.md)。|

也可以基于前一个动画片段的结尾或下一个动画片段的开头[自动匹配 clip 偏移](clp_match.md)。匹配哪些 transforms 取决于 **Offset Match Fields**。

## Offsets Match Fields

使用 **Offsets Match Fields** 可以选择在[匹配 clip 偏移](clp_match.md) 时匹配哪些 transforms。默认情况下，**Use Defaults** 已启用，并使用为 [动画轨道](insp_trk_anim.md) 设置的默认匹配选项。

禁用 **Use Defaults** 可以覆盖 track 匹配选项，并选择在对所选动画片段执行 Match Offsets to Previous Clip 或 Match Offsets to Next Clip 时匹配哪些 transformations。禁用 **Offsets Match Fields** 后，会出现一系列额外复选框。使用这些额外复选框，可以按 coordinate 启用或禁用位置和旋转的匹配。

## Remove Start Offset

启用 **Remove Start Offset** 会使动画片段从零位置和零旋转开始。动画片段中其余位置和旋转关键帧会从零值延续。启用 **Remove Start Offset** 会让动画片段更容易与前一个动画片段匹配。

禁用 **Remove Start Offset** 会保留起始位置和旋转。动画片段会从其原始位置和旋转开始。

## Foot IK

如果动画片段正在为人形角色制作动画，并且想使用 inverse kinematics 进行 foot solving，请启用 **Foot IK**。Inverse kinematics 会尝试通过从 foot 到人形角色的髋部求解并影响 foot placement，来修复脚步滑移。

如果动画片段正在为非人形对象制作动画，例如移动平台或具有非人类骨骼结构的四足角色，请禁用 Foot IK。
