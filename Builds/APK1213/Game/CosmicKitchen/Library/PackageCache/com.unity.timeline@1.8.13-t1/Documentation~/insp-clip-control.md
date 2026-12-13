# 控制片段属性

使用 Inspector 窗口更改控制片段的属性。 控制片段有两组属性：
- [共同属性](#ctrlcommon)
- [控制可播放资产属性](#ctrlplayable)

<a name="aboutctrlclips"></a>
## 关于控制片段

控制片段是一个特殊的片段，用于控制子 Timeline 实例、粒子系统、Prefab 实例或 ITimeControl 脚本。 控制片段控制的内容取决于用户创建控制片段的方式：
* 如果使用与 Timeline Asset 关联的 Playable Director 组件从 GameObject 创建控制片段，则控制片段控制子 Timeline 实例。如果 GameObject 是与许多 Timeline Asset 关联的其他 GameObject 的父级，则控制片段控制多个 Timeline 实例。
* 如果使用粒子系统组件从 GameObject 创建控制片段，则控制片段控制粒子系统。
* 如果从链接到 Prefab 的 GameObject 创建控制片段，则控制片段控制 Prefab 实例。
* 如果使用实现 ITimeControl 接口的脚本从 GameObject 创建控制片段，则控制片段控制 ITimeControl 脚本。

<a name="ctrlcommon"></a>
## 常用属性

控制片段的常见属性包括其名称和片段计时属性。并非所有常见属性都适用于所有类型的控制片段。

![](images/insp-clip-control-common.png)

_Inspector 窗口在 Timeline 窗口_ 中选择控制片段时

## 显示名称

控制片段的名称显示在 Timeline 窗口中。

## 片段计时属性

使用 **Clip Timing** 属性来定位和更改控制片段的持续时间。

大多数计时属性都以秒 (**s**) 和帧 (**f**) 表示。指定秒时，**片段计时**属性接受十进制值。指定框架时，​​属性仅接受整数值。例如，如果尝试在帧 (f) 字段中输入 12.5，则 Inspector 窗口会将该值设置为 12 帧。

根据[所选编辑模式](clip-overview.md)，更改控制片段的**开始**、**结束**或**持续时间**可能​​会插入或替换同一轨道上的片段。用户无法在控制片段之间创建混合。

|**属性：**|**描述：**|
|:---|:---|
|**开始**|控制片段启动时的帧或时间（以秒为单位）。更改开始会更改控制片段在 Timeline Asset。<br/> 轨道上的位置。更改开始也会影响结束。更改开始将结束设置为新的开始值加上持续时间。
|**结束**|控制片段结束时的帧或时间（以秒为单位）。<br/> 更改结束也会影响开始。更改结束将开始设置为新的结束值减去持续时间。
|**持续时间**|片段的持续时间（以帧或秒为单位）。<br/>更改持续时间也会影响结束。更改持续时间将结束设置为开始值加上新的持续时间。
|**片段入**|设置控制片段开始播放时的偏移量。 “片段输入”属性仅影响粒子系统和子 Timeline 实例。
|**速度倍增器**|影响控制片段播放速度的速度倍增器。该值必须大于 0。速度倍增属性仅影响粒子系统和子 Timeline 实例。

<a name="ctrlplayable"></a>
## 控制可播放资源属性

使用 Inspector 窗口更改控制片段的可播放资源属性。要查看控制片段的可播放资源属性，请在 Timeline 窗口中选择控制片段并在 Inspector 窗口中展开**控制可播放资源**。

![](images/insp-clip-control-playable.png)

_Inspector 窗口与所选控制片段_ 的**控制可播放资源**属性

### 源 GameObject

使用 **Source GameObject** 选择 GameObject 以及所选控制片段的粒子系统、子 Timeline 实例或 ITimeControl 脚本。更改 **Source GameObject** 会更改控制片段的控制内容。

### Prefab

使用 **Prefab** 选择当 Timeline 实例在播放模式下播放时要实例化的 Prefab。选择 Prefab 后，**源 GameObject** 属性的标签将更改为**父对象**。

在播放模式下，Prefab 被实例化为**父对象**的子对象。尽管 Prefab 是在 Timeline 实例开始时实例化的，但 Prefab 仅在控制片段期间激活。当控制片段结束时，Prefab 实例将被停用。

### 控制激活

启用**控制激活**以在控制片段播放时激活 **源 GameObject**。禁用此属性可在整个 Timeline 实例期间激活 **源 GameObject**。

**控制激活**属性仅影响控制子 Timeline 实例或粒子系统的控制片段。

### 回放后

启用**控制激活**后，使用 **Post Playback** 属性设置主 Timeline 停止播放时子 Timeline 实例的激活状态。**Post Playback** 属性仅影响子 Timeline 实例。

|**播放后状态**|**描述**|
|:---|:---|
|**Active**|子 Timeline 实例完成播放后激活源 GameObject。|
|**非活动**|在子 Timeline 实例完成播放后停用源 GameObject。|
|**恢复**|将源 GameObject 恢复到子 Timeline 实例开始播放之前的激活状态。

### 高级属性

使用“高级”属性根据控制片段是否控制 Playable Director、粒子系统或 ITimeControl 脚本来选择附加功能。高级属性并不适用于所有控制片段。

|**属性**|**描述**|
|:---|:---|
|**控制可播放导演**|如果源 GameObject 附加到 Playable Director 并且用户希望控制片段控制与此 Playable Director 关联的子 Timeline 实例，则启用此属性。
|**在片段末端**|将此属性与**控制可播放导演**结合使用可设置片段末尾受控 Playable Director 的状态。 <br/><br/>**停止导演**停止 Playable Director 并在片段结束时销毁 Playable Director 图，释放分配的资源。<br/><br/>**暂停导演**暂停 Playable Director 并重用 Playable Director 图，保留分配的资源。当控制轨道具有使用同一子 Timeline 实例的多个片段时，选择 **Pause Director** 可提高性能。
|**控制粒子系统**|当控制片段包含粒子系统时启用此属性。设置随机种子属性的值以创建独特的、可重复的效果。
|**控制 ITimeControl**|启用此属性可控制源 GameObject 上的 ITimeControl 脚本。要使用此功能，源 GameObject 必须具有实现 ITimeControl 接口的脚本。
|**控制子组件**|如果源 GameObject 具有带有 Playable Director、粒子系统或 ITimeControl 脚本的子组件 GameObject，并且用户希望控制片段控制此子组件。<br/><br/>例如，如果源 GameObject 是 GameObject，而 GameObject 是另一个具有粒子系统的 GameObject，则启用此属性以使控制片段控制子组件上的粒子系统 GameObject。|
