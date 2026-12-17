# 演示：从 3D 模型到切片软件中的 Full Spectrum

🌍 **[Français](DEMO.md)** · **[English](DEMO.en.md)**

示例：在一台只装了 4 卷耗材的 **Snapmaker U1** 上打印一棵圣诞树：**黑色、蓝色、红色和黄色**。
没有一卷是绿色或棕色的：这些颜色来自 **Full Spectrum**。

## 0. 打开模型

在 Windows 资源管理器中：**右键点击「Sapin de Noël」（圣诞树）文件 › 「Mr Duss dégradé complet FDM intégré au slicer」**（Windows 11：如有需要先点「显示更多选项」）。Mr Duss 会立即打开并显示这棵树。
在图片（JPEG、PNG……）上，右键菜单提供「Mr Duss dégradé complet FDM intégré au slicer : peinture 3D couleur / lithophanie」。

## 1. Mr Duss 给出配色建议

文件名叫「Sapin de Noël」：Mr Duss 认出这是一棵冷杉。它根据形状找出**树干**（底部较细的部分）、**树叶**和**树顶**。然后它给出「圣诞树」方案：绿色树叶、棕色树干、金色树顶。

接着它读取机器中装载的耗材，为每种颜色算出最接近的混色：

| 想要的颜色 | Mr Duss 算出的 Full Spectrum 混色 |
|---|---|
| 冷杉绿 | 60 % 蓝 + 40 % 黄 |
| 树干棕 | 40 % 黑 + 40 % 红 + 20 % 黄 |
| 金色 | 85 % 黄 + 15 % 红 |

![Mr Duss 的建议](demo/1-mr-duss-proposition.png)

## 2. 发送到 Snapmaker Orca

一键发送一个**可直接切片的项目**：
- 机器的 4 卷耗材；
- 「Color Mixing」（混色）部分中的混色；
- 用这些混色上好色的模型；
- 第二个打印板「Palette」（调色板），每种色调都有一个样块。

![在 Snapmaker Orca 中打开的项目](demo/2-snapmaker-orca-preparer.png)

## 3. 切片时出现 Full Spectrum

在预览中，切片软件逐层交替使用各卷耗材。蓝色和黄色组成树的绿色；黄色组成金色的边。从远处看，眼睛会把很薄的层（0.1 毫米）混合在一起。

本次测试：约 14 小时打印，151 克耗材，987 次换料。

![切片预览：交替的层](demo/3-snapmaker-orca-apercu.png)

## 总结

1. 在 Mr Duss 中打开 STL 或 3MF。
2. 选择一个方案，或手动上色。
3. 「发送到切片软件」：机器、耗材和混色都已设置好。
4. 切片，检查预览，打印。

这一切都可以离线完成，无需人工智能。
