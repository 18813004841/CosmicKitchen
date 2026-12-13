# 匹配片段偏移

每个动画片段都包含关键帧动画或运动，用于为绑定到动画轨道的 GameObject 或角色设置动画。

将动画片段添加到动画轨道时，其动画或运动不会自动从上一个片段结束的位置开始。默认情况下，每个动画片段都会从 Timeline 实例开始处 GameObject 或角色的位置和旋转开始。

例如，三个动画片段创建了一个动画序列，其中角色先行走（`Walk`），然后转身并停止（`TurnLeft`），最后从行走过渡到慢跑（`Wk-Jog`）。

![](images/tl-match-clips-before.png)

_由三个动画片段组成的动画序列：`Walk`、`TurnLeft`、`Wk-Jog`。_

首次添加时，每个动画片段都从 Timeline 实例开始处角色的位置和旋转开始。下图显示每个动画片段的结束位置。

![](images/scene-prematch-clips.png)

**(A)**Timeline 实例的开始处。</br>**(B)**`Walk` 动画片段的结束处。</br>**(C)**`TurnLeft` 动画片段的结束处。</br>**(D)**`Wk-Jog` 动画片段的结束处。</br>

若要使动画序列无缝衔接，每个动画片段的开始位置和旋转必须与上一个动画片段的结束位置和旋转匹配。

这些位置和旋转偏移称为 **Clip Transform Offsets**，可以[在 Inspector 窗口中手动设置](insp-clip-anim.md)，也可以自动设置。以下部分介绍如何通过匹配两个或多个动画片段来自动设置片段偏移。

## 匹配两个片段

若要匹配两个片段之间的片段偏移，请单击要匹配的动画片段的鼠标右键。从上下文菜单中选择 **Match Offsets to Previous Clip** 或 **Match Offsets to Next Clip**。

![](images/spec-tl-match-next.png)

_将动画片段与下一个片段匹配_

例如，单击名为 `TurnLeft` 的中间动画片段的鼠标右键，然后选择 **Match Offsets To Next Clip**，以将其偏移与下一个片段匹配。这会选择该片段，然后将中间片段的结尾与下一个片段的开头匹配。

上下文菜单只显示适用于所选动画片段的匹配选项。例如，如果选择了第一个片段 `Walk`，则只有 **Match Offsets to Next Clip** 菜单项可用。

## 匹配多个片段

若要匹配多个片段的片段偏移，请选择要匹配的相邻动画片段，并单击其中一个所选片段的鼠标右键。从上下文菜单中选择 **Match Offsets to Previous Clip** 或 **Match Offsets to Next Clip**。

![](images/spec-tl-match-many.png)

_将多个片段与前面的片段匹配_

例如，选择 `TurnLeft` 和 `Wk-Jog` 片段。单击其中一个所选片段的鼠标右键，并选择 **Match Offsets to Previous Clip**。这会将 `TurnLeft` 片段与前一个 `Walk` 片段匹配，并将 `Wk-Jog` 片段与前一个 `RunLeft` 片段匹配。
