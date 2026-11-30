# LumiBar Windows UI/UX 优化方案

2026-11-30 · 交接编号 `W-20261130-05` · 等待选定实现范围

Antigravity 已完成布局、视觉、边界状态和交互四组只读审查，并对照 Mac build 180 的截图与 Swift 源码。Windows 隔离预览复核了天气总览、气象中心的逐时选点和 Esc。下表中的设置、歌词管理、播放与外置前端项目，现阶段以源码和已有 QA 记录为依据。此次只交付方案。

## 按组件落地

Windows 内置版下列文件均位于 `work/LumiBar/`。实现用 WinUI 3 现有的 `ResourceDictionary`、`ThemeResource`、`Style`、`VisualStateManager` 和布局组件。

| 优先级 | 组件与现象 | 涉及文件 | 预期效果与实现 |
| --- | --- | --- | --- |
| P0 | 天气总览 · 隔离预览中同一小时的温度在曲线上方和图标下方重复。 | `WeatherWindow.cs`、`HourlyForecastView.cs` | 只保留一组温度标签。时间、图标和温度共用等宽网格与图表采样坐标。保留五天概览，完整十日预报从气象详情进入。 |
| P0 | 气象中心 · 隔离预览中滑块从 0 调到 4，时间及体感、露点随选点刷新。按 Esc 后天气窗消失。源码里已有鼠标选点、游标和图下读数。 | `WeatherWindow.cs`、`WeatherCenterView.cs`、`WeatherTrendChart.cs`、`SurfaceWindow.cs` | 强化游标与图下读数的视觉关联，所选时刻和数值排在图下固定高度的信息区。保留鼠标选点、逐时滑块的无障碍名称与键盘路径。Esc 先关闭当前浮层或退回总览，再关闭总览，返回时焦点归还入口。 |
| P0 | 歌词管理 · 列表、操作状态和编辑区需要更清楚的视觉层级。 | `LyricLibraryWindow.cs`、`LyricLibraryWindow.Actions.cs`、`LyricLibraryWindow.Visual.cs` | 把搜索与筛选、曲目列表、编辑工具排成三个层次。时间、原文、译文用明确的列和行间距。窄窗先折叠次要字段，再用单栏切换编辑。每个可见工作区只保留一个主纵向滚动区。时间戳校验贴着出错字段，保留输入并把焦点带回首处错误。导入、导出、锁定、纯音乐和草稿确认沿用现有入口。 |
| P0 | 歌词候选评分 · 已有评分等级、评分依据和无障碍名称，候选多时分数与解释需要更好扫读。 | `LyricLibraryWindow.Visual.cs`、`LyricLibraryWindow.Actions.cs` | 候选行把曲名和来源放在主列，得分与等级用窄列对齐。选中后在详情首屏呈现理由，再显示歌词预览。区分暂无候选、单个来源失败与仍有结果三种状态。 |
| P1 | 共享视觉 · 样式分散在资源与代码生成控件两处。 | `GlassTokens.xaml`、`Visuals.cs`、`AccentTheme.cs`、`Typography.cs`、`SurfaceWindow.cs` | 为卡片、胶囊和按钮各定圆角、内距、阴影和文字层级。浅色与深色各校验对比，数字列用等宽数字或统一测量。续用封面和天气渐变，设置按钮统一默认、悬停、按下、焦点和禁用状态，选中项悬停保留选中色。 |
| P1 | 天气数据 · 已有无城市入口、加载环和更新状态。可进一步区分无数据、失败、缓存回显。 | `WeatherWindow.cs`、`WeatherCenterView.cs` | 有缓存时继续显示数据与上次更新时间，失败时提供就近重试。单个数据源缺项时只在对应板块显示缺项。底部保留湿度、风速、AQI、气压、紫外线，窄窗空间不足时用两行网格，保持数值完整。 |
| P1 | 气象详情排布 · 曲线、选点说明与其他指标需要更好扫读。 | `WeatherCenterView.cs`、`WeatherWindow.cs` | 趋势切换在前，当前选中时刻的详情紧跟曲线，其他指标分组在下。图表、图例与说明共用内边距，文本可换行，保留数据缺口。切选指标时固定图表与读数区高度，避免下方内容跳动。 |
| P1 | 设置 · 长页、预览与字号在窄窗上的空间分配。既有 QA 已验证搜索 Esc 和无结果行为。 | `SettingsWindow.cs`、`SettingsWindow.Search.cs`、`SettingsWindow.Previews.cs` | 统一分组标题和控件间距，窄时让预览随内容排版，宽时再给预览固定区域。保留任务栏、插件与关于。设置窗口是否开放拖动缩放可以单独选择，先处理高 DPI 和长内容的可用性。 |
| P1 | 音乐详情与常驻歌词 · 来源、歌词状态、封面控制区和弹出菜单需要明确主次。 | `MusicWindow.cs`、`CompactLyricsWindow.cs` | 固定来源行与控制行的边距。长标题滚动和歌词上下渐隐共用清晰的可读区，逐字高亮与译文保留层级。保留本曲偏移和系统音量的「应用音量」确认，滑块拖动只调整待应用值。 |
| P2 | Antigravity 外置前端 · 天气 XAML 同时有外层、横向逐时和内层纵向逐日滚动。 | `work/frontends/antigravity/Windows/WeatherFlyoutWindow.xaml`、`Windows/SettingsWindow.xaml`、`Windows/LyricsFlyoutWindow.xaml.cs`（后两项相对插件目录） | 由 Antigravity 自行校验短窗口下的滚轮和焦点接力。主纵向滚动考虑合并，逐时可保留横向浏览。歌词导入和音量已有抽屉级 Esc，保持这一顺序。沿用共享后端和现有 IPC。 |

## 建议分批

1. 先做天气读数、气象中心曲线与返回路径。对照 Mac 的信息层级，保留 Windows 对悬停小窗的约定，鼠标进入小窗时继续显示。
2. 接着整理歌词管理与评分区布局，检查列表切换、草稿、保存失败和导入错误。先把曲目与编辑区排清楚，再调颜色、空态和选中反馈。
3. 提取两批中验证过的视觉样式，用到设置、音乐详情和其他共用部件。跨源补译和播放页直达歌词源仍在 [69 项对照](windows-mac-port-coverage-2026-11-30.md) 里单独选择。
4. Antigravity 根据自己前端的布局选取方案和复测。两端共用的天气、歌词及音量数据继续走后端，由各自前端负责样式、滚动和焦点。

## 已复核的路径

- 用隔离天气样本打开详情，检查 24 小时曲线与图标行。两处温度来自 `HourlyForecastView.cs:26` 和 `:48`。
- 进入气象详情，使用 Windows UI Automation 将「查看逐时预报」从第 0 个时刻改到第 4 个，图下读数同步刷新。随后按 Esc，隔离天气窗关闭。对应 `WeatherCenterView.cs:178–188` 和 `SurfaceWindow.cs:17,31`。
- 源码复核覆盖设置搜索 Esc、内置音量确认和插件抽屉 Esc。Windows 内置版的 `MusicWindow.cs:101–110` 与外置前端的 `LyricsFlyoutWindow.xaml.cs:1961–1968` 均要求先点「应用音量」。本轮实测未更改设备音量。

## 验收时怎么走

- 内置版以 100%、125%、150% 和当前高 DPI 档为矩阵，覆盖窄工作区、浅深主题、长地名、中英混排、宽字体和数字极值。天气图表逐点比对时间、图标和数据。沿曲线移动鼠标，检查图下时刻、数值与单位是否随选点更新。
- 每窗跑一遍加载、空数据、网络失败和恢复，并走鼠标、滚轮、Tab、方向键、Esc、点外关闭及快速重开。逐时选点与歌词编辑状态关注焦点回到正确位置。
- 本轮隔离预览只验证了天气总览、气象中心读数联动及 Esc。缩放矩阵、真实播放、歌词评分交互和插件在真实任务栏接管后仍需实测。

[Mac build 180 截图索引](https://github.com/mgqlfc/LumiBar-public/blob/codex/macos-port/work/LumiBarMac/docs/visual/README.md) · [对应 Swift 源码](https://github.com/mgqlfc/LumiBar-public/tree/e6da7d53407c4b1409377e4b0079a36a07f440d1/work/LumiBarMac/Sources) · [Windows 上一轮修复复测](windows-mac-port-fixes-2026-11-30.md)
