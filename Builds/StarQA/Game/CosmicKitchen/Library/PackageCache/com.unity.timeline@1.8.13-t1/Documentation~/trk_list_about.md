# 轨道列表和轨道头

使用轨道列表可以添加、选择、复制、删除、锁定、静音和重排组成 Timeline Asset 的 tracks。也可以将 tracks 组织到 Track groups 中。

![名为 GroundETL 的 Timeline 实例的轨道列表和轨道头 s](images/timeline_track_list.png)

_名为 GroundETL 的 Timeline 实例的轨道列表和轨道头 s_

每条 track 有两个区域：

* 轨道列表：显示每条 track 的轨道头。
* Clips 视图：显示每条 track 的 clips。

轨道头包含 track 名称或其 binding 信息。Track bindings 会保存到与链接到 Timeline Asset 的 GameObject 关联的 Playable Director 组件中。这种关联称为 **Timeline 实例**（参见 [Timeline 概述](tl_about.md)）。

每个轨道头都有彩色强调标记，用于标识 track 类型及其 clips：

* 激活轨道 s 为绿色。使用激活轨道 s 可以添加激活片段，用于设置绑定的 GameObject 何时处于激活（显示）状态。GameObject 会绑定到激活轨道。
* 动画轨道 s 为蓝色。使用动画轨道 s 可以添加动画片段，为绑定的 GameObject 制作动画。使用动画轨道及其动画片段可以[录制基础动画](wf_rec_anim.md)或[为人形角色制作动画](wf_char_anim.md)。
* 音频轨道为橙色。使用音频轨道可以添加音频片段，用于播放背景音乐或音效。每个音频片段都绑定到一个音频波形。播放每个波形的 Audio Source 会绑定到音频轨道。
* 控制轨道 s 为青绿色。使用控制轨道 s 可以添加控制片段，这些特殊 clips 可控制嵌套的 Timeline 实例、Particle System、Prefab 实例或 ITimeControl Script。[控制片段的创建方式](insp_clp_ctrl_com.md)决定它控制什么。
* Playable tracks 为白色。使用 Playable tracks 可以添加 Playable 片段。每个 Playable 片段都绑定到一个使用 [Playables API](https://docs.unity3d.com/Manual/Playables.html) 创建自定义动画工具、效果或 gameplay 机制的脚本。

每个轨道头也由图标标识。如果 track 存在 binding error，或绑定的 GameObject 被禁用，表示 track 的图标会变为 alert 图标。例如，如果动画轨道绑定到一个在播放头位置被禁用的 GameObject，该图标会切换为 alert 图标。

![Alert 图标表示绑定的 RedCube GameObject 在 Timeline 实例开始时处于禁用状态](images/timeline_track_alert_icon.png)

_Alert 图标表示绑定的 RedCube GameObject 在 Timeline 实例开始时处于禁用状态_
