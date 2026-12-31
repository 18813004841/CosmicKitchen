# 手臂来源及适配

[Blender 官方 Human Base Meshes 1.4.1 下载](https://download.blender.org/demo/asset-bundles/human-base-meshes/human-base-meshes-bundle-v1.4.1.zip)

原包 human_base_meshes_bundle.blend 中的 Body Female - Stylized，网格 GEO-body_female_stylized。资产元数据标注作者 Julien Kaspar，许可 CC0。原 ZIP 的 SHA256 为 811F43ACCBB31A88266D932F8F5563B2D13586FCA0BA2693AAD1F5FE582B3515。

StudioArm.blend 保存从上臂到五指的单侧网格，已居中，保留自然下垂姿势、切缝和雕刻面组。肩口开放以便连接躯干。每侧 1420 个控制顶点、1408 个四边面。

构建时读取 StudioArm.json。该文件保存毫米坐标、四边面及面组、切缝、上臂至腕部的截面环。对独立 blend 的手工编辑不会自动同步到 JSON。

studio_fit.py 将原有截面转到 T 姿势，按共用骨架缩放臂长和围度，调整各指关节位置，平滑掌指过渡，镜像生成另一侧。cage.py 在肩部桥接 22 边开口。身体重新展开 UV，蒙皮每点最多四个骨骼影响，保留原项目握持和技能动画。
