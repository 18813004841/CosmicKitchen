# 添加轨道

Timeline 窗口支持许多不同方式向轨道列表添加 tracks。根据选择的方法，Timeline 窗口还可能向轨道头添加 track bindings，向 tracks 添加 clips，并向 GameObject 添加组件。

![Add Track 菜单](images/timeline_add_track_menu.png)

_Add Track 菜单_

添加 track 的最简单方法是单击 **Add** 按钮，并从 **Add Track** 下拉菜单中选择 track 类型。也可以单击鼠标右键轨道列表的空白区域，使 **Add Track** 菜单出现。

Timeline 窗口还支持将 GameObject 拖到轨道列表中。将 GameObject 拖到轨道列表的空白区域，并从上下文菜单中选择要添加的 track 类型。根据所选 track 类型，Timeline 窗口会执行不同操作：

* 选择**动画轨道**，Timeline 窗口会将 GameObject 绑定到动画轨道。如果 GameObject 尚未具有 Animator 组件，Timeline 窗口会为该 GameObject 创建 Animator 组件。
* 选择**激活轨道**，Timeline 窗口会将 GameObject 绑定到激活轨道。拖动 GameObject 创建激活轨道时有一些限制。例如，带有 Playable Director 组件的主 GameObject 不应绑定到激活轨道。因为这是将 Timeline Asset 链接到场景的同一个 GameObject，激活和禁用该 GameObject 会影响 Timeline 实例的长度。
* 选择**音频轨道**，Timeline 窗口会向 GameObject 添加 Audio Source 组件，并将此 Audio Source 组件绑定到音频轨道。
