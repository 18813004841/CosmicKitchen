# 创建一个 Timeline Asset 和 Timeline 实例

要在场景中使用 Timeline Asset，必须使用 [Playable Director](playable-director.md) 组件将 Timeline Asset 与 GameObject 关联起来。

将 Timeline Asset 与 Playable Director 组件关联会创建一个 Timeline 实例，并允许用户指定场景中的哪些对象由 Timeline Asset 进行动画处理。

![](images/tl-create-button.png)

_Timeline 窗口与创建_

Timeline 窗口在创建新的 Timeline Asset 时自动创建一个 Timeline 实例。 Timeline 窗口还添加了必要的组件。要创建新的 Timeline Asset 和 Timeline 实例，请按照下列步骤操作：

1. 在场景中，选择要用作过场动画或其他基于游戏的序列的焦点的 GameObject。
2. Open Timeline 窗口（菜单：**窗口** &gt; **排序** &gt; **Timeline**）。如果 GameObject 没有附加到 Timeline Asset 的 Playable Director 组件，Timeline 窗口中会出现一条消息，提示用户单击**创建**。
3. 单击“**创建**”。将出现一个对话框，提示用户输入正在创建的 Timeline Asset 的名称和位置。用户还可以指定标签来标识 Timeline Asset。
4. 单击“**Save**”。

Timeline 窗口将新的 Timeline Asset 保存到项目的 Assets 目录中。如果没有更改正在创建的 Timeline Asset 的名称和位置，则 Timeline 窗口会根据选定的 GameObject 创建一个名称，并带有 `Timeline` 后缀。例如，选择名为 `RedSphere` 的 GameObject 会将资产命名为 `RedSphereTimeline`。

![](images/tl-redsphere-created.png)

_Timeline Asset 名为 `RedSphereTimeline`，为 `RedSphere` GameObject 创建，并在 Timeline 窗口_ 中打开

Timeline 还将 Playable Director 组件添加到选定的 GameObject 中，并将 **Playable** 属性设置为 Timeline Asset。 GameObject 和 Timeline Asset 之间的链接是一个 Timeline 实例。

![](images/insp-redsphere-director.png)

_Playable Director 组件添加到名为 `RedSphere`_ 的 GameObject
