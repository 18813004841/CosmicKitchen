# 创建 Timeline Asset 和 Timeline 实例

要在场景中使用 Timeline Asset，请使用 [Playable Director](play_director.md) 组件将 Timeline Asset 与 GameObject 关联。将 Timeline Asset 与 Playable Director 组件关联会创建 Timeline 实例，并允许指定场景中哪些对象由 Timeline Asset 制作动画。要为 GameObject 制作动画，它还必须具有 [Animator](https://docs.unity3d.com/Manual/class-Animator.html) 组件。

Timeline 窗口会在创建新的 Timeline Asset 时自动创建 Timeline 实例。Timeline 窗口也会创建必要的组件。

要创建新的 Timeline Asset 和 Timeline 实例，请执行以下步骤：

1. 在场景中，选择要作为影片或其他游戏序列焦点的 GameObject。
2. 打开 Timeline 窗口（菜单：**Window** &gt; **Sequencing** &gt; **Timeline**）。如果该 GameObject 还没有附加到 Timeline Asset 的 Playable Director 组件，Timeline 窗口中的消息会提示单击 **Create** 按钮。
3. 单击 **Create** 按钮。对话框会提示输入正在创建的 Timeline Asset 的名称和位置。也可以指定 tags 来标识 Timeline Asset。
4. 单击 **Save** 按钮。

![](images/timeline_editor_create.png)


Timeline 窗口会执行以下操作：

* 将新的 Timeline Asset 保存到项目的 Assets 目录。如果没有更改正在创建的 Timeline Asset 的名称和位置，Timeline 窗口会基于所选 GameObject 的名称加上 "Timeline" 后缀来创建名称。例如，选择名为 "Enemy" 的 GameObject 会将 Asset 命名为 "EnemyTimeline"。
* 向 Timeline Asset 添加一条空的动画轨道。
* 向所选 GameObject 添加 Playable Director 组件，并将 **Playable** 属性设置为 Timeline Asset。这会创建 Timeline 实例。
* 将 Playable Director 组件中动画轨道的 binding 设置为所选 GameObject。动画轨道没有任何 clips，因此所选 GameObject 不会被制作动画。
* 向所选 GameObject 添加 Animator 组件。Animator 组件会通过 Timeline 实例为 GameObject 制作动画。没有 Animator 组件时，GameObject 无法被制作动画。
