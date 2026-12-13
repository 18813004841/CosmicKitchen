# Transform Tween Track 示例

此 track 可用于两个点之间的简单变换移动。

## 用法

此 track 可用于简单变换移动。所有平移都以直线发生，但速度可通过动画曲线控制。Tween track 会绑定到希望移动的场景中的 `Transform`。

| 字段 | 描述 |
| ---- | --- |
| Start Location | 这是对场景中 Transform 的引用，用于标记 playable 开始时移动 Transform 的位置和/或旋转。如果留空，则会使用 playable 开始时移动 Transform 的位置/旋转。|
| End Location | 这是对场景中 Transform 的引用，用于标记 playable 结束时移动 Transform 的位置和/或旋转。|
| Tween Position | Transform 的位置是否应更改。|
| Tween Rotation | Transform 的旋转是否应更改。|

## 自定义片段工作流示例

此示例将演示如何：

* 创建自定义 clip、track 和混合器；
* 使用 PlayableGraph API 为对象的 transform 制作动画；
* 使用 `ClipEditor` 自定义 clip；

### 1. 自定义片段

当 Timeline 开始播放时，会创建名为 `Playable` 的节点。它们组织在名为 `PlayableGraph` 的树状结构中。每一帧，Timeline 都会采样此图，以读取并混合多个数据源（动画、音频等）。

创建自定义 clip 的第一步是定义新的 `PlayableBehaviour`，它将被添加到图。它需要存储实现 transform tween 所需的数据：

``` c#
public class TweenBehaviour : PlayableBehaviour
{
    public Transform startLocation;
    public Transform endLocation;

    public bool shouldTweenPosition;
    public bool shouldTweenRotation;

    public AnimationCurve curve;
}
```

`PlayableBehaviour` 的数据不会被序列化，并会在其父级图被销毁后丢失。要保存此数据，下一步是定义新的 `PlayableAsset`：

``` c#
[Serializable]
public class TweenClip : PlayableAsset
{
    public ExposedReference<Transform> startLocation;
    public ExposedReference<Transform> endLocation;

    public bool shouldTweenPosition = true;
    public bool shouldTweenRotation = true;

    public AnimationCurve curve;
    //...
}
```

_备注：_ clip 需要存储 start 和 end location。由于 asset 不能直接引用场景对象，因此不能直接存储 transform 对象。这就是使用 `ExposedReference<Transform>` 的原因。

`PlayableAsset` 的主要目的是构建 `PlayableBehaviour`。这通过 `CreatePlayable` 方法完成：

``` c#
public class TweenClip : PlayableAsset
{
    //...

    public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
    {
        // create a new TweenBehaviour
        ScriptPlayable<TweenBehaviour> playable = ScriptPlayable<TweenBehaviour>.Create(graph);
        TweenBehaviour tween = playable.GetBehaviour();

        // set the behaviour's data
        tween.startLocation = startLocation.Resolve(graph.GetResolver());
        tween.endLocation = endLocation.Resolve(graph.GetResolver());
        tween.curve = curve;
        tween.shouldTweenPosition = shouldTweenPosition;
        tween.shouldTweenRotation = shouldTweenRotation;

        return playable;
    }
}
```

`CreatePlayable` 会使用 `TweenClip` 的数据初始化新的 `TweenBehaviour`。

### 2. 自定义轨道

自定义 track 通过定义 [TrackAsset](xref:UnityEngine.Timeline.TrackAsset) subclass 创建。可以向 `TrackAsset` 添加以下 attributes：

* [TrackBindingType](xref:UnityEngine.Timeline.TrackBindingTypeAttribute)：定义应绑定到 track 的对象类型；
* [TrackClipType](xref:UnityEngine.Timeline.TrackClipTypeAttribute)：定义应关联到 track 的 clip 类型。

在此示例中，track 需要 `Transform` 对象 binding，并且只能接受类型为 `TweenClip` 的 clips，该类型已在步骤 1 中定义：

``` c#
[TrackBindingType(typeof(Transform))]
[TrackClipType(typeof(TweenClip))]
public class TweenTrack : TrackAsset
{
    // ...
}
```

数据设置已完成；现在可以将 `TweenTrack` 和 `TweenClip` 添加到 timeline，但是尚未实现 transform tween，为此需要 track 混合器。

### 3. 定义轨道混合器

要正确处理两个 clips 之间的混合或交叉淡化，需要 track 混合器。track 混合器是一个 `PlayableBehaviour`，可以访问所有 clips 数据，并将它们混合在一起。

#### 轨道混合器设置

默认情况下，当 track 添加到 timeline 时，会生成一个空 playable，并连接到每个 clip 的 playable。

例如，此 track：

![带默认 track 混合器的 track](images/smpl_tween_default_track.png)

会生成以下 playable 图：

![带默认 track 混合器的图](images/smpl_tween_default_graph.png)

* `Timeline`：此 playable 是 `root` playable；所有与 tracks 相关的 playables 都连接到此节点。
* `Playable`：此 playable 表示 track 混合器。由于未定义 track 混合器，因此会生成一个空对象。
* `TweenBehaviour`：此 playable 表示 clip。每个 clip 会生成一个。所有 clip playables 都连接到 track 混合器。

为了定义自定义 track 混合器，需要定义新的 `PlayableBehaviour`：

``` c#
public class TweenMixerBehaviour : PlayableBehaviour {}
```

然后，在 `TrackAsset` 中，可以使用 [CreateTrackMixer](xref:UnityEngine.Timeline.TrackAsset#UnityEngine_Timeline_TrackAsset_CreateTrackMixer_UnityEngine_Playables_PlayableGraph_UnityEngine_GameObject_System_Int32_) 方法指定自定义 track 混合器：

``` c#
public class TweenTrack : TrackAsset
{
    public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount)
    {
        return ScriptPlayable<TweenMixerBehaviour>.Create(graph, inputCount);
    }
}

```

现在 playable 图如下所示：

![带自定义 track 混合器的图](images/smpl_tween_custom_graph.png)

过去用于连接 clip playables 的空 playable 现在被 `TweenMixerBehaviour` 替换。

#### Transform Tween 实现

Transform tween 的实现位于 `TweenMixerBehaviour` 的 `ProcessFrame` 方法中。该实现的主要步骤如下：

* _初始化_：timeline 首次播放时，会获取 track binding 的 initial transform。如果 start 或 end transform 为 `null`，则会改用 initial transform。
* _获取 clip 行为和权重_：为了正确混合，混合器需要从其所有输入（clips）请求信息：

``` c#
// Iterate on all the playable's (mixer) inputs (ie each clip on the track)
int inputCount = playable.GetInputCount();
for (int i = 0; i < inputCount; i++)
{
    // get the input connected to the mixer
    Playable input = playable.GetInput(i);

    // get the weight of the connection
    float inputWeight = playable.GetInputWeight(i);

    // get the clip's behaviour
    TweenBehaviour tweenInput = GetTweenBehaviour(input);
}
```

* _计算并混合_：使用线性插值计算两点之间的变换。
* _应用结果_：计算完成后，变换会写入 track binding 对象：

``` c#
// Apply the final position and rotation values in the track binding
trackBinding.position = accumPosition + m_InitialPosition * (1.0f - totalPositionWeight);
trackBinding.rotation = accumRotation.Blend(m_InitialRotation, 1.0f - totalRotationWeight);

```

### 4. 自定义片段的外观

`ClipEditor` 可用于在编辑器中增强 clip 的能力。它的工作方式类似于自定义 [Inspector](https://docs.unity3d.com/ScriptReference/CustomEditor.html)；[CustomTimelineEditor attribute](xref:UnityEditor.Timeline.CustomTimelineEditorAttribute) 用于告诉 Timeline，应将某个 [ClipEditor](xref:UnityEditor.Timeline.ClipEditor) 类关联到给定 clip。

``` c#
[CustomTimelineEditor(typeof(TweenClip))]
public class TweenClipEditor : ClipEditor
{
   //...
}
```

可以使用 [DrawBackground](xref:UnityEditor.Timeline.ClipEditor#UnityEditor_Timeline_ClipEditor_DrawBackground_UnityEngine_Timeline_TimelineClip_UnityEditor_Timeline_ClipBackgroundRegion_) 方法自定义 clip 的外观：

``` c#
public override void DrawBackground(TimelineClip clip, ClipBackgroundRegion region)
{
    TweenClip asset = clip.asset as TweenClip;

    if (asset == null)
        return;

    // Drawing code here...
}
```

## 备注

* 只会使用 curve 中 (0,1) 之间的部分。
* Clip 结束时，绑定到 track 的对象会返回其原始位置。
