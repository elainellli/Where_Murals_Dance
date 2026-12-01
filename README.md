# 壁上乐舞 · 四幕场景操作 MVP

60 秒横向卷轴原型，使用四幕壁画长卷作背景，按照最新黑线标注设置路线中心，上下各留 **90 设计 px** 的通行空间。水平速度固定 **240 设计 px/s**，按住上扬、松开下落。碰撞只累计次数，不会结束游戏或把丝带拉回路线。

## 打开与运行

1. 在 Unity Hub 使用 Unity **6000.3.29f1 LTS**（本工程实际验证版本）。
2. Hub → Projects → Add → 选择本 README 所在的整个目录「壁上乐舞」。
3. 打开 `Assets/Scenes/Prototype.unity`，或使用菜单 **Wall Dance → Open Prototype**。
4. 点击编辑器 Play，再点击 Game 窗口中的「开始操作」或「自动演示」。

无需手动搭建 GameObject。相机、背景、通道边界和丝带由场景中的 `RibbonPrototype` 创建。采用 Unity Built-in 渲染管线、Legacy Input 和 IMGUI，无第三方运行时包。

## 背景、路线与碰撞

- 背景：`Assets/dunhuang-four-scene-panorama.png`，保留的干净原图，12693×1080。完整分辨率导入，在场景中横向适配 15456×1080 地图。
- 路线来源：`Assets/四幕场景长卷.png` 的黑线标注，12693×1080。标注图仅用于提取路线，保留原文件。
- 通道数据：`Assets/Resources/Route/corridor.csv`，645 个上下边界采样点，每 24 设计 px 采样一次。以黑线笔画中心为路线，边界分别为中心 Y−90 与 Y+90，总宽 180 px。水平坐标使用和背景相同的缩放关系。
- 黑线中间一处 48 px 断口连接两端，首尾很短的未标注部分保持端点高度。黑线粗细不改变通道宽度。
- 显示出来的上下边界与碰撞使用同一份数据，引导线为通道中心，只显示前方 2.4 秒。
- 碰撞检测对象为丝带头部的圆形区域，半径 10 设计 px；检测它与通道上下边界的距离及是否已经越界。
- 第一次接触记 1 次，持续接触不重复计数；回到通道内后再次碰撞，才新增一次。暂停保留计数，重新开始清零。
- 碰撞后保持原来的时间、速度和操控，继续前进到 60 秒结束。

路线数据可通过以下命令从黑线标注图重新提取（作者工具需 Python、Pillow 和 NumPy）：

```sh
python3 Tools/import_route.py
```

中文界面使用随工程打包的 `Assets/Resources/Fonts/NotoSansSC-Regular.otf`，来源为 [Noto CJK 官方仓库](https://github.com/notofonts/noto-cjk/tree/main/Sans/SubsetOTF/SC)，许可证保留在同目录 `OFL.txt`。运行时直接加载字体，不依赖系统字体。

## 操作

| 输入 | 行为 |
| --- | --- |
| 按住空格、鼠标左键或触屏 | 平滑上扬，自动向右 |
| 松开 | 平滑下落，自动向右 |
| P / Esc | 暂停、继续 |
| R | 按当前手动／演示模式重来 |
| 自动演示按钮 | 开始新一局，使用同一上扬／下落运动模型跟随路线 |

鼠标和触屏在画面操作区内起按才会控制丝带；顶部按钮不会触发上扬。窗口失去焦点时自动暂停，回来后手动继续。

浅色引导线的后半段逐渐淡出，玩家丝带使用提供的 PNG 纹理，头部圆点继续标识真实位置。底部实时显示碰撞次数与接触状态。自动演示使用相同的上扬／下落运动模型跟随新路线。当前尚未加入正式音乐或节奏评分。

## 丝带物理与永久轨迹

`ProceduralRibbon` 在现有真实运动轨迹之外构建 Procedural Mesh。真实位置每次运动子步发出采样，视觉层按弧长重采样；碰撞与计数仍只读取原始 `PrototypeRun`，不会读取视觉偏移。

从头部往后，250 px 动态段使用轻量弹簧阻尼、惯性速度记忆和非周期连续随机风场。局部弹性滚转投影为原宽度 40%–100% 的变化。随后 120 px 过渡段逐渐消除偏移、恢复宽度，回到真实轨迹。冻结顶点按世界坐标缓存，已完成分块不再更新或模拟；静态块只在末尾追加新冻结顶点。所有分块与活动网格在接缝处使用相同的位置与 UV。

历史根对象 `Ribbon world history` 位于世界原点，不是玩家或相机的子对象。每局轨迹持续保留，正常完成时最后一段也会凝固；P 暂停物理与凝固，R 按原玩法清空并重新绘制。

在 Hierarchy 选中 `Wall Dance Prototype`，展开 **Procedural Ribbon → Settings** 调整以下参数。这里的长度采用 Unity 世界单位：**1 Unit = 100 设计 px**。

| Inspector 字段 | 默认值 | 含义 |
| --- | --- | --- |
| Dynamic Length | 2.5 | 动态区弧长 250 px |
| Transition Length | 1.2 | 过渡区弧长 120 px |
| Width | 0.18 | 基础宽度 18 px |
| Wind Amplitude | 0.1 | 风摆目标幅度 10 px，可从 0.05–0.15 调试 |
| Wind Speed / Wind Spatial Scale | 0.7 / 1.6 | 风场随时间和弧长变化的速度与密度 |
| Inertia Delay / Inertia Strength | 0.15 / 0.35 | 速度记忆时间常数（秒）与惯性强度 |
| Spring Stiffness / Neighbour Elasticity | 64 / 24 | 锚定弹性与相邻段耦合 |
| Damping | 8 | 弹簧与滚转的阻尼系数 |
| Maximum Displacement | 0.3 | 视觉位移约束，30 px |
| Roll Strength | 1.4 | 弹性滚转强度 |
| Minimum Width Ratio | 0.4 | 翻转时最窄为基础宽度 40% |
| Solidify Speed | 6 | 每秒凝固进度上限；较低时凝固过程会更慢 |
| Dynamic Opacity / Static Opacity | 1 / 0.8 | 动态与静态透明度，过渡区平滑混合 |
| Sample Spacing | 0.04 | 真实轨迹重采样间距，4 px |
| Texture Length | 8 | PNG 沿弧长的重复长度，800 px；镜像重复连接两端 |
| Chunk Segments | 128 | 每个历史网格块最多 128 段 |
| Wind Seed | 37 | 可复现的风场种子 |

已凝固的几何不会因为调整风力、长度或宽度而重新变形。透明度通过共享材质参数调整，不重写历史顶点。采样间距、纹理重复长度与分块大小在 R 重来或重新进入 Play 后应用。

组件的 **Ribbon Texture** 支持替换横向、透明背景的连续 PNG 丝带。它按每列透明轮廓计算 UV，排除大面积透明边距并展开贴图自带的波浪轮廓，不改写原 PNG。替换纹理时在 Import Settings 开启 Read/Write、Alpha Is Transparency，NPOT Scale 选 None，保留足够的 Max Size；重来后加载新纹理。提供的 `Assets/丝带.png` 已自动配置。

## 空间与时间

- 1920×1080 为设计视窗，100 设计 px = 1 Unity Unit。
- 恒定水平速度为 2.4 Units/s；上下运动不会影响推进时间。
- 起点 X = 96 px，60 秒终点 X = 14496 px，地图宽度按行程和两端留白计算为 15456 px。
- 镜头开场固定，丝带到达视窗 60% 处后开始水平跟随；55.2–60 秒逐渐调整，使终点位于视窗水平中央。
- 镜头高度固定，视窗保持 16:9，非 16:9 窗口留边。

| 分区 | 时间 | 地图范围 | 宽度 |
| --- | --- | --- | --- |
| 山川·入画 | 0–12 s | 0–2976 px | 2976 px |
| 箜篌·莲池 | 12–26.4 s | 2976–6432 px | 3456 px |
| 竹笛·云海 | 26.4–40.8 s | 6432–9888 px | 3456 px |
| 琵琶·天宫 | 40.8–60 s | 9888–15456 px | 5568 px |

左上角名称表示当前时间分区，名称仅标识阶段，当前无乐器播放或解锁逻辑。

## 调整手感

停止 Play 后，选中 Hierarchy 的 `Wall Dance Prototype`，在 Inspector 的 Settings 中调整：

| 字段 | 默认值 | 含义 |
| --- | --- | --- |
| Vertical Speed | 150 | 上下目标速度，设计 px/s |
| Turn Response | 0.32 | 速度转向的时间常数，越小越灵敏 |
| Preview Seconds | 2.4 | 前方引导线的显示时间 |

调整后重新进入 Play。路线始终来自黑线标注数据，调整速度响应不会改变边界形状。运行中调整不会重建场景，本版不提供速度切换。

## 验证与构建

核心逻辑不依赖 Unity，可在 .NET 8 SDK 下运行：

```sh
DOTNET_CLI_TELEMETRY_OPTOUT=1 dotnet run --project Tests/PrototypeChecks.csproj
```

覆盖实际路线数据、头部半径和斜线边界碰撞、持续接触只计一次、离开后重新计数、跨帧碰撞、15/30/60/144 FPS 自动演示、碰撞后继续完整运行、终点居中和暂停／恢复／重来。

Unity 内的 macOS 构建入口：**Wall Dance → Build macOS MVP**，输出 `Builds/WallDance.app`。其他平台可通过 Build Profiles 选择本场景构建，需相应平台模块。

独立程序默认窗口尺寸为 **2560×1440**，是原 1280×720 宽高各两倍。游戏内部仍使用 1920×1080 设计坐标，速度和镜头视野不变。修改窗口配置后需重新构建并退出旧程序，再打开新版。

Unity Play Mode 验证入口：停止 Play 后选择 **Wall Dance → Validate Prototype**。它会先验证场景组件、背景分辨率、路线与碰撞、轨迹、暂停恢复、字体和 GPU 像素，再用真实时钟完整运行 60 秒自动演示。结果写入 `.agent/unity-validation-2026-11-28.json`。

也可从命令行运行，验证结束后脚本会主动退出编辑器，因此不加 `-quit`：

```sh
'/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity' \
  -batchmode -projectPath '/Users/elaine/Documents/ChatGPT/壁上乐舞' \
  -executeMethod WallDance.Editor.PrototypeValidation.Run \
  -logFile /tmp/walldance-unity-validation.log
```

Unity Play Mode 的 60 项检查通过，覆盖原有玩法、背景与碰撞、PNG 丝带的 GPU 渲染、动态／静态边和 UV 连续、冻结顶点与上传次数不变、世界坐标历史、参数调整，以及真实时钟的完整 60 秒。macOS universal（arm64/x86_64）构建入口如上。

原有核心测试通过 61134 次断言；新增视觉模型通过 328032 次断言，覆盖真实玩法不受影响、头部贴合、有限物理范围、宽度比例、永久顶点、暂停与尾部凝固。既有碰撞计数规则保持：越界计数，持续越界不重复计数，R 重来清零。

背景音乐使用 `Assets/Audio/Silk Road Solemnity.wav`。开始操作或自动演示时从头循环播放；暂停或失去焦点时暂停，继续时恢复，R 重来时从头播放，60 秒完成时停止。可在场景的 RibbonPrototype Inspector 中更换 Background Music 或调整 Music Volume（默认 0.7）。

仍需以下人工复核：

1. 使用本机物理鼠标点击开始／自动演示／暂停／继续按钮，确认鼠标在操作区长按与松开。当前电脑自动化工具的点击坐标与 Unity 实际收到的坐标不一致，因此本轮没有将自动化按钮点击计为通过。
2. 在手机真机上验证触屏输入；本轮未进行移动平台构建或触屏真机测试。

参考 Unity 官方 API：[双精度非缩放时钟](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Time-unscaledTimeAsDouble.html)、[LineRenderer](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/LineRenderer.html)、[Shader 在构建中的保留规则](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Shader.Find.html)。

# README 追加段落（可选功能）

把下面内容追加到仓库 `README.md` 末尾：

```markdown
## 可选：视角切换效果（Wall View Switcher）

`Assets/Scripts/WallViewSwitcher.cs` 是从拼音版原型移植的**可选**镜头效果，不影响路线、碰撞和丝带物理。

用法：
1. 把 `WallViewSwitcher.cs` 放进 `Assets/Scripts/`（Unity 会自动编译）。
2. 在 `Prototype.unity` 场景里建一个空 GameObject，挂上 `WallViewSwitcher`。
3. 点 Play；默认在 26.4 秒前后做一次短过渡：切换前左→右，切换后下→上。
4. Inspector 参数：`Enable View Transition` 可一键关闭；`Switch Time` 默认 26.4；`Transition Duration` 默认 1.0s；`Horizontal Sweep` / `Vertical Sweep` 默认 2.2。

核心玩法、路线和碰撞数据完全不受影响。

## 可选：安装仓库内钢琴音乐

`Music/piano-v7/full-preview.mp3` 是仓库自带的钢琴主旋律版，含 8 种乐器解锁组合。它目前没有接入 Unity（场景仍用旧曲）。

用法：
1. 先执行 `git lfs pull`，否则仓库里的 MP3 只是 LFS 指针。
2. 菜单 **Wall Dance → Install Piano v7 Music**。
3. 脚本会把 MP3 复制到 `Assets/Audio/PianoV7Full.mp3`，导入并赋给 `RibbonPrototype` 的 Background Music，保存场景。

随时可以在 RibbonPrototype 的 Inspector 里换回旧曲。
```
