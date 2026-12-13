# Timeline 术语表

本主题提供了整个 Timeline 文档中使用的术语的字母顺序列表。

**可动画属性**：属于 GameObject 或属于添加到 GameObject 的组件的属性，随着时间的推移可以具有不同的值。

**动画**：对于同一可动画属性，在两个不同时间添加两个具有不同值的关键帧的结果。基本定义是随时间变化的值。

**动画曲线**：在不同时间为同一动画属性设置的关键帧之间绘制的曲线。切线的位置和为每个关键帧选择的插值模式决定了动画曲线的形状。

**绑定**或**轨道绑定**：指 Timeline Asset 轨道与场景中的 GameObject 之间的链接。当将 GameObject 链接到轨道时，轨道会为 GameObject 制作动画。绑定作为 Timeline 实例的一部分存储。

**混合**和**混合区域**：两个动画片段、音频片段或控制片段重叠的区域。重叠创建了称为**混合**的过渡。重叠的持续时间称为**混合区域**。混合区域设置过渡的持续时间。

**Blend Curves**：在两个动画片段、音频片段或控制片段之间的混合中，有两条 Blend Curves。传入片段的 Blend Curves 称为 **Blend In** 曲线。**混合出曲线**：在两个动画片段、音频片段或控制片段之间的混合中，有两条 Blend Curves。传出片段的 Blend Curves 称为 **Blend Out** 曲线。**片段**：通用术语，指 Timeline 窗口的内容视图内的任何片段。

**内容视图**：Timeline 窗口中的区域，可以在其中添加、定位和操作片段和标记。

**Curves 视图**：Timeline 窗口中的区域，显示无限片段或从无限片段转换而来的动画片段的动画曲线。 Curves 视图还显示音频轨道属性的动画曲线。 Curves 视图与 Animation 窗口中的[曲线模式](https://docs.unity3d.com/Manual/animeditor-AnimationCurves.html) 类似。

**间隙外推**：动画轨道如何近似动画片段之前和之后间隙中的动画数据。

**字段**：通用术语，描述用户单击并键入值的可编辑框。

**传入片段：**两个片段之间混合的第二个片段。第一个片段（传出片段）过渡到第二个片段（**传入片段**）。

**无限片段**：一种特殊的动画片段，其中包含直接记录到 Timeline 窗口内的动画轨道的基本关键帧动画。无限片段无法定位、修剪或分割，因为它没有定义的持续时间：它跨越整个动画轨道。

**插值**：确定动画曲线形状的关键帧之间的值估计。

**插值模式**：在关键帧之间绘制动画曲线的插值算法。插值模式还连接或断开左切线和右切线。插补模式也称为**切线模式**和**切线类型**。

**关键帧**：在特定时间点设置的可动画属性的值。为同一属性设置至少两个关键帧会创建动画。

**标记**：通用术语，指 Timeline 窗口的内容视图内的任何标记。

**传出片段**：两个片段之间混合的第一个片段。第一个片段（**传出片段**）过渡到第二个片段（即传入片段）。

**播放头位置字段**：该字段根据 Timeline 设置以帧、Timecode 或秒表示 Timeline 播放头的位置。

**属性**：构成组件的可编辑字段、切换开关、复选框或菜单的通用术语。可编辑字段也称为**字段**。

**切线**：控制关键帧前后动画曲线形状的两个手柄之一。在 Curves 视图中选择关键帧时会出现切线。

**切线模式**或**切线类型**：左切线、右切线或两条切线使用的选定插值模式。

**Timeline** 或 **Unity 的 Timeline**：通用术语，指与创建、修改或重用过场动画、过场动画和游戏序列相关的所有功能、窗口、编辑器和组件。

**Timeline Asset**：指包含过场动画、过场动画、游戏序列或使用 Timeline 窗口创建的其他效果的轨道、片段和录制的关键帧动画。 Timeline Asset 不包括对由 Timeline Asset 动画的 GameObject 的绑定。场景 GameObject 的绑定存储在 Timeline 实例中。 Timeline Asset 是基于项目的。

**Timeline 实例**：指 Timeline Asset 和 Timeline Asset 在场景中设置动画的 GameObject 之间的链接。可以通过 Playable Director 组件将 Timeline Asset 关联到 GameObject 来创建 Timeline 实例。Timeline 实例是基于场景的。

**Timeline Playback Controls**：Timeline 窗口中控制 Timeline 实例播放的按钮、切换开关和字段行。 Timeline Playback Controls 影响 Timeline 播放头的位置。

**Timeline Playback 模式**：预览 Timeline 窗口中 Timeline 实例的模式。Timeline 播放模式不支持音频播放。 Timeline Playback 模式是 Unity 中 Play 模式的模拟。

**Timeline 播放头**：白色标记和线指示在 Timeline 窗口中预览的确切时间点。

**Timeline Selector**：Timeline 窗口中选择要预览或修改的 Timeline 实例的菜单名称。

**Timeline 窗口**：用户在其中创建、修改和预览 Timeline 实例的窗口的正式名称。对 Timeline 实例的修改也会影响 Timeline Asset。

**轨道**：通用术语，指 Timeline 窗口的轨道列表内的任何轨道。

**轨道组**：轨道列表中的容器，用于组织轨道集合。

**轨道子组**：嵌套在另一个轨道组中的轨道组。一个轨道组可以有多个嵌套的子组。

**轨道列表**：Timeline 窗口中的区域，可以在其中添加、分组和修改轨道。每个轨道由轨道头表示。
