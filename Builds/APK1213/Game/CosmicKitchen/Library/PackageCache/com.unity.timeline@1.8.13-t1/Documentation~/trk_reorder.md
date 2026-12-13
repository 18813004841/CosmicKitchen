# 重排轨道和渲染优先级

在 Timeline 窗口中，渲染和动画优先级从最后一条 track 到第一条 track，其中最后一条 track 具有优先级。可以重排 tracks 来更改其渲染或动画优先级。

例如，一个 Timeline 实例有四条动画轨道 s，其中第二条和第四条动画轨道 s 为同一个 GameObject 制作动画。第四条 track 会覆盖任何前面 tracks 上的动画。这种动画优先级就是 Animation Override tracks 作为子 tracks 添加到动画轨道 s 下方的原因。

![第二条 track（红色箭头）和第四条 track（已选中，绿色箭头）为同一个 GameObject（GreenCube）制作动画。第四条 track 具有优先级并覆盖第二条 track。](images/timeline_track_priority.png)

_第二条 track（红色箭头）和第四条 track（已选中，绿色箭头）为同一个 GameObject（GreenCube）制作动画。第四条 track 具有优先级并覆盖第二条 track。_

要重排 tracks，请选择一条或多条 tracks 并拖动，直到轨道列表中 tracks 之间出现白色插入线。白色插入线表示正在拖动的 tracks 的目标位置。最后选中的 track 类型会显示在光标旁边。释放鼠标按钮即可重排 tracks。

![例如，白色插入线表示控制轨道（Storm）将被放置在第一条 track（Ground）和第二条 track（Audio Src）之间](images/timeline_track_reorder.png)

_例如，白色插入线表示控制轨道（Storm）将被放置在第一条 track（Ground）和第二条 track（Audio Src）之间_

Animation Override track 绑定到与其父动画轨道相同的 GameObject。重排 Animation Override track 会将其转换为动画轨道，并将其 binding 重置为 none。
