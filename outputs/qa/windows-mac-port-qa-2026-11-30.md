# LumiBar Windows（Mac 移植增量）全量只读 QA 报告

- **交接编号**：`W-20261130-01`（关联 `M-20261129-01`）
- **日期**：2026-11-30
- **审计方**：Antigravity QA（3 路独立只读子代理：媒体/歌词/后端协议、天气/缓存/图表、WinUI 界面与核心用户流）
- **接收方**：Windows 维护者 / Codex（后端与内置 WinUI 修复），后续协议扩展完成后由 Antigravity 接力插件前端适配
- **审查对象**：本地仓库分支 `codex/source-import`（基线 `1f38c26`，含 37 个修改文件 + 19 个自 Mac 移植的新增文件，全部只读排查，未修改源码）
- **对照规范**：`mgqlfc/LumiBar-public`（`codex/macos-port` 分支）中的 `AGENTS.md`、`COLLAB.md`、`CROSS_PLATFORM_HANDOFF.md` 与 `work/LumiBarMac/docs/Windows同步说明.md`

---

## 零、构建、测试与实机运行时检查证据

1. **编译检查**
   - 命令：`dotnet build work/LumiBar/LumiBar.csproj -c Release -p:Platform=x64 --no-restore`
   - 结果：**0 个错误**，1 个离线 NuGet 警告（`NU1900`）。
2. **后端单元测试**
   - 命令：`dotnet run --project work/BackendTests/BackendTests.csproj --no-restore --no-build`
   - 结果：**382/382 passed**（注意：当前测试未覆盖下述实机 GPS 漂移、Open-Meteo 双父节点挂载、新装机删词目录缺失、WinUI 并发弹窗、TTML 逐行编辑去空格与 `FrontendApi` 新字段同步）。
3. **本地运行实例与磁盘/日志实测**
   - **活跃进程**：`LumiBar.exe`（观察到原生实机版进程）。
   - **Named Pipe 实测**（已核验当前用户管道）：
     - `hello` 返回 `ok: true`，`backendVersion: "0.7-dev"`（与 `.csproj` 不一致），`methods` 未包含歌词库、TTML 专项或系统音量能力。
     - `state.get` 返回 `ok: true`（`stateVersion=412`，`28269` 字节），实测 `weather.city.latitude 未按缓存网格取整`（原始未舍入 GPS 坐标），`forecast.code = -1`。
   - **磁盘缓存实测**（`%LOCALAPPDATA%\LumiBar`）：
     - 实机已堆积 **99 个 `weather-*.json` 文件**，约每 15 分钟因 GPS 末位漂移生成一个新 SHA-256 缓存文件且永不清理（直接印证 `H1`）。
   - **`diagnostics.log` 实测**：
     - 持续出现 `[reservation] connecting->layer-only; error=0x8000ffff` 与 `layer-only <-> stale` 状态抖动。
     - 多次出现 `[weather-alerts] refresh unavailable; keeping unexpired alerts`。
     - 每 5/15 分钟出现 `48–60ms` 的 `[weather-ui] render` 尖峰。

---

## 一、严重程度：高（High，共 11 项，建议优先修复）

### H1. 天气缓存键未舍入 GPS 精度导致 99+ 缓存文件磁盘泄漏、缓存穿透与每 15 分钟 UI 闪屏（对照 `W15`）
- **文件与行号**：
  - `work/LumiBar/Backend/WeatherRequestIdentity.cs:8-18`
  - `work/LumiBar/WeatherService.cs:35, 40-41, 125-130`
  - `work/LumiBar/App.xaml.cs:129, 202, 212-223`
  - `work/LumiBar/WeatherWindow.cs:237, 249`
- **根因与复现**：
  1. `App.Tick` 每 15 分钟调用 `UseSystemLocation()`，`WeatherService.cs:35` 直接保留 `Geolocator` 原始 15–17 位 `double` 经纬度。
  2. `WeatherRequestIdentity.Key` 使用 `{Latitude:R}/{Longitude:R}` 全精度计算 SHA-256（而 `WeatherProxyClient` 用 `F2`、`SavedCities` 用 `0.001°`、`Models` 用 4 位小数）。每次 GPS 亚米级漂移都产生全新文件名，`SaveCache()` 从不清理旧缓存，实机已堆积 99 个 `weather-*.json`。
  3. 每次新哈希导致 `SelectCity()` 中 `Weather.Cached(...)` 必然 miss，将 `Forecast` 清空为 `null`、失效 `WeatherWindow._detailCache` 并触发 `Save()`（重刷全部窗口主题/字体并写两次 `settings.json`）。
- **修复建议**：
  1. 在 `WeatherRequestIdentity.From()` 内对坐标做固定精度归一化（如 `Math.Round(..., 2) + 0.0` 对齐代理 `F2`，或 `Math.Round(..., 3) + 0.0` 对齐 `SavedCities.Same`），`Key` 使用 `F2`/`F3` 而非 `:R`。
  2. 在 `WeatherService.SaveCache()` 增加有界清理（如删除超过 7 天或超出上限 32 个的 `weather-*.json`）。
  3. `App.UseSystemLocation()` 命中 `SavedCities.Same(Prefs.City, city)` 且已有 `Forecast` 时，不清空 `Forecast`、不绕过刷新间隔，仅在设置真正变化时 `PersistSettings()`。

### H2. 无来源注释的天气源（Open-Meteo / MET Norway）触发 WinUI 双重父节点崩溃（对照 `W08`）
- **文件与行号**：`work/LumiBar/WeatherWindow.cs:131-135`
- **根因与复现**：第 132 行先执行 `var sources = new Button { Content = sourceLabel, ... }` 已把 `sourceLabel` 挂载到 `sources` 下；当 `notes.Length == 0`（Open-Meteo、MET Norway 或空注释和风响应）时，第 134 行直接执行 `metadata.Children.Add(sourceLabel)`，在 WinUI 3 中抛 `ArgumentException` / `COMException`（Element is already the child of another element），直接打断 `BuildContent()` 导致天气窗口无法渲染。
- **修复建议**：仅在 `else` 分支（`notes.Length > 0`）中构造 `new Button { Content = sourceLabel, ... }`。

### H3. 新装机环境下删除任意歌词 100% 抛 `DirectoryNotFoundException`（对照 `G10`）
- **文件与行号**：`work/LumiBar/MediaService.cs:181-182, 312-319`；`work/LumiBar/Backend/LyricLibraryStore.cs:66-73`
- **根因与复现**：`LyricsService.Clear()` 在 `Library.Replace` 的 `beforeCommit` 回调里无条件对 `lyrics-imported\<token>.ttml`、`lyrics-imported\<token>.lrc`、`lyrics\<token>.lrc` 调用 `File.Delete(file)`。在 .NET 中若父目录不存在，`File.Delete` 会抛 `DirectoryNotFoundException`。新装机（仅存在 `lyric-library/`）删除任何歌曲必败；且在墓碑落盘前删文件违背原子性。
- **修复建议**：在 `Library.Replace` 成功写入 `Deleted = true` 墓碑**之后**，再以 `if (File.Exists(file)) File.Delete(file)`（并捕获 `DirectoryNotFoundException`/`IOException`）做尽力清理。

### H4. 双语/译文歌词主句永久卡在 `0.5` 透明度，比译文更暗（对照 `L03`）
- **文件与行号**：`work/LumiBar/MusicWindow.cs:226-227, 239-247, 343`
- **根因与复现**：`RenderLyrics()` 将主歌词 `text` 初始设为 `Opacity = 0.5`。当存在 `line.Translation` 时，将 `text` 与 `Opacity = 0.78` 的译文装入 `StackPanel withTranslation` 后加入 `_lineViews`。`UpdatePosition()` 只更新外层 `_lineViews[i].Opacity = 1`，从未把内层 `text.Opacity` 改为 `1`，导致活跃主句只有 `0.5`（比 `0.78` 译文更暗），非活跃行叠加衰减至 `0.31`/`0.15`。
- **修复建议**：`text` 保持 `Opacity = 1.0`，把初始 `0.5` 透明度统一设在最终加入 `_lineViews` 的 `visual` 容器上。

### H5. 负数或非有限风向触发 `WeatherWindow.Direction()` `IndexOutOfRangeException` 崩溃
- **文件与行号**：`work/LumiBar/WeatherWindow.cs:177, 342`
- **根因与复现**：第 342 行直接 `[(int)Math.Round(degrees/45)%8]`，未做非负归约与 `double.IsFinite` 校验（`WeatherCenterView.cs:198` 已修但此处遗漏）。负数度数产生 `-1` 索引导致 `BuildContent()` 崩溃。
- **修复建议**：先校验 `double.IsFinite(degrees)`，再以 `(int)Math.Round(((degrees % 360) + 360) % 360 / 45) % 8` 取值。

### H6. `WeatherWindow._renderPending` 在 `AnimatedReveal` 期间永久卡死且存在重入布局（对照 `W09`）
- **文件与行号**：`work/LumiBar/WeatherWindow.cs:101-105, 117, 187, 200-204, 327-332`
- **根因与复现**：`ConfirmCity()` 先触发 `_searchReveal.SetExpanded(false, animations)`（`IsRevealing = true`）再调用 `SelectCity()` -> `Render()`；入队回调见 `IsRevealing == true` 直接 `return` 且不复位 `_renderPending`。若动画期间浮窗隐藏，`ResizeContent()` 因 `!IsOpen` 跳过 `PreferredHeight()`，`_renderPending` 永久卡在 `true`，后续所有 `Render()` 均被静默吞掉；开窗时则通过 `PreferredHeight()` 重入 `RenderCore()` -> `ResizeContent()`。
- **修复建议**：在 `AnimatedReveal` 结束回调中显式冲刷 `_renderPending`（不依赖 `IsOpen`），并在 `PreferredHeight()` 触发的 `RenderCore()` 中禁止重入 `ResizeContent()`。

### H7. `LyricLibraryWindow` 并发 `ContentDialog` 崩溃、最小化退出卡死、未保存草稿无法保存及批量操作绕过保护（对照 `G01/G08/G10`）
- **文件与行号**：
  - `work/LumiBar/LyricLibraryWindow.Actions.cs:16-33, 53-84, 331-357, 365, 392-454`
  - `work/LumiBar/LyricLibraryWindow.cs:63, 85, 95, 176, 184-191, 252, 330-339, 358, 408-413`
  - `work/LumiBar/App.xaml.cs:357`
  - `work/LumiBar/Backend/LyricLibraryStore.cs:68`
- **根因与复现**：
  1. `BatchMatch()` 弹 `ContentDialog` 时未置 `_busy = true` 且无 `try-catch`，点右上角 `X` 会隐藏窗口而模态框仍存活，后续再弹窗抛 `COMException`。
  2. `App.Quit()` 为无 `try-catch` 的 `async void`，若 `_lyricManager` 最小化且有未保存编辑，`CanClose()` -> `ConfirmDiscard()` 弹出不可见确认框导致退出卡死；再次点退出因 `_confirmingDiscard` 直接静默返回。
  3. `BeginEditor(expected)` 永久绑定旧对象引用：打开编辑但尚未输入时，若后台 AMLL 升级刷新曲库，用户再输入并点保存会因 `LyricLibraryStore.Replace` `ReferenceEquals` 失败，永久无法保存草稿。
  4. 多选态仍可点击右栏 `编辑`，后续触发批量匹配/纯音乐/删除均未调用 `ConfirmDiscard()`，会直接破坏正在编辑的草稿。
  5. 多处 UI `async void` 处理器无 `try-catch`；`_busy` 时点关闭窗口静默拦截无反馈。
- **修复建议**：统一单一 `ContentDialog` 互斥锁与 `XamlRoot != null` 检查；`BatchMatch()` 提前置 `_busy` 并 `try-finally`；`CanClose()` 前先恢复并激活最小化窗口；所有 `async void`（含 `App.Quit`）包 `try-catch`；多选态禁用单曲编辑或批处理前执行 `ConfirmDiscard()`；`LibraryChanged()` 在 `_editor != null && !IsDirty` 时同步更新编辑器基线引用。

### H8. `CompactLyricsWindow` 漏接主题/玻璃/字体/外置前端、点击抢焦点且前奏/间奏进度逻辑错误（对照 `L04/L05/L06/U08`）
- **文件与行号**：
  - `work/LumiBar/App.xaml.cs:134-139, 235-250, 343-345`
  - `work/LumiBar/CompactLyricsWindow.cs:15, 28-52, 75-118`
  - `work/LumiBar/AccentTheme.cs:86`
  - `work/LumiBar/Native.cs:80-81`
- **根因与复现**：
  1. `App.Save`、`PreviewGlass`、`PreviewSettings`、`ApplyTheme`、`AccentTheme.RecoverLiveBindings` 的固定窗口数组全部遗漏 `_compactLyrics`（`AccentTheme` 也遗漏 `_lyricManager`），可见时切换主题/玻璃密度/字体/强调色完全不生效。
  2. `App.xaml.cs:137-138` 未判断 `!ExternalRendererActive`，导致外置前端接管任务栏时内置紧凑歌词仍叠在屏幕上；打开 `MusicWindow`/`WeatherWindow`/`SettingsWindow` 时未立即隐藏 `_compactLyrics`，产生 80ms+ 叠窗闪烁。
  3. 构造传 `capsule: false` 未加 `WS_EX_NOACTIVATE`，点击歌词条或透明阴影边距会抢占用户当前应用焦点。
  4. `SetTitleProgress(track)` 使用 `LivePosition / Duration`（整曲比例）而非前奏 `amount`，且**间奏期间**（`cue.VocalEnd != null`）误将歌词切回 `track.Title`；短前奏（`< 2s`）未预显首句，且歌词匹配中也错误扫亮歌名；`_dots` 恒标 `"前奏倒计时"` 且用 `Opacity = 0` 占位 13 DIP。
- **修复建议**：提取 `AllSurfaceWindows()` 纳入 `_compactLyrics`；加 `!ExternalRendererActive` 守卫并在打开浮窗时 `HideImmediately()`；启用 `WS_EX_NOACTIVATE`；前奏传 `amount`、间奏保持倒计时+下句/译文、短前奏预显首句、仅无词且查询结束后扫亮整曲歌名；非倒计时态将 `_dots.Visibility = Visibility.Collapsed`。

### H9. 逐行编辑器（`逐行调整`）与 TTML 导出会吞掉英文词间空格、产生 `0s..0s` 失效词及 XML 控制字符崩溃（对照 `G08`）
- **文件与行号**：
  - `work/LumiBar/LyricLibraryWindow.Actions.cs:151-152, 162, 171`
  - `work/LumiBar/Backend/LyricDocument.cs:49-55, 65, 68, 74-85`
  - `work/LumiBar/Backend/TimedLyrics.cs:46, 54`
- **根因与复现**：
  1. `TimedLyrics.ParseTtml:54` 将词间空格存为 `LyricWord(NaN, NaN, " ")`。`EditLine` 过滤掉非有限词后，`EditedLine:84` 直接拼接剩余词文本，导致英文逐字歌词词间空格全部消失（`"Hello world"` → `"Helloworld"`）；而带时间戳的纯空格 span 又被 `IsNullOrWhiteSpace` 拒绝。
  2. `ParseTtml:46` 允许词起点早于行起点 50ms，但 `ExportTtml` 夹紧到 `0s..0s` 导致重读丢逐字，`EditLine` 格式化出负偏移被 `EditedLine:79` 拒收。
  3. `ExportTtml:65` 未清理 XML 非法控制字符，含控制字符的歌词触发 `XElement.ToString()` 抛 `ArgumentException`。
  4. `EditedLine:74` 未跳过纯空白行，空行即报错。
- **修复建议**：逐行编辑往返保留词间/尾随空格；按 `Math.Min(line.Seconds, firstWordStart)` 规范起止时间；导出前用 `XmlConvert.IsXmlChar` 清洗控制字符；跳过 `string.IsNullOrWhiteSpace(row)`。

### H10. 异步取消与超时竞态：`_lyricsCts` 提前 Dispose、LRCLIB 超时永久卡"匹配中"、并发 Seek 互相覆盖状态（对照 `P02`）
- **文件与行号**：
  - `work/LumiBar/App.xaml.cs:161-176, 318-323`
  - `work/LumiBar/OnlineLyricCatalog.cs:57, 93`
  - `work/LumiBar/MediaService.cs:124-158, 246-270`
- **根因与复现**：
  1. `App.LoadLyrics()` 同步调用 `_lyricsCts?.Cancel(); _lyricsCts?.Dispose();`，尚未退出的旧请求在 `OnlineLyricCatalog` 中调用 `CreateLinkedTokenSource(token)` 抛出 `ObjectDisposedException`。
  2. `LyricsService.Resolve()` 直接 `catch(OperationCanceledException){throw;}`，18s HTTP 超时抛出的 `TaskCanceledException` 被 `App.LoadLyrics` 静默吞掉，UI 永久卡在 `"正在匹配歌词…"`；`dur.GetDouble()` 在 JSON `duration: null` 时抛未捕获 `InvalidOperationException`；本地 `.ttml`/`.lrc` 读取无 `try-catch` 且跳过 `LyricDocument.Parse` 校验。
  3. `MediaService.Seek()` 无 `_seekCts` 取消机制，连拖进度会并发跑两个 6.5s 轮询，先发出的旧 Seek 超时覆盖已成功的新状态；`PlaybackRate` 为 `NaN` 时 `Math.Clamp` 仍为 `NaN` 必超时；`duration == 0` 缺少 `retained.Duration` 兜底误报 `"歌曲已经切换"`。
- **修复建议**：每个 `LoadLyrics` 在自身 `finally` 中安全 Dispose CTS；`Resolve` 区分 `when (ct.IsCancellationRequested)` 与 HTTP 超时、校验 `JsonValueKind` 并为本地缓存读取加 `try-catch`；`Seek` 引入 `_seekCts` 取消旧轮询与退出中断、检查 `double.IsFinite(rate)` 并复用 `retained.Duration` 兜底。

### H11. `FrontendApi` 与 `contracts.d.ts` 未同步 Mac 移植新能力，破坏与 Antigravity 前端契约一致性（对照 `Windows同步说明` 第七节）
- **文件与行号**：
  - `work/LumiBar/FrontendApi.cs:77-148, 110, 119-122, 166-168, 193, 226-232`
  - `work/LumiBar/Backend/FrontendPipeServer.cs:97`
  - `work/frontends/antigravity/contracts.d.ts:32-66`
- **根因与复现**：
  1. `FrontendSettings.Snapshot` 已输出 `strictBrowserLyrics`、`autoWordLyrics`、`compactLyrics`、`hideCompactWhenPaused`、`windBeaufort`，但 `PatchSettings` 白名单全部缺失，外置前端修改即报 `invalid_params`；歌词策略变化也未调用 `_app.LoadLyrics()`。
  2. `state.get` 省略了 `Track.Kind`、`PlaybackRate`、`LivePosition`、`LyricLine.Words`、`VocalEnd`、`Translation`、`TranslationSource` 与当前曲 `instrumental`/`locked`。
  3. `lyrics.import` 硬编码 LRC-only、限 12,000 字符（管道帧上限 16,384 字符装不下常规 TTML），不取消 `_lyricsCts` 也不通知 `_lyricManager.LibraryChanged()`。
  4. `media.seek` 缺少可选 `trackKey` 防串曲校验；曲库与 `SystemVolume` 未暴露能力位及 RPC。
- **修复建议**：按交接规范第七节做向后兼容增量扩展（可选字段 + 能力位），放行 5 个设置项并触发 `LoadLyrics()`，扩展 `lyrics.import` 支持 TTML 与更大帧上限，给 `media.seek` 补可选 `trackKey`，并同步更新 `contracts.d.ts`。

---

## 二、严重程度：中（Medium，共 15 项）

| # | 问题摘要 | 文件与行号 | 根因与修复要点 |
| --- | --- | --- | --- |
| **M1** | 天气时区、跨午夜标签与过期实况错标（`W04/W05/W08/W14`） | `WeatherService.cs:16,71,108`; `WeatherClock.cs:15`; `WeatherWindow.cs:165,171`; `WeatherCenterView.cs:122,228-240,286,322`; `WeatherDetails.cs:37`; `WeatherAlertBadge.cs:40` | 搜城丢弃 `timezone`；空串阻塞 `Zone` 回退；`days[0]/[1]` 硬标今/明天跨午夜错位；过期 >2h 实况仍标 `"现在"`；天文/预警用本机时区；仅存 24h 老化后缺槽。建议：保留 `timezone`、按城市本地日期定今明、校验实况新鲜度、全量转城市时区并缓存 ≥36–48h。 |
| **M2** | 天气异步竞态：切城高度塌陷、`_detailError` 粘滞、定位权限拒后 15 分钟死循环、滚动回弹劫持（`W08/W09/W11/W16`） | `App.xaml.cs:110,143,202,217-220,229`; `WeatherWindow.cs:194-196,236-256`; `WeatherCenterView.cs:46,72-113` | `SelectCity` 先 `Render` 后置 `"正在更新…"`；手动刷新不清除 `_detailError` 且 `RefreshCenter()` 位于 `try` 外有 CTS 释放风险；定位拒权后 `AutoLocateCity` 仍 `true`；`CompleteJump()` 240ms 后劫持手动滚动且 `UpdateDirectory` 易将 Tab 1 覆写为 Tab 2。建议逐项加状态与取消守卫。 |
| **M3** | `RainPreview` 纵轴标签负 X 重叠左列、`WeatherTrendChart` 单点变空白及 `NaN` 防护缺失（`W03/W13`） | `RainPreview.cs:15,20,42-53`; `WeatherTrendChart.cs:79-145`; `WeatherCenterView.cs:158`; `HourlyForecastView.cs:34` | `Canvas.SetLeft(tick, 10 - tick.Width)` 得出 `-13..-26px` 侵入标题列；`WeatherTrendChart` 仅 1 个有效点（Open-Meteo 空气页）既不画点也不示空态；非有限温度导致 `GridLength`/`Canvas.SetTop` 崩溃。建议右对齐至 `PlotLeft - 4`、补单点圆点与 `double.IsFinite` 校验。 |
| **M4** | `WeatherService.Get()` 漏捕 `InvalidOperationException` 跳过回退；`GetFallback()` 未防空 `timeseries` | `WeatherService.cs:50,53,93,106-123` | Open-Meteo 返回 `null` 字段直接越过 `catch` 放弃 MET Norway 回退；`series[0]` 及必填字段无空守卫。建议加入 `InvalidOperationException` 过滤与空数组/可空字段读取。 |
| **M5** | 天气窗与速览布局溢出及 `HoverPreviewWindow` 无 `try-catch`/顶边限幅 | `WeatherWindow.cs:151-158,169-172`; `WeatherCenterView.cs:55-59`; `HoverPreviewWindow.cs:46-67,86-98` | 5 日条按 10 日极值缩放且高温列宽 36px 致 `102°`/`-18°` 折行；多条预警裁切；速览宽字天气描述裁切温度、`Render()` `async void` 解码封面无 `try-catch` 且顶部任务栏 `y < 0`。建议按 `Take(5)` 缩放并加宽高温列、补 `try-catch`/版本号与工作区限幅。 |
| **M6** | 设置搜索找不到 `"导出诊断"`、连搜永久锁高亮、`"没有找到设置项"` 可选中、Esc 直接关设置窗（`S02`） | `SettingsWindow.Search.cs:19,69-105`; `SettingsWindow.cs:80-81,155,197`; `SurfaceWindow.cs:30` | 纯文本 `Button.Content` 不被搜索树命中；1.5s 内连搜把高亮色存作原背景；`Escape` 穿透输入框直接关窗；自启开关直接写注册表无 `try-catch`。建议补 `AutomationProperties.Name`、用令牌复位高亮、拦截输入框 `Escape`、复用 `StartupRegistration.Apply` + `try-catch`。 |
| **M7** | `LyricLibraryWindow` 根级 `Escape` 冲突中文 IME 候选且空搜索不退焦（`G04`） | `LyricLibraryWindow.cs:84-91` | 根 `KeyboardAccelerator(Escape)` 在中文输入法选词期间即关闭编辑器或弹放弃确认，空搜索按 Esc 误关编辑器。建议改用 `KeyDown` 配合焦点与 IME 状态判断。 |
| **M8** | `LyricLibraryWindow` 最小化无法恢复、系统深色首开浅色标题栏、从设置打开会关掉设置窗（`G01/S06`） | `LyricLibraryWindow.cs:98-131`; `SettingsWindow.cs:108`; `App.xaml.cs:346-356` | `AppWindow.Show()` 不恢复最小化 `OverlappedPresenter`；加载前 `ActualTheme` 默认 Light；激活曲库导致 `SettingsWindow` 80ms 后失焦自关。建议显式 `p.Restore()`、监听 `ActualThemeChanged`、豁免曲库激活导致的设置窗收起。 |
| **M9** | `LyricLibraryWindow` 窄窗裁切 `"停止"` 取消按钮及多项状态失步（`G03/G07`） | `LyricLibraryWindow.cs:92,159,198-235,281-283,308-313,391-396`; `LyricLibraryWindow.Actions.cs:359-378`; `LyricLibraryWindow.Visual.cs:111` | `_batchBar` 在窄侧栏裁切 `"停止"`；`"已调整"` 漏掉编辑/锁定且调偏移不刷新计数徽标；关闭 `"跟随播放"` 误停高亮；`Locate()` 提前复位 `_ignoreSelection`；异步封面到达不刷新右栏。建议批量栏换行/滚动、对齐 `G03` 定义、分离高亮与滚动。 |
| **M10** | `MusicWindow` 悬停色被强调色覆盖、卡拉 OK 亮色不随强调色更新、氛围暂停态失步、60Hz 暂停空转、音量菜单缺 `KeepOpen`（`L03/U10`） | `Visuals.cs:30-54`; `MusicWindow.cs:21,36,83-128,149-197,213-215,314-356`; `App.xaml.cs:41,132,238-239` | `CoverButtonHover` 未 `Untrack`；`RefreshAccent` 未刷 `_sungBrush`；`UpdatePlayback` 未调 `_atmosphere.SetPlayback`；`ShowSystemVolume` 缺 `KeepOpen` 与 `IsOpen` 守卫；暂停时 `App.Tick` 仍 60Hz 跑 `UpdatePosition()`；初始偏移过滤倒计时后调回 0 无法显现。建议逐项补齐同步并停掉暂停态 60Hz 刷新。 |
| **M11** | 设置页歌词预览 36pt 裁切、隐藏 `_previewMusic` 动画常开、滑块每步重建隐藏 `MusicWindow` | `SettingsWindow.Previews.cs:15-48`; `SettingsWindow.cs:28,114,184` | `viewport` 固定 64px 高在 36pt 裁切第二行；`_previewMusic` 初始未 `SetActive(IsOpen)`；拖动字号同步重建未显示的 `MusicWindow`。建议放大预览高度/限缩放、初始化同步活跃态、隐藏窗标记脏延后重建。 |
| **M12** | GSMTC 单会话无异常/空值隔离，`Toggle`/`SetShuffle`/`SetRepeat` 无超时 | `MediaService.cs:42-51,78,100,112,119-120,130-149` | 关闭中的浏览器会话可能返 `null` 或抛 `COMException` 拖垮全部玩家探测；无超时 WinRT 播控可永久卡死管道连接。建议逐会话隔离异常、补全空检查与 3–4s 超时。 |
| **M13** | 0 秒幽灵曲目与 `StrictBrowserLyrics` 未确认网页污染 `lyric-library/`；`Import` 未设 `Locked`（`P07/P08`） | `MediaService.cs:51-55,221-226,256,271-280`; `App.xaml.cs:167` | 时长未就绪（`Duration == 0`）或严格模式拦截的浏览器标签仍写进曲库；`LyricsService.Import` 未置 `Locked = true` 易被批量匹配覆盖且缺并发重试。建议 `Duration <= 0` 或未确认网页不 `Observe`，`Import` 置 `Locked = true` 并重试一次冲突。 |
| **M14** | 换专辑延迟旧缩略图被永久缓存、正则 `\d` 遇全角数字崩溃、AMLL 取消锁 3h 及单项报错丢全部候选（`P04`） | `MediaService.cs:56-99,200-219`; `Models.cs:99-113`; `TimedLyrics.cs:10,77-79`; `OnlineLyricCatalog.cs:72-88` | 未比对上专辑封面哈希（`P04`）；`\d` 匹配全角 `０１` 致 `int.Parse` 抛 `FormatException`；AMLL 升级切歌取消仍冷却 3h 且对纯文本无效请求；单项 HTTP 500 丢弃前面有效候选。建议补旧专辑哈希延迟复查、正则改 `[0-9]`、冷却仅在完成时记、循环内捕获单项 HTTP/JSON 异常。 |
| **M15** | `CompactLyricRules.Phrase` 遇非有限空格词冻结续段；`LyricLibraryStore` 缺 `null` 元素校验且持 `_gate` 锁做 `Flush(true)` | `Backend/CompactLyricRules.cs:14-40`; `Backend/LyricLibraryStore.cs:28-35,51,66-73,84-104`; `MediaService.cs:301` | 英文 TTML 空格词导致续段沿用首段起点永不切换、可产空片段；损坏 JSON 内含 `null` 行/词导致 NRE；`List()` 无 IO 捕获且持全局锁刷盘阻塞 UI。建议独立追踪首个有限词时间、跳过空片段、校验反序列化数组与降低锁持有时间。 |

---

## 三、严重程度：低（Low，共 8 项）

1. **L1. 硬编码地域/裸 IP/版本号**：`Backend/Precipitation.cs:38`（`"奎文区"`）、`WeatherService.cs:108`（`"山东"`）、`Backend/WeatherProxyAddress.cs:4`（裸 IP 地址、`FrontendApi.cs:145`（`"0.7-dev"`）、`OnlineLyricCatalog.cs:13`（`"LumiBar/0.7"`）。
2. **L2. 死代码与无用分配**：8 个 `SurfaceWindow` 全部初始化从未调用的 `GlowLayer`（`SurfaceWindow.cs:9,26`）；未使用 `SpectrumView`/`Ui.Panel`（`Visuals.cs:72,100-114`）、`WeatherWindow.Detail`（`WeatherWindow.cs:341`）、`HourlyForecastView` 局部变量 `accent`（`HourlyForecastView.cs:33`）、`Models.cs:96` `TranslationSource` 只写不读、`CompactLyricRules.cs:19` 恒真 `keepWhole`、`MusicWindow.cs:122` 未使用 `text` 参数。
3. **L3. 重复实现与高频 COM 分配**：封面 `BitmapImage` 解码重复 3 处（`MusicWindow.cs:167`, `LyricLibraryWindow.Visual.cs:91`, `CapsuleWindow.cs:48`）；LRC/TTML 选择器重复 2 处；偏移文案格式化重复 3 处；`LyricsService.Resolve` 未复用 `OnlineLyricCatalog` 的限流/禁重定向 HTTP 客户端；`SoftLightTexture.cs:43` 与 `FadingLyricsHost.cs:44` 每次调用均 `new UISettings()`。
4. **L4. 资源释放与退出加固**：`MediaService._transport`（`SemaphoreSlim`）未在 `Dispose()` 释放；`App.FinishQuit()` 未释放 `_lyricsCts` 且未取消 `_warningRequest`；`App.OnLaunched` 无顶层 `try-catch`；`FrontendApi` `app.shutdown` 在未保存草稿拦截退出时仍返回 `accepted: true`。
5. **L5. `SystemVolume` 未解除静音**：`SystemVolume.cs:13-26` 设置非零音量时不清除 WASAPI `AudioEndpointVolume.Mute`，静音状态下 UI 提示 `"音量已应用"` 但仍无声。
6. **L6. 候选排序与 TTML 注解截断**：`LyricCandidate.cs:13-14` 排序仅看 `Percent`（不含同步/逐字/译文信号），导致纯文本 LRCLIB（100%）排在逐字+译文 AMLL（上限 80%）前；`TimedLyrics.cs:22-24` `.Take(2000)` 在过滤注解前执行，可能误裁正常歌词。
7. **L7. Nominatim 空 `name` 清空城市与空动画**：`WeatherService.cs:25` 空串 `name` 经 `Preferences.Normalize()` 会清空 `Prefs.City`；`WeatherWindow.cs:225` `Ui.Fade(..., 1, ...)` 从 1 到 1 为空操作；`RainPreview.cs:39` 空 `Intervals` 调 `.Max()` 抛异常；`WeatherAlertBadge.cs:31-49` 切城未关闭已开预警 `Flyout`。
8. **L8. 细节交互微瑕**：`LyricLibraryWindow.Actions.cs:224` 候选搜索框回车仅查本地不查在线；`EditLine` 切换行未清空上一行校验错误提示；`MediaRules.cs:13-16` 严格模式拦截时仍提示 `"自动匹配已关闭，可导入 LRC"`；`HourlyForecastView.cs:37` 水平切线贝塞尔在单调坡上呈阶梯状（对照 `W04`）。

---

## 四、建议给 Codex 的修复批次顺序

1. **第一批（崩溃、数据丢失、缓存泄漏）**：`H1`（天气缓存键+清理）、`H2`（天气窗双父节点崩溃）、`H3`（新装删词崩溃）、`H5`（风向越界）、`H6`（`_renderPending` 卡死）、`H9`（逐行编辑去空格与 TTML 导出）、`H10`（`_lyricsCts`/LRCLIB 超时/并发 Seek）。
2. **第二批（核心 UI 可用性与窗口生命周期）**：`H4`（双语主歌词透明度）、`H7`（曲库并发弹窗/退出/草稿保护）、`H8`（常驻两行歌词主题/外置前端/焦点/前奏间奏）、`M1–M15`。
3. **第三批（跨前端协议同步，再交棒 Antigravity）**：`H11`（`FrontendApi.cs` + `contracts.d.ts` 增量扩展与兼容测试），落地后由 Antigravity 同步更新 `work/frontends/antigravity` 插件并做视觉复检。
