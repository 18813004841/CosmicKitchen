# 选择片段

单击即可选择单个 clip。Clips 视图会以白色边框显示选中的 clip，包括它的混合。选择一个 clip 会取消选择所有其他 tracks 或 clips。

选择 clip 也会在 Inspector 窗口中显示其属性。clip 属性会根据 clip 类型以及是否选择了多个 clips 而变化。详情请参阅[设置 Clip 属性](insp_clp.md)。

按住 Shift 并单击，可以选择不同 tracks 上垂直连续的 clips，或同一 track 上水平连续的 clips。例如，要选择同一 track 上三个连续的 clips，请先选择第一个 clip，然后按住 Shift 并单击第三个 clip。三个 clips 都会被选中。

![单击以选择第一个 clip](images/timeline_clips_select_first.png)

_单击以选择第一个 clip_

![Shift-click 第三个 clip，以选择同一 track 上连续的 clips](images/timeline_clips_select_last.png)

_按住 Shift 键单击第三个片段，以选择相同轨道上连续的片段_

按住 Command/Control 键并单击，可以选择不连续的片段。按住 Command/Control 键并单击已选中的片段，可以取消选择它。

在 Clips 视图的空白区域单击并拖动，可以绘制选择矩形。这会选择矩形内的所有 clips，包括与矩形相交的 clips。按住 Shift 并绘制选择矩形，可以将 clips 添加到当前选择。

也可以按 Tab 键选择 clips。Tab 键的行为会根据当前选择而变化：

* 如果选中了一个 track，按 Tab 会选择该 track 上的第一个 clip。
* 如果选中了多个 tracks，按 Tab 会选择第一个选中 track 上的第一个 clip。
* 如果选中了一个片段，按 Tab 会[选择它的轨道](trk_select.md)。
* 如果没有选中的片段或轨道，按 Tab 会选择第一个片段上的第一个轨道。

使用方向键可以更改选中的 clips。具体行为和结果取决于当前选择以及按下的修饰键：

* 如果 Timeline 窗口中没有选中任何内容，按 Tab、上方向键或下方向键会选择第一个 track 上的第一个 clip。
* 如果选中了一个 clip，按左方向键会选择上一个 clip。如果选中的 clip 是某个 track 上的第一个 clip，左方向键会选择该 track。
* 如果选中了一个 clip，按右方向键会选择下一个 clip。按上方向键会选择上一条 track 上最近的 clip。按下方向键会选择下一条 track 上最近的 clip。
* 按住 Shift 并按左方向键或右方向键，可以从 clip 选择中添加或移除 clips。clip 是被添加到选择中还是从选择中移除，取决于它相对于第一个选中 clip 的位置。

如果放大 Clips 视图，它会平移以显示最近选中 clip 的开头或结尾。例如，如果一个选中的 clip 已在 Clips 视图中框选显示，而按右方向键选择 Clips 视图外的下一个 clip，Clips 视图会平移以显示选中 clip 的开头。

也可以使用 Timeline 播放头选择 clips。单击 Timeline 播放头的鼠标右键并选择一个选择选项。这会选择在 Timeline 播放头之后开始、之前开始、之后结束、之前结束，或与 Timeline 播放头相交的 clips。所有 tracks 上的 clips 都会被选择。

![单击 Timeline 播放头的鼠标右键并选择 **Select**，以查看更多 clip 选择选项](images/timeline_playhead_select_menu.png)

_单击 Timeline 播放头的鼠标右键并选择 **Select**，以查看更多 clip 选择选项_
