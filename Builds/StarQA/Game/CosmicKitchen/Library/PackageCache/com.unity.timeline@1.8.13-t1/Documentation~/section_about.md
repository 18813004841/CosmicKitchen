# 关于 Timeline Section

使用 **Timeline Section Track** 可以将一个 Timeline 划分为多个可跳转的段落，并通过链接关系控制这些段落的播放顺序。每个段落由一个 **Timeline Section** 表示。Timeline Section 以 **marker** 的形式放置在 Timeline Section Track 上，用于定义段落的起始时间。

当播放头进入某个 Timeline Section 后，该 Section 会在其时间范围内保持活动状态。当当前 Section 播放到末尾时，Timeline 会根据该 Section 的链接关系决定下一个要播放的 Section，或者结束当前链的播放。

## Timeline Section Track 与 Timeline Section

**Timeline Section Track** 是专门用于管理 Timeline Section 的 Track。**Timeline Section** 是放置在该 Track 上的 marker，用于标识一个段落的起点。

多个 Timeline Section 可以通过“下一个 Section”关系连接为一条 **Section 链**。Section 链可用于表示：

* 线性播放顺序
* 自循环段落
* 分支后汇入同一节点的结构
* 运行时按逻辑控制的段落跳转

![Timeline Section Track 窗口示例](images/timeline_section_track_window.jpg)

## Section Track Inspector

选择 **Timeline Section Track** 后，Inspector 会显示该 Track 的专用界面。使用 **Timeline Section Track Inspector** 可以查看当前 Track 上的所有 Timeline Section，并直接以链路形式显示它们之间的关系。

在 Track Inspector 中可以：

* 查看所有 Section 链
* 添加新的 Section
* 修改 Section 之间的链接关系
* 查看公共节点和共享链路
* Open Section 的右键菜单

![Timeline Section Track Inspector](images/timeline_section_track_inspector.jpg)

## Section Track 设置

Timeline Section Track Inspector 提供 Track 级别的播放设置。当前支持以下选项：

* **Loop On Editor**：控制在编辑器中预览 Section 链时，链尾是否回到起始位置继续播放。
* **Loop On Runtime**：控制在运行时播放 Section 链时，链尾是否按运行时循环规则继续解析。

![Timeline Section Track 设置](images/timeline_section_track_setting.jpg)

如果启用 **Loop On Editor**，在编辑器中预览一条 Section 链时，链尾会回到本次播放起点所在 Section 的起始位置并继续播放。

如果启用 **Loop On Runtime**，运行时不会修改实际的 Section 链接数据，而是在求解器内部将链尾视为可返回链头的虚拟连接。这样可以在不改变 Section 数据结构的前提下实现运行时循环。

## Section Inspector 与连接预览

选择某个 **Timeline Section** 后，Inspector 会显示该 Section 的属性以及连接预览。使用 **Section Inspector** 可以查看和修改当前 Section 的基础属性，并检查它与前驱和后继 Section 的关系。

![Section 连接预览](images/timeline_section_inspector_links.jpg)

在 Inspector 的连接预览区域中，可以查看：

* 指向当前 Section 的前驱 Section
* 当前 Section 本身
* 当前 Section 的后继 Section

如果当前 Section 存在自循环，预览中会明确标识这一状态。点击预览中的 Section 名称，会将 Timeline 时间跳转到对应 Section 的起始时间。

## 右键菜单与常用操作

在 **Timeline Section Track Inspector** 中，右键点击某个 Section 按钮，可以打开该 Section 的上下文菜单。使用上下文菜单可以快速执行与当前 Section 相关的常用操作。

![Section 右键菜单](images/timeline_section_right_click.jpg)

右键菜单可用于执行常见操作，例如：

* 选择当前 Section
* 删除当前 Section

## Section 属性与 Play Once

在 Section Inspector 中，可以查看和修改当前 Section 的基础属性，例如：

* **Time**：Section 的起始时间。
* **Duration**：Section 的持续时长。
* **Play Once**：控制该 Section 是否只允许完整播放并跳转一次。

![Section Inspector 属性](images/timeline_section_inspector_override.jpg)

启用 **Play Once** 后，某个 Timeline Section 在完成一次完整播放并成功跳转后，会被视为已完成播放。

当 Timeline 继续解析后续 Section 时：

* 未完成播放的 Play Once Section 仍可正常播放。
* 已完成播放的 Play Once Section 会被跳过。
* 如果连续多个 Play Once Section 都已完成播放，Timeline 会继续向后解析，直到找到可播放的 Section。
* 如果解析过程中形成闭环，且闭环中的所有 Play Once Section 都已完成播放，则该链会被视为播放完成。

Play Once 适用于以下情况：

* 单次剧情过门
* 一次性转场
* 不应重复进入的演出片段

![Play Once 示例](images/timeline_section_setting.jpg)

## 配置 Section 链接

每个 Timeline Section 都可以配置一个 **下一个 Section（Next Section）**。根据该配置，Section 链接通常分为以下三种情况：

* **Stop**：当前 Section 播放结束后停止。
* **Connect**：当前 Section 播放结束后跳转到另一个 Section。
* **Loop**：当前 Section 播放结束后跳转回自身。

例如：

* `Intro -> Action -> Outro`
* `Idle -> Idle`
* `A -> B -> C`

![Section 链接关系](images/timeline_section_connections.jpg)

_Section 链接关系示例。_

如果多条 Section 链共享同一个公共节点，Timeline Section Track Inspector 会分别显示这些链。当某条链到达一个已属于另一条链后续部分的公共节点时，该节点会以灰色显示，并作为该链的终止节点。

## 修改 Section 链接

在 Track Inspector 中，可以通过 Section 之间的连接按钮打开链接菜单，并为当前 Section 重新指定下一个 Section。

![Section 链接菜单](images/timeline_section_connection_menu.jpg)

_在 Track Inspector 中修改 Section 的下一个链接。_

修改链接后，Timeline Section Track Inspector 会立即刷新链结构显示。运行时使用的 Section 数据也会随之更新。

## 删除与复制 Section

删除 Timeline Section 时，相关的链接关系会一并更新。如果其他 Section 指向被删除的 Section，则这些链接会被移除。

复制 Timeline Section 时，会保留 Section 本身的基础属性，但不会复制其链接关系。复制后的 Section 不会继承原 Section 的前驱和后继链接。

## 使用建议

建议按以下方式组织 Timeline Section：

* 使用有意义的名称标识每个段落。
* 将可复用或可循环的片段组织为清晰的主链。
* 仅对确实只应播放一次的 Section 启用 **Play Once**。
* 使用 Track Inspector 检查链结构是否符合预期。
* 在运行时使用前，验证 **Loop On Editor** 与 **Loop On Runtime** 的行为是否符合需求。

对于复杂链结构，建议优先构建清晰的主链，再逐步添加分支、共享节点或运行时循环逻辑。
