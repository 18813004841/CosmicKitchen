# Kitchen Rig

使用本机 Node.js 24，无需 npm 安装。在 Game/CosmicKitchen 下运行。

1. 将角色的独立透明 PNG 与 source.json 放入 Assets/KitchenRigs/角色名/，参照 Orbit。角色名、图片名、动作名、插槽名和骨骼名使用英文字母或下划线开头，可含数字和短横线。
2. 执行 node Tools/KitchenRig.mjs Orbit，将 Orbit 换成目标角色名。命令重建 model.rig.json 和 Tools/角色名.html。不要直接编辑生成文件。--demo 会覆盖 Orbit 示例源文件和图片。
3. 双击 HTML 离线预览。导出为 6 列 4 行的透明 PNG 图集，按行排列，每格 512×512，帧率为 24 除以动作时长（秒）。预览以根节点为原点，适合示例尺寸，大角色需调整模板缩放。
4. 团结引擎获得有效许可后，点击 Tools > Cosmic Kitchen > Build Kitchen Rigs，或在批处理模式调用 -executeMethod KitchenRig.Build。该命令重建每个角色目录中同名的 .anim 和 .prefab，使用原生 Animation 组件和每单位 100 像素。专用目录中不要放其他同名资源。第一段动画自动循环，切换示例可用 GetComponent<Animation>().Play("Wave")。

仅支持 Spine JSON 的基础子集，父骨骼在前，单皮肤、每槽固定一张居中图片、线性 rotate / translate / scale 轨道，首键时间为 0。未支持网格、权重、IK、切换附件、颜色和曲线等，超出范围的字段可能被忽略。使用自有或已授权素材。无需 Spine 编辑器或运行库，不生成 .spine 文件。
