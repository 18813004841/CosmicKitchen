# 关于 Timeline

![Unity 的 Timeline](images/timeline_splash.png)

_Unity 的 Timeline_

使用 Unity 的 Timeline 创建过场动画内容、游戏序列、音频序列以及复杂的粒子效果。

使用 Unity 的 Timeline 创建的每个过场动画、影片或游戏序列，都由一个 Timeline Asset 和一个 Timeline 实例组成。[Timeline 窗口](tl_window.md) 会同时修改 Timeline Asset 和 Timeline 实例创建。

[Timeline 概述部分](tl_about.md) 介绍 Timeline 窗口、Timeline Asset 和 Timeline 实例之间的关系。

[使用 Timeline 部分](wf_about.md)如何展示创建 Timeline Asset 和 Timeline 实例、录制基础动画、为人形角色制作动画，以及使用其他 Timeline 功能。

[Timeline 部分](section_about.md) 介绍如何使用 Timeline 部分轨道将 Timeline 划分为多个可跳转段落，并配置部分链接、播放一次以及循环行为。

[示例部分](smpl_about.md) 介绍 Timeline 包提供的示例。

# 安装时间表

Timeline 是一个 Package，通过 Unity 中的 Packages Window 安装。更多信息请参见 [Packages Window 文档](https://docs.unity3d.com/Manual/upm-ui.html)。

# 技术细节

## 要求

此版本的 Timeline 兼容以下版本的 Unity 编辑器：

* 2019.1 及更高版本（推荐）

## 套餐内容

下面推出了 Timeline 包的文件夹结构：

|位置|描述|
|---|---|
|`<Runtime>`| 包含 Timeline Runtime 源代码的根文件夹。这些源对应代码 Player 中可用的内容。
|`<Editor>`| 包含 Timeline Editor 源代码的根文件夹，用于在 Unity Editor 中编辑 Timeline 文件。

## 文档修订历史

|日期|原因|
|---|---|
|2020 年 10 月 23 日|添加自定义示例的文档。|
|2020 年 10 月 22 日|添加示例部分|
|2018 年 10 月 10 日|创建文档。匹配包版本 0.0.0|
