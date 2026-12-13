# 创建自定义标记

此工作流程演示了如何创建可用于向 Timeline 实例添加注释的自定义标记。此工作流程还演示了如何使用脚本和 Unity 样式表 (USS) 更改自定义标记的默认外观。

如果不熟悉标记和信号，建议用户遵循此工作流程之前的[标记和信号工作流程](wf-signals.md)。

在此工作流程中创建的自定义标记是[自定义示例示例](samp-custom-samples.md#annosamp).xml]中的自定义注释标记的简化版本。有关可用 Timeline 示例以及如何将其导入项目的信息，请参阅 [Timeline 示例](samp-overview.md)。

为了演示如何创建自定义标记，此工作流程分为以下主要任务：
1. [设置 Timeline 实例](#setup-instance)。
1. [添加脚本和文件的文件夹](#add-files)。
1. [创建具有自定义属性](#note-marker) 的注释标记。
1. [添加一行覆盖](#line-overlay)。
1. [使用 USS](#marker-uss) 自定义标记的外观。
1. [添加标记覆盖](#marker-overlay)。
1. [覆盖默认工具提示](#tooltip)。
1. [检查其脚本](#fullsrc)。
1. [添加更多功能](#more)。


<a name="setup-instance"></a>
## 设置 Timeline 实例

此工作流程中的示例使用名为 `NotesTL` 的 Timeline 实例，该实例具有绑定到 `DefaultMale` 模型的单个动画轨道。此动画轨道的内容是遵循 [Animate a humanoid](wf-anim-human.md) 工作流程的结果。

![](images/tl-custom-start.png)
_创建自定义标记之前的 NotesTL Timeline 实例_

无需创建与此工作流程中显示的相同 Timeline 实例。可以使用任何 Timeline 实例来遵循此工作流程。

<a name="add-files"></a>
## 添加脚本和文件的文件夹

在 Unity 项目中，将脚本、图像和其他支持文件存储在 `Assets` 文件夹中。可以通过添加其他文件夹和子文件夹来整理 `Assets` 文件夹。为了确保 Unity 编辑器能够识别某些脚本、图像和资源，某些文件夹必须具有特定的名称，或者放置在特定的文件夹结构中，或者两者兼而有之。

要组织 `Assets` 文件夹并创建可识别的文件夹结构，请按照下列步骤操作：

1. 在项目视图中，单击鼠标右键 `Assets` 文件夹，然后从上下文菜单中选择**创建** &gt; **文件夹**。
1. 将此新文件夹命名为 `Notes`。
 此文件夹将存储用于覆盖默认标记行为和外观的脚本、资源和图像。
1. 在 `Notes` 文件夹中，添加一个新文件夹并将其命名为 `Editor`。
 此文件夹将存储自定义脚本，该脚本将覆盖默认标记行为并创建自定义编辑器。该文件夹必须命名为 `Editor`。
1. 在 `Editor` 文件夹中，添加一个新文件夹并将其命名为 `Stylesheets`。
1. 在 `Stylesheets` 文件夹中，添加两个新文件夹。将一个文件夹命名为 `Extensions`，将另一个文件夹命名为 `Resources`。
 `Extensions` 文件夹将存储 Unity 样式表。该文件必须位于路径 `Editor/Stylesheets/Extensions` 中才能被识别。
 `Resources` 文件夹将存储 Unity 样式表使用的图像资源文件。资源图像必须位于路径 `Editor/Stylesheets/Resources` 中才能被识别。

 ![](images/proj-notes-folders.png)

 _Project 窗口与 `Notes` 文件夹及其扩展路径。_

<a name="note-marker"></a>
## 创建具有自定义属性的注释标记

要创建具有自定义属性的自定义 Notes 标记，必须使用继承自 `Marker` 类的类编写脚本。为此，请按照下列步骤操作：

1. 在 Project 窗口中，单击鼠标右键 `Notes` 文件夹，然后从上下文菜单中选择**创建** &gt; **C# 脚本**。这会将 `NewBehaviourScript` 文件添加到 `Notes` 文件夹中。
1. 将文件重命名为 `NotesMarker.cs`。
 为了让 Unity 识别此脚本，文件名必须与类名匹配。
1. 选择 `Notes` 文件夹中的 `NotesMarker` 文件，然后在 Inspector 窗口中选择 **Open**。
 `NotesMarker` 脚本将打开并在[外部 script editor](https://docs.unity3d.com/Manual/Preferences.html#external-tools) 中进行编辑。
1. 在 script editor 中，将 `NotesMarker` 文件的内容替换为以下内容：

 ```cs
   using System.ComponentModel;
   using UnityEngine;
   using UnityEngine.Timeline;

   public class NotesMarker : Marker
   {
      public string title = "empty";
      public Color color = new Color(1.0f, 1.0f, 1.0f, 0.5f);
      public bool showLineOverlay = false;
      [TextArea(10, 15)] public string note;
   }
   ```

1. 保存脚本并切换到 Unity 编辑器。
 当保存脚本并切换到 Unity 编辑器时，它会重新编译脚本并检查是否有错误或警告。如果找到，错误和警告将写入 Console 窗口。要查看 Console 窗口，请选择**窗口** &gt; **常规** &gt; **控制台**。

1. 更正并重新编译脚本后，可以将 Notes 标记添加到 Timeline 实例中。

 例如，要将自定义注释标记添加到展开的 Timeline 标记轨道，请单击鼠标右键标记轨道，然后从上下文菜单中选择“**添加注释标记**”。

 ![](images/tl-custom-first.png)
 _Notes 标记已添加到标记轨道。注释标记与默认标记具有相同的外观。_

 添加的标记被选中，其自定义属性显示在 Inspector 窗口中。修改自定义属性不会影响所选标记。

 ![](images/insp-custom-first.png)
 _除时间属性外，注释标记属性未连接到所选标记_

 例如，如果启用**显示线叠加**，则不会绘制线叠加。如果更改**颜色**属性，所选注释标记的颜色不会更改。在修改 Inspector 窗口中的自定义属性影响所选注释标记之前，需要编写更多脚本。

<a name="line-overlay"></a>
## 添加线条叠加

为了使 Inspector 窗口中的自定义属性影响选定的注释标记，必须使用继承自 `MarkerEditor` 类的类编写脚本。

`MarkerEditor` 类类似于 [自定义 Inspector](https://docs.unity3d.com/ScriptReference/CustomEditor.html)。可以重写 `MarkerEditor` 类中的方法来执行绘制彩色线条叠加等操作。

为此，请按照下列步骤操作：

1. 在 Project 窗口中，单击鼠标右键 `Editor` 文件夹，然后从上下文菜单中选择**创建** &gt; **C# 脚本**。
1. 将脚本命名为 `NotesMarkerEditor.cs`。
1. 选择 `Editor` 文件夹中的 `NotesMarkerEditor` 文件，然后在 Inspector 窗口中选择“**Open**”以打开该文件进行编辑。
1. 在 script editor 中，将 `NotesMarkerEditor.cs` 文件的内容替换为以下代码片段：

 ```cs
    using System;
    using UnityEditor;
    using UnityEditor.Timeline;
    using UnityEngine;
    using UnityEngine.Timeline;

    // Editor used by the Timeline window to customize the appearance of a NotesMarker

    [CustomTimelineEditor(typeof(NotesMarker))]
    public class NotesMarkerEditor : MarkerEditor
    {
        // Set a constant for the transparency of overlays
        const float k_OverlayAlpha = 0.5f;

        // Override this method to draw a vertical line over the Timeline window's contents.
        public override void DrawOverlay(IMarker marker, MarkerUIStates uiState, MarkerOverlayRegion region)
        {
            // Check if marker is not NotesMarker. Set notes as local variable.
            if (marker is not NotesMarker notes)
            {
                return; // If not, return without drawing an overlay
            }

            // If NotesMarker, check if Show Line Overlay property is true
            if (notes.showLineOverlay)
            {
                DrawLineOverlay(notes.color, region); // if Show Line Overlay is true, call function to draw vertical line
            }
        }

        static void DrawLineOverlay(Color color, MarkerOverlayRegion region)
        {
            // Calculate a rectangle that uses the full timeline region's height and marker width
            Rect overlayLineRect = new Rect(region.markerRegion.x,
                region.timelineRegion.y,
                region.markerRegion.width,
                region.timelineRegion.height);

            // Set the color with an extra alpha value adjustment, then draw the rectangle
            Color overlayLineColor = new Color(color.r, color.g, color.b, color.a * k_OverlayAlpha);
            EditorGUI.DrawRect(overlayLineRect, overlayLineColor);
        }
    }
    ```

 在 `NotesMarkerEditor` 脚本中，[CustomTimelineEditor 属性](xref:UnityEditor.Timeline.CustomTimelineEditorAttribute) 将 `NotesMarker` 与 `NotesMarkerEditor` 相关联。

 `NotesMarkerEditor` 脚本覆盖 [DrawOverlay](xref:UnityEditor.Timeline.MarkerEditor#UnityEditor_Timeline_MarkerEditor_DrawOverlay_UnityEngine_Timeline_IMarker_UnityEditor_Timeline_MarkerUIStates_UnityEditor_Timeline_MarkerOverlayRegion_) 方法。此重写方法检查标记的类型。如果标记不是 `NotesMarker`，则该方法返回而不绘制叠加层。

 如果标记是 `NotesMarker` 并且 `notes.showLineOverlay` 属性为 true，则 `DrawOverlay` 方法将调用 `DrawLineOverlay` 方法。 `DrawLineOverlay` 方法根据 `notes.color` 属性和 [MarkerOverlayRegion](xref:UnityEditor.Timeline.MarkerOverlayRegion).该区域包括两个子区域，可以使用它们来计算线叠加的矩形：
 * `markerRegion`：标记的区域。可以使用此矩形直接在标记本身上绘图。
 * `timelineRegion`: Timeline 窗口](tl-window.md) 中的内容视图的区域。 Timeline 窗口的高度源自 `region.timelineRegion.y`。

1. 保存脚本，切换到 Unity 编辑器，并更正所有错误或警告。
 错误和警告将写入 Console 窗口。要查看 Console 窗口，请选择**窗口** &gt; **常规** &gt; **控制台**。

1. 在 Timeline 窗口中，选择第 30 帧上的注释标记。
1. 在 Inspector 窗口中，启用**显示线条叠加**并修改**颜色**属性，将颜色叠加从白色更改为红色。

![](images/tl-custom-red-overlay.png)
_第 30 帧处的注释标记是用红线覆盖绘制的。_

<a name="marker-uss"></a>
## 使用 USS 自定义标记的外观

创建自定义标记时，它使用与默认 Signal Emitter 标记相同的图像。这使得很难在视觉上区分自定义标记和默认标记。

在此工作流程中，注释标记使用与默认 Signal Emitter 标记相同的图像。要更改注释标记的外观，可以使用 Unity 样式表 (USS)。

在创建 USS 文件之前，用户应该有 Notes 标记的每个状态的图像。此工作流使用三种状态：折叠、展开和选择。下表提供了每个 Notes 标记状态的图像：

| **图像/状态**| **描述**|
| :-------------------- | :----------------------- |
| ![](images/notes_collapsed.png)</br> 折叠 |当注释标记折叠时，会显示 `notes_collapsed.png` 图像。 |
| ![](images/notes_expanded.png)</br> 扩展 |当注释标记展开但未选择时，会显示 `notes_expanded.png` 图像。 |
| ![](images/notes_selected.png)</br>已选择 |当注释标记展开并选择时，会显示 `notes_selected.png` 图像。 |

要修改注释标记以使用这些图像，请按照下列步骤操作：

1. 将上表中的三个图像复制到 `Assets/Notes/Editor/Stylesheets/Resources` 文件夹中。
 这些图像必须位于 `Resources` 文件夹中才能被 USS 文件识别。

1. 在 Project 窗口中，单击鼠标右键 `Assets/Notes/Editor/Stylesheets` 路径中的 `Extensions` 文件夹，然后从上下文菜单中选择“**创建** &gt; **UI Toolkit** &gt; **样式表**”。
 在 `Extensions` 文件夹中创建 `NewUSSFile.uss`。
1. 将 `NewUSSFile` 文件重命名为 `common`。
 此 USS 文件必须命名为 `common.uss` 并且必须保存在 `Editor/Stylesheets/Extensions` 路径中才能被 Unity 识别。
1. 选择 `Extensions` 文件夹中的 `common` USS 文件，然后在 Inspector 窗口中选择 **Open**。
 `common.uss` 文件将打开并在[外部 script editor](https://docs.unity3d.com/Manual/Preferences.html#external-tools) 中进行编辑。
1. 在 script editor 中，将 `common.uss` 文件的内容替换为以下内容：

 ```css
    /* Custom USS stylesheet. */

    /* NotesMarker uses this style and image when marker is collapsed.*/
    .NotesStyle
    {
        width:16px;
        height:16px;
        background-image: resource("notes_collapsed");
    }

    /* NotesMarker uses this style and image when the marker is selected.*/
    .NotesStyle:hover:focus:checked
    {
        background-image: resource("notes_selected");
    }

    /* NotesMarker uses this style and image when the marker is not selected.*/
    .NotesStyle:checked
    {
        background-image: resource("notes_expanded");
    }
    ```
 USS 样式支持[伪状态](https://docs.unity3d.com/Manual/UIE-USS-Selectors.html)，类似于 CSS 中的[伪类](https://developer.mozilla.org/en-US/docs/Web/CSS/Pseudo-classes)。Timeline 标记使用伪状态来根据标记是否折叠、展开或选择来设置其图像：
 * 折叠：无伪状态
 * 扩展：`checked` 伪状态
 * 选定：组合 `hover:focus:checked` 伪状态

 `common.uss` 文件定义了浅色和深色的 USS 样式 [编辑器主题](https://docs.unity3d.com/Manual/Preferences.html#external-tools)。

 如果要为 Unity 浅色和深色主题定义特定样式，请在 `common.uss` 文件所在的同一文件夹中添加 `light.uss` 和 `dark.uss` 样式表。这些 USS 文件中定义的样式将覆盖 `common.uss` 文件中的样式。

1. 要将注释标记与自定义 `NotesStyle` 样式关联，请将 `CustomStyle` 属性添加到 `NotesMaker` 脚本中。在类定义之前将属性添加到脚本中：

 ```cs
    ...
    [CustomStyle("NotesStyle")]
    public class NotesMarker : Marker
    {
    ...
    }
    ```

1. Save `NotesMarker` 脚本，切换到 Unity 编辑器，并更正所有错误或警告。
 错误和警告将写入 Console 窗口。要查看 Console 窗口，请选择**窗口** &gt; **常规** &gt; **控制台**。

1. 更正并重新编译脚本后，每个 Notes 标记的外观会根据标记是否被选中、未选中或折叠而发生变化：

 ![](images/tl-custom-states.png)
 **(A)** 选择第 30 帧处的注释标记。**(B)** 第 60 帧处的注释标记未被选择。**(C)** 动画轨道上第 90 帧和第 150 帧的注释标记已折叠。

<a name="marker-overlay"></a>
## 添加标记覆盖

此时，在工作流程中，注释标记使用自定义图像，并在启用“显示线叠加”属性时使用“颜色”属性。禁用“显示线叠加”时，不会使用“颜色”属性。

要使用“颜色”属性向所有状态下的“注释”标记添加颜色，请展开“显示线叠加”属性的条件语句以包含绘制标记叠加方法。此方法根据注释标记的大小绘制覆盖层。

为此，请按照下列步骤操作：

1. 选择 `Assets/Notes/Editor` 文件夹中的 `NotesMarkerEditor` 脚本，然后在 Inspector 窗口中选择 **Open**。
 该脚本将打开并在其[外部 script editor](https://docs.unity3d.com/Manual/Preferences.html#external-tools) 中进行编辑。

1. 在 `NotesMarkerEditor` 脚本中，展开 `if` 语句以包含 `else` 语句，该语句调用名为 `DrawMarkerOverlay` 的新函数：

 ```cs
    // If NotesMarker, check if Show Line Overlay is true
    if (notes.showLineOverlay)
    {
        DrawLineOverlay(notes.color, region); // if Show Line Overlay is true, draw vertical line
    }
    else // If NotesMarker and Show Line Overlay is false, draw marker overlay
    {
        DrawMarkerOverlay(notes.color, region, uiState);
    }
    ```
 如果标记是 `NotesMarker` 并且 `notes.showLineOverlay` 属性为 false，则 `DrawOverlay` 方法将调用 `DrawMarkerOverlay` 函数。 `DrawMarkerOverlay` 函数与 `DrawLineOverlay` 类似，只是包含一个附加参数来检查 Notes 标记的 UI 状态。

1. 在 `NotesMarkerEditor` 脚本中，在 `DrawLineOverlay` 函数之后，添加新的 `DrawMarkerOverlay` 函数：

 ```cs
    static void DrawMarkerOverlay(Color color, MarkerOverlayRegion region, MarkerUIStates state)
    {
        // By default, set the height to the markerRegion's height
        float markerHeight = region.markerRegion.height;

        // If marker is collapsed, set the height to 2/3 the markerRegion's height
        if (state.HasFlag(MarkerUIStates.Collapsed))
        {
            markerHeight = region.markerRegion.height / 1.5f;
        }

        // Calculate a rectangle that uses the marker region and variable markerHeight
        Rect overlayMarkerRect = new Rect(region.markerRegion.x,
            region.markerRegion.y,
            region.markerRegion.width,
            markerHeight);

        Color overlayMarkerColor = new Color(color.r, color.g, color.b, color.a * k_OverlayAlpha);
        EditorGUI.DrawRect(overlayMarkerRect, overlayMarkerColor);
    }
    ```

 `DrawMarkerOverlay` 函数根据 `notes.color` 属性和 [MarkerOverlayRegion](xref:UnityEditor.Timeline.MarkerOverlayRegion).该函数使用 `markerRegion` 区域和 UI 状态来计算叠加层的大小。

 例如，如果注释标记已折叠 (`state.HasFlag(MarkerUIStates.Collapsed)`)，则矩形将设置为标记区域高度的三分之二。这与 `notes_collapsed.png` 文件的高度相匹配。当注释标记未折叠时，标记覆盖将使用注释标记的完整高度。

1. Save `NotesMarkerEditor` 脚本，切换到 Unity 编辑器，并更正所有错误或警告。
 错误和警告将写入 Console 窗口。要查看 Console 窗口，请选择**窗口** &gt; **常规** &gt; **控制台**。

1. 更正并重新编译脚本后，将使用其 Color 属性绘制每个 Notes 标记。例如，如果

 ![](images/tl-custom-colors.png)
 **(A)** 第 30 帧处的注释标记为红色。**(B)** 第 60 帧处的注释标记为绿色。**(C)** 动画轨道上第 90 帧和第 150 帧的注释标记已折叠并呈蓝色。

<a name="tooltip"></a>
## 覆盖默认的工具提示

工具提示是当将光标悬停在界面元素（例如属性名称、按钮或选项）上时显示的简短的两句话或三句话描述。

如果将光标悬停在默认 Timeline 标记上，工具提示将显示其信号资源的名称。由于自定义注释标记不会发出信号，因此当将鼠标悬停在注释标记上时，不会显示任何内容。

可以重写 `NotesMarkerEditor` 脚本中的 `MarkerDrawOptions` 函数，以使用工具提示显示注释标记的标题。为此，请按照下列步骤操作：

1. 在 Project 窗口中，选择 `Assets/Notes/Editor` 文件夹中的 `NotesMarkerEditor` 脚本，然后在 Inspector 窗口中选择 **Open**。
 该脚本将打开并在[外部 script editor](https://docs.unity3d.com/Manual/Preferences.html#external-tools) 中进行编辑。

1. 通过在 `const float k_OverlayAlpha = 0.5f` 赋值后插入以下代码片段来重写 `GetMarkerOptions` 方法：
 ```cs
    // Use MarkerDrawOptions to override the marker's tooltip if the marker is of type NotesMarker.
    public override MarkerDrawOptions GetMarkerOptions(IMarker marker)
    {
        // Check if marker is not NotesMarker and assign it to notes
        if (marker is not NotesMarker notes)
        {
            return base.GetMarkerOptions(marker); // If not, return with no tooltip override
        }

        return new MarkerDrawOptions { tooltip = notes.title }; // If NotesMarker, replace tooltip with contents of notes.title
    }
    ```
 [GetMarkerOptions](xref:UnityEditor.Timeline.MarkerEditor#UnityEditor_Timeline_MarkerEditor_GetMarkerOptions_UnityEngine_Timeline_IMarker_) 方法通过 MarkerEditor 类提供有关标记的信息。

1. Save `NotesMarkerEditor` 脚本，切换到 Unity 编辑器，并更正所有错误或警告。
 错误和警告将写入 Console 窗口。要查看 Console 窗口，请选择**窗口** &gt; **常规** &gt; **控制台**。

1. 更正并重新编译脚本后，当将鼠标悬停在 Notes 标记上时，Notes 标记的标题将显示为工具提示。
 默认情况下，每个注释标记工具提示显示“空”。可以更改 `NotesMarker` 脚本中的默认标题。工具提示还显示折叠的注释标记。

<a name="fullsrc"></a>
## 检查其脚本

本主题提供用户在此工作流程中创建和修改的完整脚本。使用这些列表来确保用户已正确输入和编辑以下脚本：

* [注释标记脚本](#allnotesmarker)。
* [NotesMarkerEditor 脚本](#allnotesmarkereditor)。

使用这些清单可以确保其

<a name="allnotesmarker"></a>
### `NotesMarker` 脚本

完整的 `NotesMarker.`cs 脚本：
```cs
using System.ComponentModel;
using UnityEngine;
using UnityEngine.Timeline;

[CustomStyle("NotesStyle")]
public class NotesMarker : Marker
{
  public string title = "empty";
  public Color color = new Color(1.0f, 1.0f, 1.0f, 0.5f);
  public bool showLineOverlay = false;
  [TextArea(10, 15)] public string note;
}
```


<a name="allnotesmarkereditor"></a>
### `NotesMarkerEditor` 脚本

完整的 `NotesMarkerEditor.cs` 文件：
```cs
using System;
using UnityEditor;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Timeline;

// Editor used by the Timeline window to customize the appearance of a NotesMarker

[CustomTimelineEditor(typeof(NotesMarker))]
public class NotesMarkerEditor : MarkerEditor
{
    // Set a constant for the transparency of overlays
    const float k_OverlayAlpha = 0.5f;

    // Use MarkerDrawOptions to override the marker's tooltip if the marker is of type NotesMarker.
    public override MarkerDrawOptions GetMarkerOptions(IMarker marker)
    {
        // Check if marker is not NotesMarker and assign it to notes
        if (marker is not NotesMarker notes)
        {
            return base.GetMarkerOptions(marker); // If not, return with no tooltip override
        }

        return new MarkerDrawOptions { tooltip = notes.title }; // If NotesMarker, replace tooltip with contents of notes.title
    }

    // Override this method to draw a vertical line over the Timeline window's contents.
    public override void DrawOverlay(IMarker marker, MarkerUIStates uiState, MarkerOverlayRegion region)
    {
        // Check if marker is not NotesMarker. Set notes as local variable.
        if (marker is not NotesMarker notes)
        {
            return; // If not, return without drawing an overlay
        }

        // If NotesMarker, check if Show Line Overlay property is true
        if (notes.showLineOverlay)
        {
            DrawLineOverlay(notes.color, region); // if Show Line Overlay is true, call function to draw vertical line
        }
        else // If NotesMarker and Show Line Overlay is false, draw marker overlay
        {
            DrawMarkerOverlay(notes.color, region, uiState);
        }
    }

    static void DrawLineOverlay(Color color, MarkerOverlayRegion region)
    {
        // Calculate a rectangle that uses the full timeline region's height and marker width
        Rect overlayLineRect = new Rect(region.markerRegion.x,
            region.timelineRegion.y,
            region.markerRegion.width,
            region.timelineRegion.height);

        // Set the color with an extra alpha value adjustment, then draw the rectangle
        Color overlayLineColor = new Color(color.r, color.g, color.b, color.a * k_OverlayAlpha);
        EditorGUI.DrawRect(overlayLineRect, overlayLineColor);
    }
    static void DrawMarkerOverlay(Color color, MarkerOverlayRegion region, MarkerUIStates state)
    {
        // By default, set the height to the markerRegion's height
        float markerHeight = region.markerRegion.height;

        // If marker is collapsed, set the height to 2/3 the markerRegion's height
        if (state.HasFlag(MarkerUIStates.Collapsed))
        {
            markerHeight = region.markerRegion.height / 1.5f;
        }

        // Calculate a rectangle that uses the marker region and variable markerHeight
        Rect overlayMarkerRect = new Rect(region.markerRegion.x,
            region.markerRegion.y,
            region.markerRegion.width,
            markerHeight);

        Color overlayMarkerColor = new Color(color.r, color.g, color.b, color.a * k_OverlayAlpha);
        EditorGUI.DrawRect(overlayMarkerRect, overlayMarkerColor);
    }
}
```

<a name="more"></a>
## 添加更多功能

注释标记已完成，但可以继续添加功能。以下是一些建议：

- 在[添加标记覆盖](#marker-overlay) 步骤中，用户为注释标记绘制彩色覆盖。这会更改注释标记的背景颜色，但不会使用颜色绘制图像。为此，可以将每个标记图像加载为 2D 纹理，并使用标记的颜色绘制这些图像。有关如何加载 2D 纹理并使用特定颜色绘制它们的更多信息，请参阅[自定义注释标记示例](samp-custom-samples.md#annosamp)。
- 在[使用 USS](#marker-uss)自定义标记的外观步骤中，用户使用 `common.uss` 文件来定义浅色和深色的 USS 样式[编辑器主题](https://docs.unity3d.com/Manual/Preferences.html#external-tools)。要定义浅色和深色主题的特定样式，可以创建名为 `light.uss` 和 `dark.uss` 的 USS 文件。这些文件如果与 `common.uss` 位于同一路径，则会覆盖具有相同名称和伪状态的样式。
