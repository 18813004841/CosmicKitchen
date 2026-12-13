# Timeline 术语表

本主题列出 Timeline 文档中使用的术语。

**可动画化属性**：属于 GameObject 或添加到 GameObject 的组件，并且可以随时间具有不同值的属性。

**动画**：为同一个可动画化属性在两个不同时间添加两个不同关键帧后得到的结果。

**动画曲线**：在不同帧或秒上为同一个可动画化属性设置的关键帧之间绘制的曲线。每个关键帧的切线位置和所选插值模式决定动画曲线的形状。

**绑定**或 **Track 绑定**：指 Timeline Asset 中的 track 与场景中 GameObject 之间的链接。当将 GameObject 链接到 track 时，该 track 会为 GameObject 制作动画。绑定作为 Timeline 实例的一部分存储。

**混合**和**混合区域**：两个动画片段、音频片段或控制片段重叠的区域。该重叠会创建一个称为**混合**的过渡。重叠的持续时间称为**混合区域**。混合区域设置过渡的持续时间。

**Blend In 曲线**：在两个动画片段、音频片段或控制片段之间的混合中，会有两条 Blend Curves。传入 clip 的 Blend Curves 称为 **Blend In 曲线**。

**Blend Out 曲线**：在两个动画片段、音频片段或控制片段之间的混合中，会有两条 Blend Curves。传出 clip 的 Blend Curves 称为 **Blend Out 曲线**。

**clip**：一个通用术语，指 Timeline 窗口的 Clips 视图中的任何 clip。

**Clips 视图**：Timeline 窗口中用于添加、定位和操作 clip 的区域。

**Control/Command**：此术语用于指示用户在 Windows 上按下或按住 Control 键，或在 Mac 上按下或按住 Command 键。

**Curves 视图**：Timeline 窗口中显示 Infinite clip 或从 Infinite clip 转换而来的动画片段的动画曲线的区域。Curves 视图类似于 Animation 窗口中的 [Curves mode](animeditor-AnimationCurves)。

**间隙外推**：动画轨道对动画片段前后间隙中的动画数据进行近似处理的方式。

**字段**：一个通用术语，描述用户可单击并输入值的可编辑框。字段也称为**属性**。

**传入 clip**：两个 clip 混合中的第二个 clip。第一个 clip，即传出 clip，会过渡到第二个 clip，即 **传入 clip**。

**Infinite clip**：一种特殊的动画片段，包含直接在 Timeline 窗口内录制到动画轨道的基础关键帧动画。Infinite clip 不能被定位、修剪或拆分，因为它没有定义持续时间：它会跨越整条动画轨道。

**插值**：估算决定两个关键帧之间动画曲线形状的值。

**插值模式**：在两个关键帧之间绘制动画曲线的插值算法。插值模式也会合并或断开左/右切线。

**关键帧**：在特定时间点设置的可动画化属性的值。为同一属性设置至少两个关键帧会创建动画。

**传出 clip**：两个 clip 混合中的第一个 clip。第一个 clip，即 **传出 clip**，会过渡到第二个 clip，即传入 clip。

**播放头位置字段**：根据 Timeline 设置，以帧或秒表示 Timeline 播放头位置的字段。

**属性**：一个通用术语，指组成组件的可编辑字段、按钮、复选框或菜单。可编辑字段也称为**字段**。

**切线**：控制关键帧前后动画曲线形状的两个手柄之一。当在 Curves 视图或 Curve Editor 中选中关键帧时，会显示切线。

**切线模式**：左切线、右切线或两条切线使用的所选插值模式。

**Timeline** 或 **Unity 的 Timeline**：通用术语，指与创建、修改或复用过场动画、影片和游戏序列相关的所有功能、窗口、编辑器和组件。

**Timeline Asset**：指由 Timeline 窗口创建的影片、过场动画、游戏序列或其他效果所包含的 track、clip 和录制的动画。Timeline Asset 不包含指向由该 Timeline Asset 制作动画的 GameObject 的绑定。指向场景中 GameObject 的绑定存储在 Timeline 实例中。Timeline Asset 是基于项目的。

**Timeline 窗口**：用于创建、修改和预览 Timeline 实例的窗口的正式名称。对 Timeline 实例的修改也会影响 Timeline Asset。

**Timeline 实例**：指 Timeline Asset 与该 Timeline Asset 在场景中制作动画的 GameObject 之间的链接。通过 Playable Director 组件将 Timeline Asset 关联到 GameObject 可创建 Timeline 实例。Timeline 实例是基于场景的。

**Timeline Playback Controls**：Timeline 窗口中用于控制 Timeline 实例播放的一排按钮和字段。Timeline Playback Controls 会影响 Timeline 播放头的位置。

**Timeline Playback mode**：在 Timeline 窗口中预览 Timeline 实例的模式。Timeline Playback mode 是 Play mode 的模拟。Timeline Playback mode 不支持音频播放。

**Timeline 播放头**：表示 Timeline 窗口中正在预览的精确时间点的白色标记和线。

**Timeline Selector**：Timeline 窗口中用于选择要预览或修改的 Timeline 实例的菜单名称。

**track**：一个通用术语，指 Timeline 窗口的轨道列表中的任何 track。

**Track group**：指组织在一个可展开和折叠的 track 集合中的一系列 track。

**轨道列表**：Timeline 窗口中用于添加、分组和修改 track 的区域。
