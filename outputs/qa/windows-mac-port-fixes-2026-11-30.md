# Windows Mac 移植 QA 修复与复测

2026-11-30 · W-20261130-02 · 接续 W-20261130-01

范围为 Windows 内置 WinUI、共享后端和 v1 接口契约。测试使用同一台 Windows 机器上的隔离配置。用户当前版本暂留 0.7.62。源码位于本地 codex/source-import 工作树，基础提交为 1f38c26。Antigravity 的交互界面另由插件维护者接入。

## 逐项处理

| 编号 | 处理结果 | 主要代码 |
| --- | --- | --- |
| H1 | 缓存坐标按统一精度取键，兼容旧文件并限量淘汰。同一定位桶沿用当前预报和更新时间。 | WeatherRequestIdentity、WeatherCache、App 定位 |
| H2 | 按有无来源注释分别创建普通文本或可点击按钮，避免 WinUI 元素挂到两个父节点。 | WeatherWindow |
| H3 | 先持久化删除记录，再清理历史歌词文件。缓存目录从未创建也能删词。 | LyricLibraryStore、LyricsService |
| H4 | 活跃状态应用到原文/译文容器，原文高亮与译文层级各自生效。 | MusicWindow |
| H5 | 风向先校验有效值并归一化，负数及超过一圈均可安全转换。 | WindUnits、天气浮窗 |
| H6 | 动画完成后补做延期的天气重排，阻止尺寸计算重入。 | AnimatedReveal、WeatherWindow |
| H7 | 曲库弹窗串行；最小化有草稿时恢复再提示；编辑冲突保留草稿并让用户决定。 | LyricLibraryWindow、App 退出 |
| H8 | 常驻歌词同步主题、字体和玻璃，外部接管时隐藏，窗口不抢焦点；区分前奏、间奏和匹配过程。 | CompactLyricsWindow、App、Native |
| H9 | 逐字编辑保留英文间隔、译文和原段落结束时间；单词最后唱音与段落结束分别保存。 | TimedLyrics、LyricDocument、逐行编辑器 |
| H10 | 每次歌词任务自己回收取消源；区分真正取消和请求超时。后到的定位作废旧定位，同曲时长缺失可回退。 | App、MediaService、MediaRules |
| H11 | v1 增量提供五项设置写入、媒体时钟、逐字/译文、TTML、曲库和音量协议；旧 LRC 和无曲目键 Seek 继续支持。 | FrontendApi、FrontendPortContract、FrontendPipeServer、contracts.d.ts |
| M1 | 城市时区保留、当地今明天、过期实况、预警/天文时间归一；公共天气源缓存最多 48 小时逐时值。和风代理的上游长度仍由服务端提供。 | WeatherClock、WeatherService、WeatherCenterView |
| M2 | 切城先设更新状态，延后旧响应；失败可重试，禁止定位权限后停止轮询，目录跳转尊重手动滚动。 | App、WeatherWindow、WeatherCenterView |
| M3 | 降水轴文字不向左侵入，单点可见，跳过非有限值和空序列。 | RainPreview、WeatherTrendChart、HourlyForecastView |
| M4 | 空值和空时间序列隔离，Open-Meteo 无效数据可继续走 MET 回退。 | WeatherService、PublicWeatherPayload |
| M5 | 温度范围和预警按真实宽度约束，速览使用目标显示器工作区，忽略陈旧或损坏封面。 | WeatherWindow、WeatherAlertBadge、HoverPreviewWindow |
| M6 | 搜索可定位导出诊断，空结果提示不可选，重复搜索恢复高亮，输入框 Esc 保留设置，自启失败回退。 | SettingsWindow.Search、SettingsWindow、StartupRegistration |
| M7 | 曲库按焦点层级处理 Esc，中文输入组词时优先交给输入法。 | LyricLibraryWindow |
| M8 | 恢复最小化曲库、同步系统明暗标题栏，设置入口保留设置窗。 | LyricLibraryWindow、App |
| M9 | 窄窗显示批处理停止按钮，已调整计数跟随本曲时移；停止跟随只停滚动，封面晚到更新右栏。 | LyricLibraryWindow、FrontendApi |
| M10 | 卡拉 OK 与强调色同步、按播放状态驱动封面效果、暂停减少位置刷新，音量菜单失焦防误关。 | MusicWindow、Visuals、App |
| M11 | 大字号预览两行完整，离开设置停预览，隐藏歌词窗延迟重排。 | SettingsWindow、SettingsWindow.Previews、MusicWindow |
| M12 | 不可读的媒体会话单独跳过，播放/随机/循环有超时。 | MediaService |
| M13 | 时长未知、视频和未确认网页不自动建曲库记录；手动导入锁定。定位当前曲沿用同一入库资格。 | MediaRules、LyricsService、LyricLibraryWindow |
| M14 | 旧专辑图延迟复查，时间标签只认 ASCII 数字，AMLL 取消不占冷却窗口，单个候选失败时保留余项。 | MediaService、OnlineLyricCatalog、LRC/TTML |
| M15 | 紧凑歌词无时标的空格不拖住后半段，曲库过滤损坏条目并减少全局锁等待。 | CompactLyricRules、LyricLibraryStore |

## 测试记录

- Windows Release x64 自包含构建成功，LumiBar.dll SHA-256 为 24A22562FE365476E3CF3552F64DB3B8B35CF326C9639DFE0EFBB9FD9A6F40D6。0 个编译错误，NuGet 漏洞索引有一条离线警告 NU1900。
- BackendTests 439/439。覆盖旧 IPC 帧与长 TTML、多帧连续读取、设置字段、曲目键、音量确认、歌词缓存删除、草稿相关数据边界、天气缓存复用与清理、时区/缺值/风向、媒体资格和定位回执。
- 最终 WinUI 原生自检 4/4。隔离原生进程的 Named Pipe 实测 13/13，覆盖 v1 能力、五项设置、超旧帧限制的真实 TTML 导入与锁定、逐字/译文传输、曲库分页及防旧写、曲目不符拒绝定位、读默认设备和未确认拒绝写音量。隔离进程正常关闭。
- 独立开发复核找出偏移写入后曲库计数滞后、蒲氏与旧风速选项冲突、定位超时错报和人工定位创建幽灵记录四处问题。已将偏移联动合并为单一入口，补互斥、超时错误区分和入库资格复核。
- 实机隔离天气：无来源注释的预报可打开；打开加号后输入「北京」，已保存城市完整显示且可点。点选后折叠搜索，出现刷新状态，随后显示真实和风五日预报。气象详情可直达十日、读取天文数据并返回五日。
- 实机隔离设置：无结果提示不可选，Esc 清空且焦点退回导航；搜索「导出诊断」跳到真实按钮。通过「音乐与歌词 → 歌词管理」打开后，两窗均保留，曲库及其草稿确认留在上方。
- 实机隔离曲库：切曲时只弹一个未保存提示；最小化曲库后请求退出，原窗恢复并显示原草稿。逐行 TTML 编辑保留英文空格和译文。显式段落结束时间由新增回归覆盖。
- 普通用户独立走查：从默认曲库搜索到一首歌，打开本地候选空态，取消后保留筛选；新增草稿后，取消编辑与关闭窗口均只出现一个确认，继续编辑后保留三行草稿。此走查使用隔离样本，未联网查询或写正式曲库。
- 已有在用媒体会话，同机静音双 Seek 夹具按保护条件退出。并发定位已有逻辑与回执回归，真实播放器并发命令尚待复测。中文输入法组词、系统音量写入、多屏和外置渲染接手也待复测。

## 给 Antigravity 的接口约定

先读 hello 的能力位。timedLyricWords、ttmlImport、lyricLibrary、systemVolume、trackBoundSeek 都是 v1 可选增量。state.get 继续提供原字段。歌词额外提供 words、vocalEnd、translation、translationSource、instrumental、locked；没有有效时间用 null。媒体额外提供 kind、livePosition、playbackRate。

- media.seek 可带 trackKey。收到 stale_track 时重读状态，seek_superseded 表示旧操作让位，seek_timeout 表示播放器未及时完成。
- lyrics.import 的 format 可省略为 lrc，ttml 使用显式 format。歌词正文以 1 MiB UTF-8 为上限，同时遵守 hello 公告的 JSON 帧上限。
- lyrics.library.list 支持 offset、limit、query。lyrics.library.get 用 trackKey。lyrics.library.setFlags 接收 trackKey、expectedUpdated 和 locked/instrumental 至少其一。stale_lyrics 时刷新记录再交给用户操作。
- volume.get 只读当前设备。volume.set 要求 deviceId 和 0–1 的 level，且只能在用户明确确认后带 userConfirmed: true。启动、设置同步、切歌、设备切换和重连都不写音量。
- windBeaufort 与 windMetersPerSecond 互斥。旧客户端只写 windMetersPerSecond 时切出蒲氏风级。

## 范围与后续

低危 L1–L8 保留原报告编号。跨源自动补译、播放页直接切换歌词来源及其他功能缺项等用户选定后开发。完整列表见 [69 项移植对照与待选功能](windows-mac-port-coverage-2026-11-30.md)。
