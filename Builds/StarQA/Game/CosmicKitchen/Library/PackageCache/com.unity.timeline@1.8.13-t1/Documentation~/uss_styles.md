# 定义自定义 USS 样式

定义 USS 样式的第一步是创建新的样式表。样式表可用于扩展 Editor 的视觉外观。
可以通过在 Editor 文件夹内的 `StyleSheets/Extensions` 文件夹层级中添加名为 `common.uss` 的文件来完成。
例如，以下位置都是有效的：

``` txt
Assets/Editor/Stylesheets/Extensions/common.uss
Assets/Editor/MyFolder/Stylesheets/Extensions/common.uss
Assets/Editor/MyFolder1/MyFolder2/Stylesheets/Extensions/common.uss
```

USS 文件（Unity Style Sheet）使用 [CSS 类语法来描述新样式](https://docs.unity3d.com/Manual/UIE-USS.html)。下面是一个示例：

``` css
myStyle
{
    width:18px;
    height:18px;
    background-image: resource("Assets/Editor/icon.png");
}
```

在此样式中，我们指定要使用自定义图标以及大小属性。USS 样式也支持 [伪状态](https://docs.unity3d.com/Manual/UIE-USS-Selectors.html)，其工作方式类似于 [CSS 中的伪类](https://developer.mozilla.org/en-US/docs/Web/CSS/Pseudo-classes)。Timeline marker 支持以下伪状态：

- Collapsed: `.myStyle`
- Normal: `.myStyle:checked`
- Selected: `.myStyle:hover:focus:checked`

USS 样式表也支持 Unity 的 light 和 dark 主题。名为 `dark.uss` 和 `light.uss` 的文件中的样式会作为 `common.uss` 中样式的覆盖使用。例如：

- `common.uss`

``` css
myStyle
{
   width:18px;
   height:18px;
   color: rgb(125, 125, 125);
}
```

- `dark.uss`

``` css
myStyle
{
   color: rgb(0, 0, 0);
   background-image: resource("icon_dark.png");
}
```

- `light.uss`

``` css
myStyle
{
   color: rgb(255, 255, 255);
   background-image: resource("icon_light.png");
}
```

在 dark 主题中，`myStyle` 会解析为：

``` css
myStyle
{
   width:18px;
   height:18px;
   color: rgb(0, 0, 0);
   background-image: resource("icon_dark.png");
}
```

在 light 主题中：

``` css
myStyle
{
   width:18px;
   height:18px;
   color: rgb(255, 255, 255);
   background-image: resource("icon_light.png");
}
```
