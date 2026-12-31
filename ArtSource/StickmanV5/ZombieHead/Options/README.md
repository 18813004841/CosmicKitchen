# 火柴人模型接入

打开 Assets/Scenes/ZombiePreview.scene，每组依次展示原色、虚空、水、极光、森林、金、火、土。运行后点击一组单独查看，再点击或按 Esc 返回总览。左右方向键切换组，S 查看下一组，空格切换待机、移动、挥爪。该场景供编辑器预览，保留现有避难所启动流程。

## 运行时

```csharp
var actor = StickmanModel.Spawn(StickmanType.Ember, feetWorldPosition, Quaternion.identity,
    size: 1.2f, tint: new Color(1f, .8f, .7f), style: StickmanSkin.Style.Sunlight);
actor.Skin = StickmanSkin.Style.Water;
actor.Configure(StickmanModel.Load(StickmanType.Moss)); // 复用同一角色，重置为该款默认值
actor.Size = 1.5f; // 绝对缩放
```

模型配置位于 Assets/Configs/Resources/Stickmen。Spawn 的 size 乘配置中的 scale，tint 乘原色，白色保持与身体统一的默认底色，眼睛、缝线、裂纹等细节单独着色。六款默认使用原色和僵尸动作，Hero 使用原始网格与正常动作。每个配置独立引用公用预制体和自己的头。手动摆放时拖入 Assets/Prefabs/Heroes/Stickman.prefab，在 Stickman Skin 面板选择类型，再改材质、大小和染色。配置默认值在创建或重新 Configure 时读取，场景内已摆放的实例保留覆盖值。

根节点位置为脚底在水平地面的世界坐标，父物体保持直立和单位缩放。地形高度由调用方提供。LateUpdate 根据双脚局部鞋底顶点的最低点修正骨架高度，保留奔跑腾空。没有坡地 IK。头部跟随 Head/Head Socket，原角色保持单网格，切换后使用 Body 加头部网格。材质与覆层按 Style 顺序在预制体绑定，虚空（沿用 Phantom 编号 1）、水、极光（沿用 Sunlight 编号 3）、森林、金（Gold）、火（Fire）、土（Earth）启用 Element FX。实例染色与头部位置通过 MaterialPropertyBlock 传入。

## 模型与来源

| 类型 | 名称 | 默认倍率 | 头部三角面 | 来源 |
|---|---|---:|---:|---|
| Block | 方块僵尸 | 1 | 1602 | [Quaternius CC0](https://poly.pizza/m/JoBvxIUpZP) |
| Hollow | 空眼幽骨 | 0.96 | 1129 | [Quaternius CC0](https://poly.pizza/m/TX8r9WBXpe) |
| Fang | 裂齿骷髅 | 1.08 | 3132 | [Quaternius CC0](https://poly.pizza/m/VGtSTNRf2O) |
| Moss | 缝线独眼 | 0.94 | 1936 | study.py |
| Ember | 熔裂感染 | 1.11 | 2680 | study.py |
| Linen | 绷带亡灵 | 1 | 3944 | study.py |

## 重新生成与验证

在团结引擎 1.11.1 的独立工程副本中保留相关 Assets 及 meta 和 ProjectSettings。将本目录 HeadBuild.cs 放进副本 Assets/Editor。创建副本根目录下的 Heads 文件夹。用 Blender 5.3 打开 ArtSource/StickmanV5/StickmanMobile.blend，命令行用 -b 和 -P 指定本目录 export_heads.py，后接 -- 和 Heads 文件夹绝对路径。随后在团结引擎副本运行 -batchmode -force-d3d11 -quit -executeMethod HeadBuild.Build。该命令会重建网格、预制体插槽和 ZombiePreview 中的角色，并更新 ElementPreview 的七款元素材质。仅回归测试可以使用 HeadBuild.Verify。输出放在副本 Heads 目录，包含 56 张近照、MonsterGallery.png、Portrait.png、Focused.png 、EmberStyles.png、MossStyles.png 和 GoldFireEarth.png。测试在编辑器采样动画，不包含微信设备性能测试。
## 默认僵尸皮肤

StickmanModel.defaultMaterial 只在 Original 下启用。Hero 仍使用 StickmanMobile。六款僵尸共用 Heads/ZombiePaint.mat 和 256×256 的 Wear.png，通过属性块传入模型编号与染色。Body.asset 的 TEXCOORD1 存放绑定姿态坐标。重建身体时需要保留该通道。Fang 的 defaultHead 额外包含两枚内眼，直接合在 FangPaint.asset 中。切换到元素材质时使用普通头部。Ember 的默认外观为土黄色干裂皮肤，保留已有枚举和文件名以兼容旧数据。

已装有这套脚本、着色器和原始头部的独立工程副本，可用 HeadBuild.UpdateSkins 生成默认材质、补齐身体坐标并更新 ZombiePreview 的原色角色。Wear.png 已存在时保留。HeadBuild.Verify 检查材质、头部切换和脚底位置。ZombieDefaults.png 是六款实际渲染图。

