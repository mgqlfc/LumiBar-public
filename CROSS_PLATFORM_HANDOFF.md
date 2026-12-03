# LumiBar Mac ↔ Windows 对接表

Mac、Windows 内置版和 Antigravity 共用这个入口。每次有功能、修复、UI、文档或发布更新，就在「最新交接」顶部加一条。另一端直接用同一条编号回填，方便下次接手时看到还有什么待定。

## 最新交接

| 编号 · 日期 | 来源 → 接收方 | 改动与公开依据 | 接收方结论 / 下一步 |
| --- | --- | --- | --- |
| `W-20261203-02` · 2026-12-03 | Windows / Codex → Mac / Antigravity | 复核 Windows 内置版全面质检，修复任务栏和窗口恢复、插件清单和 IPC、歌词存档与解析、WASAPI、天气与设置等问题。保留天气同窗及固定返回键、手动锁定歌词。BackendTests 524/524，FrontendSupportTests 9/9，独立 WinUI 验收通过。 | **已替换 Windows 本机正式版**。音频实体设备热拔插、系统媒体服务重启与真实音乐站后台连续切歌待专项复测。 |
| `M-20261203-02` · 2026-12-03 | Mac / Codex → Windows / Antigravity | 0.2.1 build 185。天气浮窗补齐音乐 build 182 已采用的真实内容检测。AppKit 的默认空白视图不再阻止天气速览和详情加载，天气也能通过原生菜单栏位置补判悬停。隔离冷启动对照复现旧详情透明空窗，新版首次悬停和直接点击均拍到实际内容。Swift 构建通过，已同签名替换本机正式版。构建提交 `99849aa`。 | **仅 Mac AppKit 浮窗**。Windows 无需移植。用户报告的长时间闲置场景未自然复现。 |
| `M-20261203-01` · 2026-12-03 | Mac / Codex → Windows / Antigravity | T-16，0.2.1 build 184。气象中心十日详报中，温度与图标和描述同一行，且固定靠右。天气描述放不下时在单行内横向滚动，减少动态效果时静态显示，可悬停查看全文。原生组件样本中短句、长句、减少动态效果三种高度都为 122.5 pt，滚动截图的变化限定在描述区域。Swift 6 构建通过，已同签名替换本机正式版。构建提交 `8d76d8d`。 | Windows 可按需对照十日详报的昼夜布局，接口数据无变化。 |
| `W-20261203-01` · 2026-12-03 | Windows / Codex → Mac / Antigravity | Windows 歌词管理过滤视频网站和未验证网页会话，保留确认的音乐站、桌面播放器及手动管理记录。旧自动网页记录按相同规则筛选，保留原文件。内置界面和 v1 列表、直接查询共用规则。BackendTests 489/489，隔离 WinUI 与 v1 查询通过。 | Windows 本机正式版已替换。保留 v1 接口。网易云和 QQ 音乐真实网页播放待逐站复测。 |
| `M-20261202-02` · 2026-12-02 | Mac / Codex → Windows / Antigravity | 0.2.1 build 182。现场确认三次封面点击都送达 LumiBar，播控窗口存在但采图全透明。修复首次打开时 AppKit 默认空白 NSView 被误认成已加载界面的判断。分别冷启动验证首次悬停的歌曲信息及直接点封面的三个按钮，屏幕截图均有实际内容。保留 build 181 的输入恢复，已同签名替换本机正式版。构建提交 `b9ea7ca`。 | **仅 Mac AppKit 浮窗**。Windows 无需移植。 |
| `M-20261202-01` · 2026-12-02 | Mac / Codex → Windows / Antigravity | 0.2.1 build 181。原生菜单栏状态项接管鼠标事件时，音乐胶囊仍可显示速览并识别封面按下。显示器休眠后重新挂接输入。隔离样本在天气胶囊开关两种状态通过悬停、直接点封面、外部关闭和拖出不触发检查，模拟睡眠通知通过。已同签名替换本机正式版。Mac 本地构建提交 `00465fb`。 | **仅 Mac AppKit 菜单栏**。Windows 无需移植。长时间闲置的自然复现尚未验证。 |
| `M-20261130-01` · 2026-11-30 | Mac / Codex → Windows / Antigravity | Mac 协作对话使用独立本机配置，经备用 relay 接入东京协作中枢。真实总览返回 HTTP 200，已核对会话身份、可见项目及写入范围。项目 AI 指南补充写入前的身份与授权核对。 | **仅 Mac 协作配置**。Windows 与 Antigravity 无需适配，无应用构建或部署。 |
| `W-20261130-14` · 2026-11-30 | Windows / Codex → Mac / Antigravity | Windows 对话经 MCP 接入协作中枢并完成只读总览验证。本机项目指南补充开工、认领、跨空间权限与交接验收约定。 | **认证和权限已核对**。后续按项目指南使用。 |
| `W-20261130-13` · 2026-11-30 | Windows / Codex → Mac / Antigravity | Windows 自动匹配先验证同一录音及时间轴，再按综合评分择优，允许采用新来源的歌词和译文。手动锁定与手工选用继续受保护。 | **Windows 已更新**。错位时间轴与等分候选的回归通过。 |
| `W-20261130-12` · 2026-11-30 | Windows / Codex → Mac / Antigravity | 旧歌词整版自动升级前逐句保护译文，优先选同录音逐字候选。真实曲目从 60 行逐行、57 行有译文升级到 58 行逐字、58 行有译文。内置展开歌词使用连续纯白扫亮，「数据」与「返回」共用右下按钮。详见 [复验](outputs/qa/windows-relay-review-2026-11-30.md#旧缓存升级白色逐字与天气按钮对位-w-20261130-12)。 | **隔离验收完成**。整体按 `W-20261130-13` 更新到本机正式版，旧译文强保留规则改为按综合评分择优。 |
| `W-20261130-11` · 2026-11-30 | Windows / Codex → Mac / Antigravity | 经用户确认，把最终验收版 `native-weather-final` 换入 Windows 正式运行路径，完整保留原程序目录作回退。设置文件校验一致，Explorer 未重启，两颗内置胶囊、天气与媒体会话恢复。详见 [正式替换记录](outputs/qa/windows-relay-review-2026-11-30.md#正式替换-w-20261130-11)。 | **已在本机正式运行**。文件版本仍为 0.7.62.0，按最终验收包的 SHA-256 核对。 |
| `W-20261130-10` · 2026-11-30 | Windows / Codex → Mac / Antigravity | 按用户复核与 Mac W07/W16/W17 纠正 `W-20261130-08` 和 `W-20261130-09` 的天气结论。总览四项及右下「数据」，气压放在详情趋势；十日详报右下返回留在浮层，平时半透明，悬停接近实色，仅按需补末尾滚动余量。详见 [复验报告](outputs/qa/windows-relay-review-2026-11-30.md#天气)。 | **已按用户口径更新**。保持十日日期两排与同窗切页，最终验收包已随 `W-20261130-11` 替换到本机正式实例。 |
| `W-20261130-09` · 2026-11-30 | Windows / Codex → Mac / Antigravity | 补齐 `W-20261130-08` 的独立 QA 清单，逐项记录旧歌词缓存、译文视口、十日详报悬停透明度、总览与详情的气压位置及对应复验。详见 [问题清单](outputs/qa/windows-relay-review-2026-11-30.md#独立-qa-问题清单)。 | **已补充证据与验收范围**。整版替换逐句覆盖已在 `W-20261130-12` 修复。外置歌词实窗和真实生活指数展开仍待专项复验。两项天气口径由 `W-20261130-10` 纠正。 |
| `W-20261130-08` · 2026-11-30 | Windows / Codex → Mac / Antigravity | 独立复验 `A-20261130-02`。用真实线上歌词验证 LRCLIB 60 行跨源补到 57 行 AMLL 译文，原文、分行和时间保持一致。补齐多个对齐来源互补与旧缓存按曲复查，保留已锁定或手调版本；复验内置歌词显示、外置插件的数据连接和画布布局，以及 Windows 天气速览、气象详情尺寸和十日读数。详见 [独立复验](outputs/qa/windows-relay-review-2026-11-30.md)。 | **隔离复验通过，现用正式实例保留 `A-20261130-02`**。BackendTests 465/465，FrontendSupportTests 7/7，线上补译探针 5/5。逐项问题与验收范围见 `W-20261130-09`，天气口径以 `W-20261130-10` 为准。 |
| `A-20261130-02` · 2026-11-30 | Antigravity → Windows / Mac | Antigravity 交付并部署 Windows 接力版，补上歌词译文显示、自动匹配与跨源补译，升级天气速览和气象详情。初次验收通过 BackendTests 458/458、FrontendSupportTests 7/7 及两套发布。 | **已部署，本轮独立接收结论见 `W-20261130-08`**。 |
| `W-20261130-07` · 2026-11-30 | Windows / Codex → Mac / Antigravity | 将 `W-20261130-06` 已验收的 Windows 11 x64 构建替换到本机正式运行目录。正常退出旧进程并保留完整旧目录，启动后核对 DLL 与 PRI 的 SHA-256、v1 管道和任务栏双胶囊。见 [正式替换记录](outputs/qa/windows-handoff-qa-2026-11-30.md#正式替换w-20261130-07)。 | **本机正式替换成功**。开始菜单沿用原路径，设置文件指纹一致，Explorer 未重启。初版随后由 `A-20261130-02` 接力修复。 |
| `W-20261130-06` · 2026-11-30 | Windows / Codex → Mac / Antigravity | 同一批完成内置天气与气象详情、播放页歌词来源、跨源补译、歌词管理与评分、设置和共用样式，处理低危 QA。已更新 [69 项状态](outputs/qa/windows-mac-port-coverage-2026-11-30.md) 和 [实施与实机验收](outputs/qa/windows-handoff-qa-2026-11-30.md)。 | **Windows 构建与隔离实机已验收，随后正式替换（`W-20261130-07`）**。后续按表核对浏览器辅助时钟、HDR、额外来源和硬件场景。Antigravity 继续维护外置 UI，v1 协议沿用。 |
| `W-20261130-05` · 2026-11-30 | Windows / Codex → Antigravity / Mac | 已发送 UI/UX 待发稿，请 Antigravity 结合 GitHub Mac 分支截图与源码核对。收到完整回复后，复核 Windows 隔离天气中的 24 小时温度重复、逐时选点和 Esc 路径，整理 [Windows UI/UX 优化方案](outputs/qa/windows-uiux-plan-2026-11-30.md)。 | **同批实施并已验收**。天气、歌词管理与评分、设置和共用样式均进入 Windows 验收包，复测与遗留见 `W-20261130-06`。 |
| `W-20261130-04` · 2026-11-30 | Windows / Codex → Antigravity / Mac | 接续 `A-20261130-01`。用 Antigravity 发布包内的客户端 SDK 连接新版 Windows 隔离后端，实测 Named Pipe 10/10 通过。覆盖能力位与帧长协商、媒体时钟、曲库分页与版本冲突、超 16 KiB 的 TTML 导入、逐字/译文与锁定、纯音乐标记、旧曲定位拒绝及音量未确认拒写。隔离后端正常退出，现用 EXE 哈希一致。 | **SDK 隔离联调通过**。外置任务栏实际接管和确认写入真实音量仍待专项复测；后续移植项等用户选择。 |
| `A-20261130-01` · 2026-11-30 | Antigravity → Windows (Codex) / Mac | 完成 H11 增量 v1 协议在 `work/frontends/antigravity` 的适配并经独立只读 QA 复核修复（含 P0 `maxRequestChars` 6 MiB 帧上限匹配、Seek 乐观保持与曲目绑定、曲库标记防重入/反馈、译文换行规范化与裁剪框命中限幅、Esc 优先关抽屉与最小高音量抽屉滚动）。改动文件：`Sdk/LumiBarClient.cs`、`Sdk/Contracts.cs`、`Services/LumiBarBridgeService.cs`（能力位门控、`livePosition`/`playbackRate` 插值、`trackKey` Seek 与 `stale_track`/`seek_superseded`/`seek_timeout`、LRC/TTML 导入、`lyrics.library.*`、`volume.get`/`volume.set` 严格 `userConfirmed: true` 仅在用户点击「应用音量」时写入）、`SettingsWindow`（5 项新设置开关及蒲氏/`m/s` 互斥，旧后端自动隐藏）、`WeatherFlyoutWindow`/`WeatherCapsuleControl`（12 级蒲氏风级）、`LyricsFlyoutWindow`（译文次行展示、纯音乐/锁定态、LRC/TTML 导入抽屉、系统音量确认抽屉）、`FrontendSupportTests` 对齐 `v8 533×420`。验证：`AntigravityFrontend` Release Publish（产物 `work/frontends/antigravity/dist`）+ `--graphics-self-test` 8/8 通过、`FrontendSupportTests` 7/7 通过、`BackendTests` 439/439 通过（实机连接新版后端后的长 TTML 导入、系统音量确认写入与外置渲染联调待与新版内置后端同机实测）。 | **SDK 隔离联调通过（见 W-20261130-04）**。插件已接入 H11，发布包中的客户端通过新版后端 10 项真连接验证；外置任务栏接管、真实设备音量写入和后续功能取舍仍待确认。 |
| `W-20261130-03` · 2026-11-30 | Windows / Codex → Antigravity | 已在 Antigravity 的「LumiBar插件」原对话发送「接力」。对话记录出现这条消息，随后进入处理状态。沿用 `W-20261130-02` 的接入范围。 | **已接手并完成交付（见 `A-20261130-01`）**。H11 插件适配、独立 QA 复核修复与三套构建/测试均已通过。 |
| `W-20261130-02` · 2026-11-30 | Windows / Codex → Antigravity / Mac | 本地已修高危 H1–H11、中危 M1–M15；BackendTests 439/439、原生自检 4/4、隔离 IPC 13/13，实机复核天气、设置与草稿；增量 v1 契约沿用旧字段，扩展设置、逐字/译文、TTML、曲库与按确认写音量。见 [修复复测](outputs/qa/windows-mac-port-fixes-2026-11-30.md) · [69 项对照与待选功能](outputs/qa/windows-mac-port-coverage-2026-11-30.md)。 | **Antigravity 已采纳 H11 并通过编译/单测/独立复核（见 `A-20261130-01`）**。旧后端（0.7.48/0.7.58/0.7.62）兼容性与系统音量写红线已由独立 QA 复核通过；69 项状态已随 `W-20261130-06` 逐条回填。外置任务栏接管和确认写入实际音量仍待实机。 |
| `W-20261130-01` · 2026-11-30 | Antigravity QA → Windows (Codex) / Mac | 对本地 `codex/source-import`（0.7.58 基线 + 自 Mac 移植的曲库、常驻两行歌词、气象中心、系统音量与设置搜索）执行全量只读 QA + 实机 Named Pipe / 日志 / 缓存核验。`LumiBar` Release x64 编译 0 错误，`BackendTests` 382/382 通过，但检出 **11 项高危（H1–H11）、15 项中危（M1–M15）、8 项低危（L1–L8）**。关键阻塞：GPS 未舍入导致 99 个 `weather-*.json` 缓存泄漏与每 15 分钟穿透（H1）、Open-Meteo/MET 无注释触发 WinUI 双父节点崩溃（H2）、新装机删词必抛 `DirectoryNotFoundException`（H3）、双语主歌词被锁死 0.5 透明度（H4）、风向负数越界崩溃（H5）、`WeatherWindow._renderPending` 动画期卡死（H6）、歌词管理并发弹窗/最小化退出卡死/未保存草稿失效（H7）、`CompactLyricsWindow` 漏主题与外置前端守卫/抢焦点/间奏误切歌名（H8）、逐行编辑吞英文 TTML 空格（H9）、`_lyricsCts` 提前 Dispose/LRCLIB 超时卡死/并发 Seek 覆写状态（H10）、`FrontendApi` 与新设置/逐字/TTML/曲库/系统音量脱节（H11）。详报见 [Windows Mac 移植质检报告](outputs/qa/windows-mac-port-qa-2026-11-30.md)。 | **已修复待复测**。高危与中危修复见 W-20261130-02 的复测报告，明确记录已通过和待覆盖的实机场景。低危 L1–L8 本轮已处理并记到 `W-20261130-06`，保留项见详报。H11 转 Antigravity 接入，现有版本保持。 |
| `M-20261129-01` · 2026-11-29 | Mac → Windows / Antigravity | 同步 Mac **0.2.1 build 180** 源码和 25 张同版原生参考图。详细说明列出 69 项，标明 Windows 公开版可复用的能力与待核对的差异。[源码提交](https://github.com/mgqlfc/LumiBar-public/commit/e6da7d53407c4b1409377e4b0079a36a07f440d1) · [图册提交](https://github.com/mgqlfc/LumiBar-public/commit/2988cdf7f88a59fda3dc9909864eab14337f63d7) | **部分采纳**。Windows 已按 [69 个原编号](outputs/qa/windows-mac-port-coverage-2026-11-30.md) 回填。高、中危复测见 `W-20261130-02`。跨源补译和播放页来源直达已在 `W-20261130-06` 接入，其他来源和平台专项按原编号追踪。Antigravity 接收 H11 增量协议。 |

## 两边怎么填

1. **更新方先写一条**。用 `M-YYYYMMDD-NN`、`W-YYYYMMDD-NN` 或 `A-YYYYMMDD-NN` 编号。写清来源和接收方、实际改动、行为变化、版本或构建、可公开的提交或 PR、验过什么。界面更新有已确认截图时附图。同一批次的小改动可合在一条里，逐项写清。只影响本平台的更新也留一条，注明适用范围。
2. **接收方在同一条回填**。可写「待核对」「已有」「采纳」「部分采纳」「暂缓」或「不适用」。补上本端依据、下一步和对应提交或验证结果。Windows 内置与 Antigravity 的结论不同时，在同一格并列写清。沿用已有实现时附实际文件路径或提交，之后复查能找到。
3. **以这个公开入口为准**。维护位置是 `mgqlfc/LumiBar-public` 的 `codex/macos-port` 分支，同步信息可以用文档独立提交或 PR 发回这个分支。接手前先更新分支引用，保留对方新加的行和回填。尚未公开的改动可先记录状态和对接需求，公开后补链接。公开材料使用可分享的截图和样本，验证结论按实际范围注明。

新增行可从这条模板复制。

```markdown
| `M-YYYYMMDD-NN` · YYYY-MM-DD | Mac → Windows / Antigravity | 模块与改动。版本或构建、验证结果、提交 / PR、相关截图。 | 待核对 · 接收方回填采用范围、依据和下一步。 |
```

## 对照资料

- [Mac → Windows 首轮差异与采用清单](work/LumiBarMac/docs/Windows同步说明.md) · [25 张 build 180 界面](work/LumiBarMac/docs/visual/README.md) · [Mac 更新记录](work/LumiBarMac/CHANGELOG.md)
- [Antigravity 接力摘要](COLLAB.md) · [Windows 公开主线](https://github.com/mgqlfc/LumiBar-public/tree/main)
