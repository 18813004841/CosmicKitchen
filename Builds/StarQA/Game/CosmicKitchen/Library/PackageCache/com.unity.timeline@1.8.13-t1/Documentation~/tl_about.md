# Timeline 概述

使用 **Timeline 窗口**，可以通过可视化排列与场景中的 GameObject 链接的 tracks 和 clips，创建过场动画、影片和游戏序列。

![Timeline 窗口中的影片序列。](images/timeline_cinematic_example.png)

_Timeline 窗口中的影片序列。_

对于每个过场动画、影片或游戏序列，Timeline 窗口会保存以下内容：

* **Timeline Asset**：存储 tracks、clips 和录制的动画，但不包含指向被制作动画的特定 GameObject 的链接。Timeline Asset 会保存到项目。
* **Timeline 实例**：存储指向被 Timeline Asset 制作动画或影响的特定 GameObject 的链接。这些链接称为 **bindings**，会保存到场景。

## Timeline Asset

Timeline 窗口会将 track 和 clip 定义保存为 **Timeline Asset**。如果在创建影片、过场动画或游戏序列时录制关键帧动画，Timeline 窗口会将录制的 clips 保存为 Timeline Asset 的子项。

![Timeline Asset Save tracks 和 clips（红圈部分）。Timeline 将录制的 clips（绿圈部分）保存为 Timeline Asset 的子项。](images/timeline_overview_asset.png)

_Timeline Asset Save tracks 和 clips（红圈部分）。Timeline 将录制的 clips（绿圈部分）保存为 Timeline Asset 的子项。_

## Timeline 实例

要使用 Timeline Asset 为场景中的 GameObject 制作动画，必须创建 **Timeline 实例**。**Timeline 实例** 通过 [Playable Director](play_director.md) 组件，将 Timeline Asset 与场景中的 GameObject 关联起来。

当在场景中选择带有 Playable Director 组件的 GameObject 时，Timeline 实例会出现在 Timeline 窗口中。Bindings 会显示在 Timeline 窗口以及 Playable Director 组件（Inspector 窗口）中。

![Playable Director 组件显示 Timeline Asset（红圈部分）及其绑定的 GameObject（绿圈部分）。Timeline 窗口在轨道列表中显示相同的 bindings（绿圈部分）。](images/timeline_overview_instance.png)

_Playable Director 组件显示 Timeline Asset（红圈部分）及其绑定的 GameObject（绿圈部分）。Timeline 窗口在轨道列表中显示相同的 bindings（绿圈部分）。_

Timeline 窗口提供了一种自动方法，可在[创建 Timeline Asset](wf_instance.md) 时创建 Timeline 实例。

## 复用 Timeline Asset

由于 Timeline Asset 和 Timeline 实例是分离的，可以在多个 Timeline 实例中复用同一个 Timeline Asset。

例如，可以创建一个名为 VictoryTL 的 Timeline Asset，其中包含主游戏角色（Player）获胜时播放的动画、音乐和粒子效果。要复用 VictoryTL Timeline Asset 来为同一场景中的另一个游戏角色（Enemy）制作动画，可以为这个次要游戏角色创建另一个 Timeline 实例。

![Player GameObject（红圈部分）附加到 VictoryTL Timeline Asset](images/timeline_overview_player.png)

_Player GameObject（红圈部分）附加到 VictoryTL Timeline Asset_

![Enemy GameObject（绿圈部分）也附加到 VictoryTL Timeline Asset](images/timeline_overview_enemy.png)

_Enemy GameObject（绿圈部分）也附加到 VictoryTL Timeline Asset_

因为正在复用 Timeline Asset，所以在 Timeline 窗口中对 Timeline Asset 进行的任何修改都会导致所有 Timeline 实例发生变化。

例如，在前面的示例中，如果在修改 Player Timeline 实例时删除音频轨道，Timeline 窗口会从 VictoryTL Timeline Asset 中移除该 track。Timeline 窗口还会从 VictoryTL Timeline Asset 的所有实例中移除音频轨道，包括 Enemy Timeline 实例。
