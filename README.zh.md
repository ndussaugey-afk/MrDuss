# Mr Duss

适用于 Windows 的多色 3D 打印 3D 查看器和配色建议工具。

发布者：**Nicolas Dussaugey**。联系方式：mrduss.virtuel@gmail.com

🌍 **[Français](README.md)** · **[English](README.en.md)**

⬇️ **[下载并安装 Mr Duss（Windows）](https://github.com/ndussaugey-afk/MrDuss/releases/latest)** — 免费，0.6 MB：解压 zip，然后双击「1 - Installer Mr Duss」。无需管理员权限。

🎬 **[软件演示视频](Mr%20Duss%20-%20demo%20du%20logiciel.mp4)**（字幕：英文、法文、西班牙文、中文）· 🎞️ **[介绍视频](Mr%20Duss%20-%20demo%20video.mp4)**（[YouTube](https://youtu.be/ACCBCzna3cI)）· 📖 **[漫画](demo/Mr%20Duss%20-%20BD%20le%20secret%20du%20multicolore.png)** · ▶️ **[动画演示](Mr%20Duss%20-%20demo%20(double-clic).html)** · 🌍 **[简介 FR / EN / 中文](RESUMES.md)** · 🎨 **[一页介绍](Mr%20Duss%20-%20presentation.html)** · 👉 **[演示：从 3D 模型到切片软件中的 Full Spectrum](DEMO.zh.md)**

## ⭐ 最重要：把完整的 Full Spectrum 色域导入切片软件

1. 在 Monsieur Duss 中，选择你的机器和耗材，然后为你的物体选一个配色方案。
2. 按下红色的大按钮 **「Gamme Full Spectrum」**（Full Spectrum 色域）：你的耗材能混出的颜色会显示出来，带有色块预览。
3. 在左下角，按下**绿色**按钮（「把所有颜色发送到切片软件」）。
   它会把**上好色的物体和完整的 Full Spectrum 色域一起**导入你事先选好的切片软件
   （Snapmaker Orca、Anycubic Slicer Next、Flash Studio、OrcaSlicer……）。
4. 在切片软件中，色域会作为额外的耗材出现，而且颜色已经应用到 3D 物体上。
   3MF 格式最适合颜色；STL 也可以，因为上色是由 Monsieur Duss 完成的。
5. 在切片软件中，拿起**画笔**：你不再只有 4 种颜色，而是**色域中的所有颜色**，
   可以用来涂色、绘画和写字。非常方便！
6. 你也可以**在此之前，在 Monsieur Duss 里**完成：画笔功能可以涂色、绘画和写字。

主窗口中也有同样的发送功能：橙色按钮「带着所有 Full Spectrum 颜色发送到切片软件」。

> 🚧 **Monsieur Duss 仍在开发中。**
>
> 目前还不够理想的地方：把图片贴到物体上。
> 在 Monsieur Duss 的照片选项（「描摹照片」）中，可以把照片贴到物体上，
> 但贴上去的不是照片本身，而是**照片的颜色**。
> 要贴图片本身（标志、图案），请使用**贴纸模式**（画笔 › 贴纸）：
> **图片会直接贴在 3D 产品上**。像 Inkscape 一样的带手柄的框可以移动图片
> （图片始终贴在表面上）、拖动四角放大，以及旋转。
> 我每天都在进步。
>
> **谢谢各位创客。希望你们喜欢。让我们一起动手做！** — Monsieur Duss
>
> *使用的人工智能：Claude（Anthropic），也用了一点 Gemini（Google）。*

## Mr Duss 能做什么

- **查看 STL 和 3MF 模型**：双击、右键「Mr Duss dégradé complet FDM intégré au slicer」，资源管理器中显示缩略图。
- **根据物体给出合理的配色建议**：
  - 人物或半身像：皮肤、头发、眼睛（眼白和虹膜）、嘴唇、衣服、底座；
  - 冷杉：树干和树叶；
  - 汽车：车身、车窗、轮胎、轮毂；
  - 建筑、动物、花、浮雕板……
- **Full Spectrum**：通过混合已装载的耗材得到的色调，适用于每台打印机。
- **相近颜色**：模型（3D 彩色绘画、透光浮雕、已上色 3MF）或参考图片中的每种颜色，以及你的线材（单独或 Full Spectrum 混色）能做出的最接近颜色；Mr Duss 还会告诉你换哪一卷线材能更接近。
- **更精确的 3D 彩色绘画**：高 / 中 / 低分辨率，精细混色（照片清晰可辨），最终效果预览，可对比原图，最多 32 色，尺寸单位 mm、cm 或 m，可分成 1、2、4、6、8 或 9 块，以及黑色或白色的线条（可凸起）。
- **修饰图片**：手绘抠图，彩色 / 黑白 / 棕褐色 / 自选色调，最多可用 Full Spectrum 色域的全部色调，像矢量图一样的线条（从少到多），线条粗细单独设置（例如用于 T 恤）。
- **线材状态**：每个方案上，绿色 = 全部已装，黄色 = 只装了部分（需要装哪些、替换哪一卷），红色 = 未装。带框的选项：用我的线材估算的效果，或想要的真实颜色。
- **★ Mr Duss 特别选项**：打印时间、换头次数、颜色数量（带颜色条）、每卷线材所需用量、剩余量，以及打印过程中是否需要更换线材。
- **合适尺寸的标志**：以毫米输入标志宽度，或一键选择 2、5、10 厘米；在平板上，标志平铺投影，贴合整齐。
- **语言**：右上角 🌐 菜单，可选 Français / English / Español / 中文，下次启动时保留。
- **其他机器**：一键启动 xTool Studio（xTool M2、xTool O1 Omni）；按机器的精确尺寸导出到激光和彩色打印机（xTool M2、xTool O1 Omni…），SVG（图像、切割轮廓、雕刻线条）或 300 dpi PNG；可保存你的机器。
- **RFID 耗材库存**：所有品牌的真实库存（剩余克数），用 USB NFC 读卡器读写标签（OpenSpool 格式），从手机导入（CSV / JSON），一键装入打印机。
- **含税或不含税的成本**（“Mr Duss 商业选项”）：绿色表示良好，红色表示可改进（耗材、电费、时薪、利润）；表格列出不含税价、增值税、含税价、社保费和收益；你的时间可按小时、分钟、秒和天填写；含税价格，以及按你的身份计算的含增值税（需申报）或不含增值税（无需申报）利润。"尺寸与成本"框可以像窗口一样移动、最小化和放大。
- **更换打印机不丢失图像**：擦拭塔总是放在所选打印机的平台上；在不支持混色的打印机上，物体在屏幕上保留原始颜色；标记会说明需要装哪些线材。灰色 3D 绘画 = 真正的灰度渐变，黑白 = 真正的黑白。
- **精度**：上色时，大三角形会自动细分（形状不变）；贴图（logo）宽度方向约 100 个三角形：边缘清晰，不再有锯齿。
- **艺术上色（自己动手画）**：画笔、铅笔、炭笔、晕染和喷枪，多种尺寸；Ctrl+Z 撤销。
- **图片**（JPEG、PNG、SVG、RAW、HEIC、WebP……）：
  - 修图；
  - 贴纸贴到物体上，平贴或贴合形状；
  - 彩色浮雕板（Peinture 3D couleur，3D 彩色绘画），层高可调。
- **切割**：调整 STL、3MF 或板的尺寸，并切成几块（2 到 9 块，或按打印平台尺寸）。切口会被封闭，颜色保留。
- **它几乎什么都认得出来**，根据形状或文件名：动物（有条纹和蹄子的斑马、黑豹、马、狗、猫……），约 80 种日常物品。否则，它会找一张图片（在电脑上或维基百科上），或者问你「这是什么？」。
- **Mr Duss 标志框**：右上角的小标志和“打造多彩世界”，像用耗材写出来的一样。
- **30 种 Full Spectrum 渐变，使用你选择的耗材**：勾选耗材以及每个渐变使用的耗材数量（2、3、4 卷或更多，或全部一起）；平铺、波浪、锯齿、螺旋、斜向、人字形……
- **自由艺术和现代艺术**：条带、波浪、棋盘、放射、斑点、螺旋；波普和霓虹、故障风（glitch）、蒙德里安风格、圆点和网点。
- **按逻辑定义的颜色**：根据名称、形状（菌盖、屋顶、树冠、树干）、小细节和照片。
- **文字、标志和浮雕**：彩色文字（任意字体、粗体、斜体），彩色或单色标志，用带手柄的框摆放；浮雕（凸起）0.4 到 3 毫米。颜色可以从整个 Full Spectrum 色域中选择。
- **尺寸**可用毫米、厘米或米显示。
- **打印成本**：所选机器的打印时间、耗材米数和克数（发送后由其切片软件计算，否则根据体积估算）；耗材价格、电费、你的工时、杂项耗材费用和不含税售价：成本价、利润、利润率、每小时收益、增值税、税费/社保、含税售价，以及你实际赚到的钱。「Notes」（笔记）按钮：你的笔记，自动保存（Documents\Mr Duss - notes）。
- **图片板任你选**：彩色、灰度或黑白的 3D 彩色绘画；黑白或彩色的光影浮雕（lithophane）；或者贴在 3D 物体上的图片。真实打印平台按钮：Snapmaker U1 270 毫米、Flashforge Creator 5 256 毫米、Creality K2 Plus 350 毫米、Kobra 3 Max 420 毫米、Kobra 4 260 毫米。平台尺寸会根据所选打印机自动设置。
- **发送到切片软件**（Snapmaker Orca、Anycubic Slicer Next、OrcaSlicer……），并按打印机估算时间。所有颜色（原始的、选择的、涂上的或画上的）都会作为你耗材的 Full Spectrum 混色发送。

## 离线，无需人工智能

一切都可以在没有互联网、没有人工智能的情况下运行。

作为选项，「Reconnaissance de l'objet par Claude (IA)」（由 Claude 识别物体）复选框会请 Claude 给出建议。

**每个人用自己的 API 密钥。** Mr Duss 不附带任何密钥，代码里也没有写任何密钥。
- 要使用人工智能，每个人填入**自己的** Anthropic 密钥：开始菜单 › 「Mr Duss - clé API Claude」。
- 请求费用记在这个人的账户上，而不是作者的账户上。
- 密钥保存在自己的电脑上（`%APPDATA%\MrDuss\cle-api.txt`，或 `ANTHROPIC_API_KEY` 变量）。切勿分享，也切勿加入代码仓库。
- 没有密钥，Mr Duss 依然免费且功能完整；只有这个复选框不可用。

## 安装

Windows 10 或 11。无需安装其他东西：C# 编译器由 Windows 自带（.NET Framework 4.x）。

```powershell
powershell -ExecutionPolicy Bypass -File .\Compiler.ps1
powershell -ExecutionPolicy Bypass -File .\Installer.ps1
```

### 用 Mr Duss 打开文件：右键

安装后，在 Windows 资源管理器中：**右键点击文件 › 「Mr Duss dégradé complet FDM intégré au slicer」**（意思是「完整的 FDM 渐变，集成到切片软件」：3D 查看，前面有 Mr Duss 的标志）。
在 Windows 11 上，如果菜单较短，请先点「显示更多选项」。Mr Duss 会立即打开并显示该物体。

- **STL 和 3MF** 3D 模型：「Mr Duss dégradé complet FDM intégré au slicer」。
- 要把**图片**（JPEG、PNG、WebP、BMP……）做成 **3D 彩色绘画或光影浮雕**：右键 › 「Mr Duss dégradé complet FDM intégré au slicer : peinture 3D couleur / lithophanie」，
  或把图片拖进 Mr Duss 窗口。「Plaque image」（图片板）窗口会打开。

卸载：

```powershell
powershell -ExecutionPolicy Bypass -File .\Desinstaller.ps1
```

## 内容

| 文件 | 作用 |
|---|---|
| `src/` | C# 源代码（WPF） |
| `Compiler.ps1` | 编译 `bin\MrDuss.exe` 和缩略图模块 |
| `Installer.ps1` | 为当前用户安装，无需管理员权限 |
| `Desinstaller.ps1` | 卸载 Mr Duss |
| `Tester-Miniature.ps1` | 重新生成某个文件的缩略图，用于检查 |

## Mr Duss 的心里话

各位创客：这些都是我的创意，借助了人工智能，但每一步都真正是我自己的，熬了一个又一个通宵。两个月前，这些机器我一台都没有。我不知道这样的工具是否已经存在，显然还有很多事情要做。我把它送给大家：希望对你们有用。

**坦白说**：Mr Duss 只在我自己的机器上开发和测试过（2 台 Snapmaker U1、Anycubic Kobra 3 Max、Kobra 3 Max V2 和 Kobra 4、Creality K2 Plus Combo、Flashforge Creator 5 Pro）。没有在 Bambu Lab 或其他品牌上测试过。所有这些机器，包括 xTool 的 Omni One，都是我自己掏钱买的：没有赞助，没有广告，而且免费。

正常的话很快会有：Mr Duss（我的虚拟小角色）或 Nico 的评测、机器对比和建议。下一步工作：我自己的作品（画作、雕刻、多材料打印），来收回机器的钱。热爱依然是热爱。

Mr Duss 祝大家节日快乐！🎄 联系方式：mrduss.virtuel@gmail.com

## 感谢那些发明了这一切的人

没有 **Full Spectrum**，就没有 Mr Duss。非常感谢创造了它的 **Radu「Ratdoux」**。他先与所有人分享了一个修改版的 Snapmaker Orca（[OrcaSlicer-FullSpectrum](https://github.com/ratdoux/OrcaSlicer-FullSpectrum)）。随后，Snapmaker 在 2026 年 5 月聘用了他，把它集成到 Snapmaker Orca 中。

也感谢在他之前做出这些发现的人：
- 社区中第一个在 U1 上用三种耗材、通过交替层打印出几乎全彩作品的人；
- HueForge 的创作者，他们做出了分层彩色图片；
- OrcaSlicer、Bambu Studio、PrusaSlicer 和 Slic3r 的团队；
- 以及更早以前的点彩派画家和四色印刷，它们证明了眼睛会把小色点混合在一起。

我只是做些补充，找些实用的东西：为我自己，也为感兴趣的你们。— Nicolas Dussaugey，Mr Duss

## 创意与致谢

**Mr Duss 的创意来自 Nicolas Dussaugey（Mr Duss）。** 它们源于一个月里使用多台多色打印机、多款切片软件和 Full Spectrum 的经验。

使用的人工智能：**Claude**（Anthropic），通过 Claude Code 为 Mr Duss 编写了代码 —— 也用了一点 **Gemini**（Google）。代码基于公开的格式和方法。感谢它们的作者：

- **文件格式**：
  - 3MF 联盟：3MF 格式及其颜色（*basematerials*）；
  - STL 格式，来自 3D Systems。
- **切片软件**：OrcaSlicer 及其衍生版本（Snapmaker Orca、Anycubic Slicer Next、Orca-Flashforge），源自 Bambu Studio、PrusaSlicer 和 Slic3r。Mr Duss 读写它们的项目和配置格式。
- **打印机**：Snapmaker（Full Spectrum、U1）、Anycubic、Creality 和 Flashforge 的机器。打印机状态只读，当机器使用 Klipper 时通过其 Moonraker 接口读取。
- **灵感**：HueForge，分层彩色板的创意。
- **经典方法**：
  - 颜色：CIE L\*a\*b\* 色彩空间和 ΔE 色差；k 均值颜色聚类；
  - 几何：Dijkstra 最短路径、Rodrigues 旋转、耳切法（*ear clipping*）三角剖分；
  - 面部：经典绘画比例。
- **历史参考**：柏林新博物馆，娜芙蒂蒂半身像的颜色。
- **Microsoft**：Windows、WPF、.NET Framework、资源管理器缩略图和图像解码器（WIC，用于 RAW）。

文中提到的品牌名称归其所有者所有。Mr Duss 与它们均无关联。

## 许可证

MIT：见 [LICENSE](LICENSE)。

---

🟦🟩🟨🟧🟥 **Mr Duss：一层一层，看见彩色的世界。** 快来发现 Mr Duss 奇妙而精彩的世界。自夸吗？它是否奇妙，由你来判断……无论如何，这是一个充满热爱、耐心、乐趣和创造的世界。才一个半月……而这只是开始。
