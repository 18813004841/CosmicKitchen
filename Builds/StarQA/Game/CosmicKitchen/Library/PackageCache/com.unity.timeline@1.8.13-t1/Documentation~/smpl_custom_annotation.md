# Annotation marker 示例

Annotation 示例提供一个 marker，可用作 timeline 的书签。

![Annotation](images/smpl_annotation.png)

Annotation 上可用的选项如下：

| 字段 | 描述 |
| --- | --- |
| Title | annotation 的标题。鼠标悬停在 annotation 上时，它会显示为工具提示。|
| Color | annotation 在 Timeline 窗口中的颜色。|
| Show line overlay | 使用此选项可显示一条跨越 Timeline 窗口全高的垂直线。|

## 自定义 marker 工作流示例

此示例将演示如何：

* 创建自定义 marker；
* 使用 `MarkerEditor` 自定义 marker；
* 使用自定义 USS 样式绘制 marker；
* 使用 `Actions` 添加额外命令；

### 1. 创建 annotation marker

Marker 是可添加到 Timeline Asset 的项，用于表示时间点。
Markers 也具有专门类型，就像 clips 一样（激活片段、音频片段、动画片段等）。

要添加新的 marker 类型，我们只需创建一个继承 `Marker` 的类：

``` c#
public class AnnotationMarker : UnityEngine.Timeline.Marker {}
```

现在可以将此自定义 marker 添加到任何 track 或 timeline marker area：

![添加到 timeline 的新 marker](images/smpl_annotation_newMarker.png)

我们可以向 annotation 添加标题、描述和颜色：

``` c#
public class AnnotationMarker : Marker
{
    public string title;
    public Color color;
    public string description;
    public bool showLineOverlay;
}
```

Annotation marker 本身现在已经完成。但自定义工作还没有结束。Timeline 提供许多自定义能力。

## 2. 自定义 marker 的外观

可以使用 USS 样式或 `MarkerEditor` 自定义 marker 的外观。两种路径各有优缺点。

### 自定义 USS 样式

Marker 可以使用 USS 样式指定其外观。有关如何创建自定义 USS 样式的更多信息，请参阅[如何定义自定义 USS 样式](uss_styles.md)。

[CustomStyle](xref:UnityEngine.Timeline.CustomStyleAttribute) attribute 可用于为给定 marker 指定样式：

``` c#
[CustomStyle("AnnotationStyle")]
public class AnnotationMarker : Marker
{
    //...
}
```

`AnnotationStyle` 在 USS 样式表中定义，并会在 marker 显示在屏幕上时使用：

![Custom style](images/smpl_annotation_customStyle.png)

如果所需外观比较简单（例如只使用纹理图标），USS 样式很有用。对于更复杂的内容（例如动态更改 marker 的颜色），则需要 `MarkerEditor`。

### 自定义编辑器

`MarkerEditor` 可用于在编辑器中增强 marker 的能力。它的工作方式类似于自定义 [Inspector](https://docs.unity3d.com/ScriptReference/CustomEditor.html)；[CustomTimelineEditor attribute](xref:UnityEditor.Timeline.CustomTimelineEditorAttribute) 用于告诉 Timeline，应将某个 [MarkerEditor](xref:UnityEditor.Timeline.MarkerEditor) 类关联到给定 marker。

``` c#
[CustomTimelineEditor(typeof(AnnotationMarker))]
public class AnnotationMarkerEditor : MarkerEditor
{
   //...
}
```

#### Marker 信息

`MarkerEditor` 允许我们通过重写 [GetMarkerOptions](xref:UnityEditor.Timeline.MarkerEditor#UnityEditor_Timeline_MarkerEditor_GetMarkerOptions_UnityEngine_Timeline_IMarker_) 方法来提供 marker 信息。

``` c#
public override MarkerDrawOptions GetMarkerOptions(IMarker marker)
{
   var annotation = marker as AnnotationMarker;
   if (annotation != null)
   {
      return new MarkerDrawOptions { tooltip = annotation.title };
   }
   return base.GetMarkerOptions(marker);
}
```

这里，`Annotation` 的工具提示被设置为使用 annotation 的 `title` 变量。

![Marker 工具提示](images/smpl_annotation_markerTooltip.png)

[MarkerDrawOptions](xref:UnityEditor.Timeline.MarkerDrawOptions) 也可以设置 marker 上的 error text；如果某个变量设置不正确并需要注意，这会很有用。

#### 叠加层

可以通过重写 [DrawOverlay](xref:UnityEditor.Timeline.MarkerEditor#UnityEditor_Timeline_MarkerEditor_DrawOverlay_UnityEngine_Timeline_IMarker_UnityEditor_Timeline_MarkerUIStates_UnityEditor_Timeline_MarkerOverlayRegion_) 方法，在 marker 顶部绘制叠加层：

``` c#
public override void DrawOverlay(IMarker marker, MarkerUIStates uiState, MarkerOverlayRegion region)
{
    var annotation = marker as AnnotationMarker;
    if (annotation != null)
    {
        //Draw overlay code...
    }
}
```

叠加层会绘制在 marker 顶部；[USS 样式](uss_styles.md) 会先绘制，然后调用 `DrawOverlay`。对于 `Annotation`，我们可以使用 `DrawOverlay` 更改 marker 的颜色，并绘制一条跨越整个 Timeline 窗口高度的线。为此，可以使用 `region` 中给出的信息。除了可见时间范围，[MarkerOverlayRegion](xref:UnityEditor.Timeline.MarkerOverlayRegion) 还提供两个矩形，用于确定绘制位置：

* `markerRegion`

`markerRegion` 是包围 marker 的矩形。这对于直接在 marker 本身上绘制内容很有用。对于 `Annotation`，此矩形用于绘制颜色叠加层。

![Marker region](images/smpl_annotation_markerOverlayRegion.png)

* `timelineRegion`

`timelineRegion` 是包围 timeline 窗口中 clips 和 markers 区域的矩形。这对于在 marker 区域之外绘制内容很有用，例如 `Annotation` 的线叠加。

![Timeline region](images/smpl_annotation_timelineOverlayRegion.png)

``` c#
const float k_LineOverlayWidth = 6.0f;
float markerRegionCenter = markerRegion.xMin + (markerRegion.width - k_LineOverlayWidth) / 2.0f;
Rect lineRect = new Rect(markerRegionCenter,
    timelineRegion.y,
    k_LineOverlayWidth,
    timelineRegion.height);
```

## 3. 创建自定义 Actions

### Timeline Action

Actions 可用于向 Timeline 的上下文菜单添加新的菜单项。对于 Annotation，我们希望向所有上下文菜单添加一个可用菜单项，用于使用 clipboard 的内容创建 `Annotation`。为此，需要 [TimelineAction](xref:UnityEditor.Timeline.Actions.TimelineAction)，以及 [MenuEntry attribute](xref:UnityEditor.Timeline.Actions.MenuEntryAttribute)。

``` c#
[MenuEntry("Create Annotation from clipboard contents")]
public class CreateAnnotationFromClipboardContents : TimelineAction
{
    //...
}
```

`MenuEntry` 会让 Timeline 知道此 action 可添加到上下文菜单中。继承自 `TimelineAction` 的类需要 Override 两个方法：`Execute` 和 `Validate`。

#### Validate

`Validate` 用于指定 action 的前提条件是否满足。对于 `CreateAnnotationFromClipboardContents`，只有 clipboard 中确实有内容时，该 action 才有效。`ActionValidity` 用于描述 action 的有效性状态：

``` c#
public override ActionValidity Validate(ActionContext context)
{
    if (!markers.All(marker => marker is AnnotationMarker))
        return ActionValidity.NotApplicable;

    string buffer = EditorGUIUtility.systemCopyBuffer;
    return buffer.Length == 0 ?  ActionValidity.Invalid : ActionValidity.Valid;
}
```

* `ActionValidity.Valid`：action 可以执行。
* `ActionValidity.Invalid`：在当前 context 下 action 不能执行，并会在上下文菜单中显示为灰色。
* `ActionValidity.NotApplicable`：action 不适用于当前 context，并且不会显示在菜单中。

#### Execute

`Execute` 应运行执行 action 目的所需的代码。

``` c#
 public override bool Execute(ActionContext context)
{
    string buffer = EditorGUIUtility.systemCopyBuffer;
    TrackAsset track = context.tracks.FirstOrDefault();

    if (buffer.Length != 0)
    {
        // Create the new annotation and add it to the track
        //...
        return true;
    }

    return false;
}
```

返回值应指定执行是否成功。

### Marker Action

也可以编写只应用于 markers，而不是所有 Timeline items 的自定义 actions。这就是 `MarkerEditor` 类的用途。它的工作方式与 `TimelineAction` 类似，只是 action 应用于 markers 列表。

也可以为 action 分配快捷键。需要一个带有 `TimelineShortcut` attribute 的静态方法。`Invoker` 可用于轻松执行给定 action：

``` c#
[TimelineShortcut("Replace annotation description with clipboard", KeyCode.G)]
public static void InvokeAction()
{
    Invoker.InvokeWithSelectedMarkers<ReplaceAnnotationDescriptionAction>();
}
```

## 备注

## 运行时注意事项

`AnnotationMarker` 在运行时可用；例如，可以使用 `TrackAsset.GetMarkers()` 查询它。但是，`AnnotationMarkerEditor` 和自定义 actions 在运行时不可用，因为它依赖不属于运行时程序集的类。
