# Timeline Asset 和实例

使用 **Timeline 窗口** 通过直观地排列链接到场景中 GameObject 的轨道和片段来创建过场动画、过场动画和游戏序列。

![](images/tl-cinematic-example.png)

_Timeline 窗口._ 中的电影序列

对于每个过场动画、电影或游戏序列，Timeline 窗口都会保存以下内容：

* **Timeline Asset**：存储轨道、片段和录制的动画，但不链接到正在制作动画的特定 GameObject。 Timeline Asset 保存到项目中。
* **Timeline 实例**：存储正在动画或受 Timeline Asset 影响的特定 GameObject 的链接。这些链接称为**绑定**，保存到场景中。

## Timeline Asset

Timeline 窗口将轨道和片段定义保存为 **Timeline Asset**。

如果在创建过场动画、过场动画或游戏序列时录制关键帧动画，Timeline 窗口会将录制的片段保存为 Timeline Asset 的子级。

![](images/spec-tl-overview-asset.png)

_PH1__ 保存轨道和片段 (A)。 Timeline 窗口将录制的片段 (B) 保存为 Timeline Asset。_ 的子级

## Timeline 实例

要使用 Timeline Asset 在场景中为 GameObject 制作动画，必须创建一个 **Timeline 实例**。 **Timeline 实例** 通过 [Playable Director](playable-director.md) 组件将场景中的 Timeline Asset 与 GameObject 关联起来。

当在具有 Playable Director 组件的场景中选择 GameObject 时，Timeline 实例将显示在 Timeline 窗口中。绑定显示在 Timeline 窗口和 Playable Director 组件 (Inspector 窗口) 中。

![](images/spec-tl-overview-instance.png)

_PH0__ 组件显示 Timeline Asset (A) 及其绑定的 GameObject (B)。 Timeline 窗口在轨道列表._ 中显示相同的绑定 (B)

Timeline 窗口提供了一种在创建 Timeline Asset](wf-create-instance.md) 的同时创建 Timeline 实例的自动化方法。

## 重用 Timeline 资源

由于 Timeline 资源和 Timeline 实例是分开的，因此可以对许多 Timeline 实例重复使用相同的 Timeline Asset。

例如，可以创建一个名为 `VictoryTL` 的 Timeline Asset，其中包含主要游戏角色 (`Player`) 获胜时播放的动画、音乐和粒子效果。要重复使用 `VictoryTL` Timeline Asset 来为同一场景中的另一个游戏角色 (`Enemy`) 制作动画，可以为辅助游戏角色创建另一个 Timeline 实例。

![](images/tl-player-victory.png)

_播放器 GameObject（红色）连接到 `VictoryTL` Timeline Asset_

![](images/tl-enemy-victory.png)

_敌人 GameObject（绿色）也附加到 `VictoryTL` Timeline Asset_

由于用户正在重用 Timeline Asset，因此对 Timeline 窗口中的 Timeline Asset 进行任何修改都会导致与该资源关联的所有 Timeline 实例发生更改。

例如，在前面的示例中，如果在修改 `Player` Timeline 实例时删除音频轨道，则 Timeline 窗口会从 `VictoryTL` Timeline Asset 中删除该轨道。这将从与 `VictoryTL` Timeline Asset 关联的所有实例中删除音频轨道，包括 `Enemy` Timeline 实例。
