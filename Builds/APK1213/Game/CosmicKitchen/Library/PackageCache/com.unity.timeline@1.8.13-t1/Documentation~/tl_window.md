# Timeline 窗口

要访问 Timeline 窗口，请从 **Window** 菜单中选择 **Sequencing** &gt; **Timeline**。Timeline 窗口显示的内容取决于在 Project 窗口或 Scene 视图中选择的内容。

例如，如果选择一个与 Timeline Asset 关联的 GameObject，Timeline 窗口会显示 Timeline Asset 中的 tracks 和 clips，以及 Timeline 实例中的 GameObject bindings。

![选择与 Timeline Asset 关联的 GameObject 会显示其 tracks 和 clips，以及来自 Timeline 实例的 bindings](images/timeline_editor_bindings.png)

_选择与 Timeline Asset 关联的 GameObject 会显示其 tracks 和 clips，以及来自 Timeline 实例的 bindings_

如果没有选择 GameObject，Timeline 窗口会提示：创建 Timeline Asset 和 Timeline 实例的第一步是选择 GameObject。

![未选择 GameObject 时，Timeline 窗口会提供说明](images/timeline_editor_to_start.png)

_未选择 GameObject 时，Timeline 窗口会提供说明_

如果选择了 GameObject，但它未与 Timeline Asset 关联，Timeline 窗口会提供创建新 Timeline Asset 、向所选 GameObject 添加必要组件以及创建 Timeline 实例的选项。

![选择未与 Timeline Asset 关联的 GameObject，以创建新的 Timeline Asset 、添加组件并创建 Timeline 实例](images/timeline_editor_create.png)

_选择未与 Timeline Asset 关联的 GameObject，以创建新的 Timeline Asset 、添加组件并创建 Timeline 实例_

要使用 Timeline 窗口查看之前创建的 Timeline Asset，请在 Project 窗口中选择 Timeline Asset 并打开 Timeline 窗口。Timeline 窗口会显示与 Timeline Asset 关联的 tracks 和 clips，但不包含到场景中 GameObject 的 track bindings。此外，Timeline Playback Controls 会被禁用，并且没有 Timeline 播放头。

![在 Project 窗口中选中的 Timeline Asset 会显示其 tracks 和 clips，但没有 track bindings。Timeline Playback Controls 被禁用。](images/timeline_editor_project.png)

_在 Project 窗口中选中的 Timeline Asset 会显示其 tracks 和 clips，但没有 track bindings。Timeline Playback Controls 被禁用。_

Timeline 会将到场景中 GameObject 的 track bindings 与 Timeline 实例一起保存，而不是保存到 Timeline Asset。有关项目、场景、Timeline Asset 和 Timeline 实例之间关系的详细信息，请参阅 [Timeline 概述](tl_about.md)。
