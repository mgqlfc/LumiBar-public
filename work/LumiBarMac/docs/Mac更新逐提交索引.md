# Mac 逐构建与逐提交索引

2026-11-29 · [返回 Windows 同步说明](Windows同步说明.md)

范围为 GitHub Mac 基线 0.1.54 build 101 的 `2521046` 之后，到本机 build 180 的验收记录 `94dd64d` 为止。用于构建的是 `50f2c96`。以下按本地质检仓库的原始顺序，从旧到新记录全部 323 个提交，包括预览、QA、文档、改名、像素级打磨及后来撤销的方案。

版本节点来自 Info.plist 的实际变更。它说明该提交改变了源码里的构建号，安装和预览记录以接力本为准。部分独立预览仅记录在接力或候选文件中；未跳到的数字没有补造发布记录。提交英文标题使用 Git 原文，末列为改动文件名。这些短提交号对应 Mac 的本地质检历史。Windows 可从公开 Mac 分支检视最新文件，或对比该分支与 0.1.54。持有 Mac 质检仓库时，核对某个小改动可从项目根目录运行 `git -C .qa-git/0.1.55 show <短提交号>`。

## 构建号对照

| 版本 | 构建 | 设置构建号的提交 | 记录状态 |
| --- | ---: | --- | --- |
| 0.1.54 | 101 | `2521046` | 公开 Mac 基线 |
| 0.1.55 | 102 | `153d8f1` | 源码节点，部署范围见接力或更新记录 |
| 0.1.55 | 103 | `93835fd` | 字体独立预览记录 |
| 0.1.55 | 104 | `56ae1ec` | 源码节点，部署范围见接力或更新记录 |
| 0.1.55 | 105 | `5aed6f7` | 源码节点，部署范围见接力或更新记录 |
| 0.1.55 | 106 | `959823c` | 源码节点，部署范围见接力或更新记录 |
| 0.1.55 | 107 | `0ac8775` | 源码节点，部署范围见接力或更新记录 |
| 0.1.55 | 108 | `721db37` | 源码节点，部署范围见接力或更新记录 |
| 0.1.55 | 109 | `fb384a7` | 源码节点，部署范围见接力或更新记录 |
| 0.1.55 | 110 | `f11ef2a` | 源码节点，部署范围见接力或更新记录 |
| 0.1.55 | 111 | `3af02ba` | 源码节点，部署范围见接力或更新记录 |
| 0.1.55 | 112 | `ca846d1` | 源码节点，部署范围见接力或更新记录 |
| 0.1.55 | 113 | `aeb2195` | 源码节点，部署范围见接力或更新记录 |
| 0.1.55 | 114 | `26b404b` | 源码节点，部署范围见接力或更新记录 |
| 0.1.55 | 115 | `c5a1acb` | 源码节点，部署范围见接力或更新记录 |
| 0.1.55 | 116 | `fd9aba1` | 源码节点，部署范围见接力或更新记录 |
| 0.1.55 | 117 | `fc8868c` | 源码节点，部署范围见接力或更新记录 |
| 0.1.55 | 118 | `eeaea68` | 第三阶段 QA 候选 |
| 0.2.0 | 119 | `acbba5b` | 源码节点，部署范围见接力或更新记录 |
| 0.2.0 | 120 | `85c0aeb` | 源码节点，部署范围见接力或更新记录 |
| 0.2.0 | 121 | `53bbe33` | 源码节点，部署范围见接力或更新记录 |
| 0.2.0 | 122 | `7ce447b` | 源码节点，部署范围见接力或更新记录 |
| 0.2.0 | 123 | `e166242` | 源码节点，部署范围见接力或更新记录 |
| 0.2.0 | 124 | `ac36ad9` | 源码节点，部署范围见接力或更新记录 |
| 0.2.0 | 125 | `4b3c5cc` | 源码节点，部署范围见接力或更新记录 |
| 0.2.0 | 126 | `10ed8b9` | 源码节点，部署范围见接力或更新记录 |
| 0.2.0 | 127 | `ac5e050` | 源码节点，部署范围见接力或更新记录 |
| 0.2.0 | 128 | `2e2b2a6` | 源码节点，部署范围见接力或更新记录 |
| 0.2.0 | 129 | `5060428` | 源码节点，部署范围见接力或更新记录 |
| 0.2.0 | 130 | `63f0987` | 源码节点，部署范围见接力或更新记录 |
| 0.2.0 | 131 | `b6236c8` | 源码节点，部署范围见接力或更新记录 |
| 0.2.0 | 132 | `1dbc29a` | 源码节点，部署范围见接力或更新记录 |
| 0.2.0 | 133 | `dfd99b6` | 源码节点，部署范围见接力或更新记录 |
| 0.2.0 | 134 | `f023a33` | 源码节点，部署范围见接力或更新记录 |
| 0.2.0 | 135 | `d7dae4e` | 源码节点，部署范围见接力或更新记录 |
| 0.2.0 | 136 | `4e98425` | 源码节点，部署范围见接力或更新记录 |
| 0.2.0 | 137 | `131a738` | 源码节点，部署范围见接力或更新记录 |
| 0.2.0 | 138 | `c61d223` | 源码节点，部署范围见接力或更新记录 |
| 0.2.0 | 139 | `c1d43d2` | 源码节点，部署范围见接力或更新记录 |
| 0.2.0 | 140 | `d8aa389` | 源码节点，部署范围见接力或更新记录 |
| 0.2.0 | 141 | `32fefa4` | 源码节点，部署范围见接力或更新记录 |
| 0.2.0 | 142 | `92ef77e` | 源码节点，部署范围见接力或更新记录 |
| 0.2.1 | 155 | `b974143` | 新设置正式部署 |
| 0.2.1 | 157 | `6e0376e` | 网页筛选正式部署 |
| 0.2.1 | 158 | `a5b0e4e` | 源码节点，部署范围见接力或更新记录 |
| 0.2.1 | 159 | `ca6e400` | 源码节点，部署范围见接力或更新记录 |
| 0.2.1 | 160 | `e9dd74c` | 源码节点，部署范围见接力或更新记录 |
| 0.2.1 | 162 | `89ddfe7` | 源码节点，部署范围见接力或更新记录 |
| 0.2.1 | 163 | `ea1eb74` | 源码节点，部署范围见接力或更新记录 |
| 0.2.1 | 164 | `7969b2d` | 网页播放修复正式部署 |
| 0.2.1 | 165 | `49058b6` | 源码节点，部署范围见接力或更新记录 |
| 0.2.1 | 166 | `3e531b8` | 歌词管理独立预览 |
| 0.2.1 | 167 | `3f0989e` | 歌词管理首轮正式部署 |
| 0.2.1 | 168 | `80839a6` | 歌词管理第二轮独立预览 |
| 0.2.1 | 169 | `92abb33` | 分隔线独立预览 |
| 0.2.1 | 170 | `5873765` | 歌词管理第二轮正式部署 |
| 0.2.1 | 171 | `6443406` | 播放空态正式部署 |
| 0.2.1 | 172 | `c571dd2` | 源码节点，部署范围见接力或更新记录 |
| 0.2.1 | 173 | `79a150d` | 源码节点，部署范围见接力或更新记录 |
| 0.2.1 | 174 | `f244a78` | 多选和标签正式部署 |
| 0.2.1 | 175 | `d252a9c` | 百分制正式部署 |
| 0.2.1 | 176 | `f00e9dd` | 整数评分正式部署 |
| 0.2.1 | 177 | `d72c8d6` | 标签和播放条正式部署 |
| 0.2.1 | 178 | `c42180c` | 纯音乐/全选正式部署 |
| 0.2.1 | 179 | `af4f123` | 纯音乐边界正式部署 |
| 0.2.1 | 180 | `0040c15` | 本次对照的本机正式版 |

设置预览 148、150、151、154 与网页筛选预览 156 的记录在[接力本](../../../COLLAB.md)。[Mac 更新记录](../CHANGELOG.md)保留各阶段面向用户的说明。

## 提交明细

### 102–104 · 首轮 QA、定位、退出与绘制

| 提交 | 日期 | 原提交说明 | 文件 |
| --- | --- | --- | --- |
| `283f0e4` | 2026-11-25 | Restore Command Line Tools compatibility for SwiftUI state | `AppleMusicSourceSettings.swift`, `LyricExportPanel.swift`, `LyricLibraryControls.swift`, `LyricLibraryEditor.swift`, `LyricLibraryView.swift`, `NotchLyricsPanel.swift` |
| `f59c890` | 2026-11-25 | Reduce idle menu-bar rendering and suspend it during display sleep | `App.swift`, `SurfaceStyle.swift` |
| `43d59fd` | 2026-11-25 | Cache expanded lyric layout and pause its playback timeline | `AttachedMusicLyrics.swift`, `MusicView.swift` |
| `b18999a` | 2026-11-25 | Enforce media command deadlines and reap owned process groups | `App.swift`, `Media.swift`, `MediaSubprocess.swift`, `SystemMedia.swift` |
| `912ecc8` | 2026-11-25 | Drain queued lyric library writes on normal quit | `App.swift`, `LyricLibrary.swift` |
| `b00690a` | 2026-11-25 | Gracefully fall back when a weather proxy URL cannot be assembled | `Weather.swift` |
| `dcde8e7` | 2026-11-25 | Cancel library lookups on close and restore minimized library windows | `App.swift`, `LyricLibraryView.swift` |
| `2bfbd0f` | 2026-11-25 | Use distinct expanded lyric row identities at shared timestamps | `MusicView.swift` |
| `3d5e40b` | 2026-11-25 | Respect the returned Core Audio process list length | `Spectrum.swift` |
| `ceb94ba` | 2026-11-25 | Guard duplicate location requests and show location progress | `Models.swift`, `WeatherView.swift` |
| `153d8f1` | 2026-11-25 | Record macOS 0.1.55 build 102 | `CHANGELOG.md`, `Info.plist` |
| `498c1f6` | 2026-11-25 | Split upcoming compact lyrics before they are sung | `CHANGELOG.md`, `NotchLyricsPanel.swift` |
| `9a6a49a` | 2026-11-25 | Unify weather hover card label typography | `WeatherView.swift` |
| `93835fd` | 2026-11-25 | Record weather typography preview build 103 | `CHANGELOG.md`, `Info.plist` |
| `6e5d4e0` | 2026-11-25 | Require atomic commits in the local QA checkout | `AGENTS.md` |
| `01ca9d6` | 2026-11-25 | Bound weather location requests and share the settings progress state | `Appearance.swift`, `Models.swift` |
| `b79b4f2` | 2026-11-25 | Close stale lyric candidate dialogs before hiding the library | `LyricLibraryView.swift` |
| `0124b69` | 2026-11-25 | Bring the lyrics library to the active Space | `App.swift` |
| `9dac017` | 2026-11-25 | Finish lyric writes within the AppKit delayed-quit deadline | `App.swift`, `LyricLibrary.swift` |
| `15c6eac` | 2026-11-25 | Rasterize menu-bar weather glow directly with Core Graphics | `App.swift`, `SurfaceStyle.swift` |
| `56ae1ec` | 2026-11-25 | Record macOS QA build 104 | `CHANGELOG.md`, `Info.plist` |

### 105–109 · 交互基准、封面流光与天气/音乐弹窗

| 提交 | 日期 | 原提交说明 | 文件 |
| --- | --- | --- | --- |
| `a797ed7` | 2026-11-25 | Document Mac behavior and keep acceptance expectations current | `AGENTS.md`, `MACOS_BEHAVIOR.md` |
| `cd9ebd0` | 2026-11-25 | Commit completed track deletions before replying to system quit | `LyricLibrary.swift`, `Models.swift` |
| `077ef7b` | 2026-11-25 | Specify shared pause glow behavior for compact lyrics | `MACOS_BEHAVIOR.md` |
| `b12e6e7` | 2026-11-25 | Record continuous lyric glow on resume and track changes | `MACOS_BEHAVIOR.md` |
| `2b67372` | 2026-11-25 | Brake compact lyric glow smoothly on pause and resume | `MACOS_BEHAVIOR.md`, `Models.swift`, `MusicView.swift`, `NotchLyricsPanel.swift` |
| `597d450` | 2026-11-25 | Crossfade compact lyric glow when new cover art arrives | `MACOS_BEHAVIOR.md`, `Models.swift`, `NotchLyricsPanel.swift` |
| `9e340d7` | 2026-11-25 | Specify weather-independent music capsule controls | `MACOS_BEHAVIOR.md` |
| `ca90333` | 2026-11-25 | Clear pending compact cover when track artwork is cancelled | `Models.swift` |
| `5aed6f7` | 2026-11-25 | Record macOS compact glow build 105 | `CHANGELOG.md`, `Info.plist` |
| `ee28626` | 2026-11-25 | Specify the music capsule cover-click transport interaction | `MACOS_BEHAVIOR.md` |
| `1ec030d` | 2026-11-25 | Keep menu-bar playback commands in the original media session | `Models.swift`, `SystemMedia.swift` |
| `3344a5e` | 2026-11-25 | Add compact floating glass playback controls to the music capsule | `MACOS_BEHAVIOR.md`, `App.swift`, `MusicTransportStrip.swift`, `MusicView.swift` |
| `959823c` | 2026-11-25 | Record macOS music transport build 106 | `CHANGELOG.md`, `Info.plist` |
| `8f43530` | 2026-11-25 | Preserve the last playback icon during media handoff | `MusicTransportStrip.swift` |
| `8d884d2` | 2026-11-25 | Morph the music info card into a top-anchored glass transport | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `App.swift`, `MusicTransportStrip.swift`, `MusicView.swift` |
| `2a27b8b` | 2026-11-25 | Dismiss playback controls outside their final bounds during the morph | `App.swift` |
| `e9fee64` | 2026-11-25 | Keep the glass morph backing window fixed on its original pixels | `App.swift` |
| `8f765db` | 2026-11-25 | Toggle music playback controls from the capsule cover only | `MACOS_BEHAVIOR.md`, `App.swift`, `MusicTransportStrip.swift`, `MusicView.swift` |
| `45d34aa` | 2026-11-25 | Sequence the music information, glass morph and playback keys | `MACOS_BEHAVIOR.md`, `App.swift`, `MusicTransportStrip.swift`, `MusicView.swift` |
| `566d8d2` | 2026-11-25 | Expand the weather hover card into details in the same glass panel | `MACOS_BEHAVIOR.md`, `App.swift`, `WeatherView.swift` |
| `12b3130` | 2026-11-25 | Remove the pause after the glass settles and guard old weather alert callbacks | `App.swift` |
| `0ac8775` | 2026-11-25 | Record macOS menu bar flyout build 107 | `CHANGELOG.md`, `Info.plist` |
| `550b58c` | 2026-11-25 | Show compact opening progress within the scrolling song title | `MACOS_BEHAVIOR.md`, `Appearance.swift`, `NotchLyricsPanel.swift` |
| `fe04d88` | 2026-11-25 | Follow display refresh during the faster weather expansion | `MACOS_BEHAVIOR.md`, `App.swift`, `WeatherView.swift` |
| `ce9fbac` | 2026-11-25 | Restore hover previews by reversing the top-anchored glass flyouts | `MACOS_BEHAVIOR.md`, `App.swift`, `MusicTransportStrip.swift`, `SurfaceStyle.swift`, `WeatherView.swift` |
| `721db37` | 2026-11-25 | Record macOS build 108 flyout and compact lyric changes | `CHANGELOG.md`, `Info.plist` |
| `a77ca61` | 2026-11-25 | Fade weather details in after the lightweight expansion | `WeatherView.swift` |
| `91a72b5` | 2026-11-25 | Document unchanged compact intro artist typography and color | `MACOS_BEHAVIOR.md` |
| `0af9c85` | 2026-11-25 | Keep weather glass rendering within its rounded outline | `MACOS_BEHAVIOR.md`, `SurfaceStyle.swift` |
| `fb384a7` | 2026-11-25 | Record macOS weather glass build 109 | `CHANGELOG.md`, `Info.plist` |

### 110–114 · 城市、温度、歌词编辑与设置分组

| 提交 | 日期 | 原提交说明 | 文件 |
| --- | --- | --- | --- |
| `014029e` | 2026-11-25 | Keep weather sources and refresh feedback meaningful | `MACOS_BEHAVIOR.md`, `WeatherView.swift` |
| `e70966f` | 2026-11-25 | Keep the add-city button accessible when the list overflows | `MACOS_BEHAVIOR.md`, `WeatherView.swift` |
| `2d6f7b9` | 2026-11-25 | Fit wider forecast highs using the date column whitespace | `MACOS_BEHAVIOR.md`, `WeatherView.swift` |
| `460ac97` | 2026-11-25 | Focus city search and filter saved cities while typing | `MACOS_BEHAVIOR.md`, `WeatherView.swift` |
| `0ce08bf` | 2026-11-25 | Confirm before discarding an unsaved lyric editing session | `MACOS_BEHAVIOR.md`, `App.swift`, `LyricLibraryEditor.swift`, `LyricLibraryView.swift` |
| `06ef462` | 2026-11-25 | Show lyric validation near Save and focus the invalid field | `MACOS_BEHAVIOR.md`, `LyricLibraryEditor.swift` |
| `f11ef2a` | 2026-11-25 | Record the phase-one macOS UI fixes in build 110 | `CHANGELOG.md`, `Info.plist` |
| `3ca4e9a` | 2026-11-25 | Keep legacy scrollbars from shifting the weather city row | `WeatherView.swift` |
| `c18e312` | 2026-11-25 | Balance the ten-day temperatures on either side of the range bar | `MACOS_BEHAVIOR.md`, `WeatherView.swift` |
| `3af02ba` | 2026-11-25 | Record the ten-day forecast alignment in build 111 | `CHANGELOG.md`, `Info.plist` |
| `848041b` | 2026-11-25 | Align both ten-day temperature columns by their units digit | `MACOS_BEHAVIOR.md`, `WeatherView.swift` |
| `ca846d1` | 2026-11-25 | Record forecast units-digit alignment in build 112 | `CHANGELOG.md`, `Info.plist` |
| `fdccaca` | 2026-11-25 | Balance ten-day forecast gaps around the icon and range bar | `MACOS_BEHAVIOR.md`, `WeatherView.swift` |
| `68fa81e` | 2026-11-25 | Keep open weather details through passive display changes | `MACOS_BEHAVIOR.md`, `App.swift` |
| `56f28de` | 2026-11-25 | Align rainfall axis digits before the millimeter unit | `MACOS_BEHAVIOR.md`, `WeatherView.swift` |
| `aeb2195` | 2026-11-25 | Record weather refinements in build 113 | `CHANGELOG.md`, `Info.plist` |
| `27944fa` | 2026-11-25 | Recover interrupted weather transitions after display changes | `App.swift` |
| `e3c0373` | 2026-11-25 | Clamp open weather details to a connected display | `App.swift` |
| `6488a20` | 2026-11-25 | Use the intro artist color for collapsed lyric translations | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `Appearance.swift`, `NotchLyricsPanel.swift` |
| `9ad9bd7` | 2026-11-25 | Let users choose either collapsed translation color | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `Appearance.swift`, `NotchLyricsOptions.swift`, `NotchLyricsPanel.swift` |
| `8d5748e` | 2026-11-25 | Improve contrast for current weather temperature details | `MACOS_BEHAVIOR.md`, `Appearance.swift`, `WeatherView.swift` |
| `1c747c7` | 2026-11-25 | Group macOS settings into readable native cards | `MACOS_BEHAVIOR.md`, `Appearance.swift` |
| `237453a` | 2026-11-25 | Unify hover press and disabled feedback on glass buttons | `MACOS_BEHAVIOR.md`, `Appearance.swift`, `GlassButtonStyles.swift`, `MusicTransportStrip.swift`, `WeatherView.swift` |
| `c0860e3` | 2026-11-25 | Add settings shortcuts proxy reset and dialog backdrop dismissal | `MACOS_BEHAVIOR.md`, `Appearance.swift`, `LyricLibraryControls.swift`, `LyricLibraryView.swift` |
| `8cff3a9` | 2026-11-25 | Preserve button hit targets when applying circular highlights | `GlassButtonStyles.swift`, `MusicTransportStrip.swift`, `WeatherView.swift` |
| `5bb69c8` | 2026-11-25 | Show semantic notices and transient lyric library confirmations | `MACOS_BEHAVIOR.md`, `Appearance.swift`, `AppleMusicSourceSettings.swift`, `FeedbackViews.swift`, `LyricExportPanel.swift`, `LyricLibraryView.swift`, `Models.swift`, `WeatherView.swift` |
| `26b404b` | 2026-11-25 | Record the second macOS UI QA phase in build 114 | `CHANGELOG.md`, `Info.plist` |

### 115–117 · 前奏、HDR、播放时钟与封面

| 提交 | 日期 | 原提交说明 | 文件 |
| --- | --- | --- | --- |
| `3b6fc46` | 2026-11-25 | Keep dialog interior clicks and lock errors inside the lyrics dialog | `LyricLibraryControls.swift`, `LyricLibraryView.swift` |
| `3cf2e1c` | 2026-11-25 | Keep lyric notifications scoped to the current dialog or window | `LyricLibraryView.swift` |
| `dcd7ef5` | 2026-11-25 | Show the first lyric instead of metadata on short intros | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `NotchLyricsPanel.swift` |
| `1db01e2` | 2026-11-25 | Keep exactly two-second intros in the compact lyric path | `NotchLyricsPanel.swift` |
| `9384595` | 2026-11-25 | Allow sub-microsecond rounding on shifted intro timestamps | `NotchLyricsPanel.swift` |
| `95b5603` | 2026-11-25 | Preserve clicking settings labels with native small switches | `Appearance.swift` |
| `b0a1596` | 2026-11-25 | Give the feels-like separator balanced text spacing | `MACOS_BEHAVIOR.md`, `WeatherView.swift` |
| `cf13b74` | 2026-11-25 | Make separator spacing visible in weather detail typography | `WeatherView.swift` |
| `4c64fe0` | 2026-11-25 | Use system font metrics for the weather middle-dot spacing | `WeatherView.swift` |
| `bfa80a3` | 2026-11-25 | Render the illuminated intro title on the HDR lyric layer | `MACOS_BEHAVIOR.md`, `HDRLyricView.swift`, `NotchLyricsPanel.swift` |
| `866adc7` | 2026-11-25 | Ignore track credits when timing the compact title countdown | `MACOS_BEHAVIOR.md`, `LyricCountdown.swift`, `Media.swift`, `NotchLyricsPanel.swift` |
| `ae22fa4` | 2026-11-25 | Keep a true opening lyric that matches the track title | `Media.swift` |
| `c5a1acb` | 2026-11-25 | Record the compact intro refinements in build 115 | `CHANGELOG.md`, `Info.plist` |
| `d19b794` | 2026-11-25 | Require context before skipping an unlabeled opening lyric | `Media.swift` |
| `a6f5c63` | 2026-11-25 | Start the rain trend at the first forecast interval boundary | `MACOS_BEHAVIOR.md`, `WeatherView.swift` |
| `f9063cd` | 2026-11-25 | Apply HDR to the active line of non-word-timed lyrics | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `Appearance.swift`, `AttachedMusicLyrics.swift`, `NotchLyricsPanel.swift` |
| `8dea570` | 2026-11-25 | Verify quiet system media clocks without resetting playback | `MACOS_BEHAVIOR.md`, `Models.swift`, `SystemMedia.swift` |
| `fd9aba1` | 2026-11-25 | Record playback clock verification in build 116 | `CHANGELOG.md`, `Info.plist` |
| `db239d5` | 2026-11-25 | Keep calibration probes clear of in-flight seek confirmation | `Models.swift` |
| `b880a00` | 2026-11-25 | Keep stream playback state authoritative over calibration samples | `Models.swift` |
| `11a67c8` | 2026-11-25 | Retry late system artwork and reject covers from old tracks | `MACOS_BEHAVIOR.md`, `Models.swift`, `SystemMedia.swift` |
| `fc8868c` | 2026-11-25 | Record the track artwork recovery in build 117 | `CHANGELOG.md`, `Info.plist` |

### 118–126 · 第三轮 QA、0.2.0、天气细节与玻璃

| 提交 | 日期 | 原提交说明 | 文件 |
| --- | --- | --- | --- |
| `d10ff09` | 2026-11-25 | Move the add-city action into the favorites heading | `MACOS_BEHAVIOR.md`, `Appearance.swift` |
| `5287154` | 2026-11-25 | Guide first-time weather users to location or city search | `MACOS_BEHAVIOR.md`, `WeatherView.swift` |
| `bd8afb3` | 2026-11-25 | Reject an old cover mislabeled with the new recording | `MACOS_BEHAVIOR.md`, `Models.swift` |
| `f1d5c25` | 2026-11-25 | Mark the current lyric library row with a visible-only spectrum | `MACOS_BEHAVIOR.md`, `LyricLibraryView.swift`, `Spectrum.swift`, `SpectrumColumns.swift` |
| `584485e` | 2026-11-25 | Preview the real compact lyric typography without a playback timer | `MACOS_BEHAVIOR.md`, `Appearance.swift`, `NotchLyricsPanel.swift` |
| `2f481a3` | 2026-11-25 | Open the current song from expanded lyrics when no lyrics were found | `MACOS_BEHAVIOR.md`, `App.swift`, `LyricLibraryEditor.swift`, `LyricLibraryView.swift`, `MusicView.swift`, `NotchLyricsPanel.swift` |
| `033a08d` | 2026-11-25 | Keep the preview and live lyrics in the same system appearance | `NotchLyricsPanel.swift` |
| `b8109de` | 2026-11-25 | Reflect spectrum tap availability without observing audio buffers | `Spectrum.swift` |
| `e12d571` | 2026-11-25 | Allow one extra delayed probe when a stale cover was observed | `MACOS_BEHAVIOR.md`, `Models.swift` |
| `8e36c54` | 2026-11-25 | Resolve the playback marker song once for the sidebar | `LyricLibraryView.swift` |
| `eeaea68` | 2026-11-25 | Identify the Stage 3 QA candidate as build 118 | `CHANGELOG.md`, `Info.plist` |
| `e54d153` | 2026-11-25 | Wait for the first FFT frame before animating the library marker | `App.swift`, `Spectrum.swift` |
| `201c31a` | 2026-11-25 | Keep the lyric preview readable and correctly labeled at larger sizes | `NotchLyricsPanel.swift` |
| `fe8a18a` | 2026-11-25 | Distinguish playing and paused library markers at a glance | `MACOS_BEHAVIOR.md`, `LyricLibraryView.swift` |
| `1c3c2a7` | 2026-11-25 | Record the revised weather metrics preview agreement | `MACOS_BEHAVIOR.md` |
| `d50b40c` | 2026-11-25 | Use Weifang as the weather city search example | `MACOS_BEHAVIOR.md`, `WeatherView.swift` |
| `9769bf9` | 2026-11-25 | Record the weather preview time-label alignment | `MACOS_BEHAVIOR.md` |
| `5f2ffde` | 2026-11-25 | Use color alone for the 24-hour current-time preview | `MACOS_BEHAVIOR.md` |
| `93ec1e7` | 2026-11-25 | Confirm a disputed NetEase cover against the matching catalog album | `MACOS_BEHAVIOR.md`, `Media.swift`, `Models.swift`, `Netease.swift` |
| `0a92e2d` | 2026-11-25 | Add the approved weather metric and chart refinements | `MACOS_BEHAVIOR.md`, `Weather.swift`, `WeatherView.swift` |
| `acbba5b` | 2026-11-25 | Prepare LumiBar 0.2.0 build 119 | `CHANGELOG.md`, `Info.plist` |
| `07cc488` | 2026-11-25 | Show fresh current weather when hourly forecasts start later | `MACOS_BEHAVIOR.md`, `PreviewData.swift`, `Weather.swift`, `WeatherView.swift` |
| `fc0cb3b` | 2026-11-25 | Fill the current hourly marker with its curve color | `MACOS_BEHAVIOR.md`, `WeatherView.swift` |
| `c0780a1` | 2026-11-25 | Keep temperature trends smooth through forecast nodes | `MACOS_BEHAVIOR.md`, `WeatherView.swift` |
| `bfdf619` | 2026-11-25 | Align the quick weather unit glyphs with the AQI circle | `MACOS_BEHAVIOR.md`, `WeatherView.swift` |
| `94973a2` | 2026-11-25 | Route native pointer movement through the rain plot | `App.swift`, `WeatherView.swift` |
| `17452ec` | 2026-11-25 | Use full temperature units in the compact weather readings | `MACOS_BEHAVIOR.md`, `WeatherView.swift` |
| `959d6e1` | 2026-11-25 | Keep the rain hover target on SwiftUI’s default content shape | `WeatherView.swift` |
| `06d4fad` | 2026-11-25 | Track rain chart hover in a nonactivating native panel | `WeatherView.swift` |
| `caea0eb` | 2026-11-25 | Confine AppKit mouse tracking to the rainfall plot | `WeatherView.swift` |
| `2c92caa` | 2026-11-25 | Sample rain hover from the existing menu bar pointer clock | `App.swift`, `WeatherView.swift` |
| `85c0aeb` | 2026-11-25 | Align the quick weather AQI dot with the percent glyph | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `Info.plist`, `WeatherView.swift` |
| `53bbe33` | 2026-11-25 | Restore the original baseline of the quick weather degree symbol | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `Info.plist`, `WeatherView.swift` |
| `584a0e8` | 2026-11-25 | Use brighter Liquid Glass for the weather city choices | `MACOS_BEHAVIOR.md`, `WeatherView.swift` |
| `ed758d5` | 2026-11-25 | Render lyric countdown notes and dots on the shared HDR path | `MACOS_BEHAVIOR.md`, `AttachedMusicLyrics.swift`, `LyricCountdown.swift`, `MusicView.swift`, `NotchLyricsPanel.swift`, `PreviewData.swift` |
| `3fa74b5` | 2026-11-25 | Lift the inactive Liquid Glass lyrics fill slightly | `MACOS_BEHAVIOR.md`, `NotchLyricsPanel.swift` |
| `7ce447b` | 2026-11-25 | Prepare the updated lyrics and glass surfaces as build 122 | `CHANGELOG.md`, `Info.plist` |
| `ebbc4a0` | 2026-11-25 | Align menu bar flyouts to the native status item edge | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `App.swift`, `SurfaceStyle.swift`, `WeatherView.swift` |
| `3e16f51` | 2026-11-25 | Preserve the standalone weather preview margins | `PreviewData.swift`, `SurfaceStyle.swift` |
| `5bf6b7b` | 2026-11-25 | Share the inactive Liquid Glass finish with menu bar flyouts | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `MusicTransportStrip.swift`, `NotchLyricsPanel.swift`, `SurfaceStyle.swift` |
| `e166242` | 2026-11-25 | Align flyouts to the system menu bar rather than the status button | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `Info.plist`, `App.swift` |
| `ac36ad9` | 2026-11-25 | Use the context menu’s one point clearance for flyouts | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `Info.plist`, `App.swift` |
| `4b3c5cc` | 2026-11-26 | Align the quick weather AQI dot to the degree glyph | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `Info.plist`, `WeatherView.swift` |
| `10ed8b9` | 2026-11-26 | Add relative humidity labels to weather details | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `Info.plist`, `WeatherView.swift` |

### 气象中心 · Antigravity 方案、试验及数据融合

| 提交 | 日期 | 原提交说明 | 文件 |
| --- | --- | --- | --- |
| `0910fe8` | 2026-11-26 | Record the in-place weather details interaction | `MACOS_BEHAVIOR.md` |
| `916f84f` | 2026-11-26 | Record full weather data center design coverage | `MACOS_BEHAVIOR.md` |
| `4c344ce` | 2026-11-26 | Record compact weather charts and interactive time navigation | `MACOS_BEHAVIOR.md` |
| `51910c5` | 2026-11-26 | Record neutral glass weather center design criteria | `MACOS_BEHAVIOR.md` |
| `b51e499` | 2026-11-26 | Keep weather warnings in the forecast only | `MACOS_BEHAVIOR.md` |
| `92c1bec` | 2026-11-26 | Adopt Antigravity's production weather data center as the QA baseline | `MACOS_BEHAVIOR.md`, `App.swift`, `Models.swift`, `Weather.swift`, `WeatherDataCenterView.swift`, `WeatherView.swift` |
| `bb30774` | 2026-11-26 | Define the Antigravity weather center QA workflow | `weather-data-center.md` |
| `56955a6` | 2026-11-26 | Record native and data-boundary weather center QA findings | `weather-data-center.md` |
| `ea9d342` | 2026-11-26 | Anchor one weather center toggle across both pages | `MACOS_BEHAVIOR.md`, `WeatherDataCenterView.swift`, `WeatherView.swift` |
| `2a1d6d9` | 2026-11-26 | Use lightweight checks during routine LumiBar edits | `AGENTS.md`, `MACOS_BEHAVIOR.md` |
| `e54ed94` | 2026-11-26 | Record Antigravity weather observation baseline | `Appearance.swift`, `Models.swift`, `Weather.swift`, `WeatherDataCenterView.swift`, `WeatherView.swift` |
| `43f7119` | 2026-11-26 | Share two-hour precipitation outlook across weather flyouts | `MACOS_BEHAVIOR.md`, `Weather.swift`, `WeatherDataCenterView.swift`, `WeatherView.swift` |
| `11eb7b2` | 2026-11-26 | Label the main forecast by its visible five days | `MACOS_BEHAVIOR.md`, `Weather.swift`, `WeatherView.swift` |
| `1f73399` | 2026-11-26 | Keep long precipitation ETAs legible in the hover card | `Weather.swift`, `WeatherView.swift` |
| `7753d9a` | 2026-11-26 | Use the highest two-hour hourly probability on the weather hover card | `MACOS_BEHAVIOR.md`, `Weather.swift`, `WeatherView.swift` |
| `3fb9e93` | 2026-11-26 | Use Open-Meteo's hour-ending precipitation timestamps | `Weather.swift` |
| `68b5ca3` | 2026-11-26 | Keep one-hour rain charts and the original hover probability | `MACOS_BEHAVIOR.md`, `Weather.swift`, `WeatherView.swift` |
| `8318cdb` | 2026-11-26 | Record Antigravity's concurrent life-index labels and order | `WeatherDataCenterView.swift` |
| `89e50af` | 2026-11-26 | Document weather observation and settings integration QA | `weather-observation-qa-2026-11-26.md` |
| `d3ef2af` | 2026-11-26 | Record Antigravity weather integration fixes | `Appearance.swift`, `Models.swift`, `Weather.swift`, `WeatherDataCenterView.swift`, `WeatherView.swift` |

### 127–142 · 气象中心边界、音量方案迭代及媒体分类

| 提交 | 日期 | 原提交说明 | 文件 |
| --- | --- | --- | --- |
| `9b5486b` | 2026-11-26 | Restore track lyric timing buttons and native reset badge | `MACOS_BEHAVIOR.md`, `AttachedLyricsTools.swift`, `AttachedMusicLyrics.swift`, `NotchLyricsPanel.swift` |
| `fca6239` | 2026-11-26 | Place a compact volume slider beside the playback time | `MACOS_BEHAVIOR.md`, `AttachedMusicLyrics.swift`, `MusicView.swift`, `SystemOutputVolume.swift` |
| `0d8dd13` | 2026-11-26 | Use scroll-dependent fades in the weather data center | `MACOS_BEHAVIOR.md`, `WeatherDataCenterView.swift` |
| `a56b25f` | 2026-11-26 | Keep reset targeted to the song shown in the menu | `AttachedLyricsTools.swift` |
| `21585f7` | 2026-11-26 | Open volume above the progress row for in-panel interaction | `AttachedMusicLyrics.swift` |
| `901e81d` | 2026-11-26 | Record weather integration follow-up and remaining edges | `weather-observation-qa-2026-11-26.md` |
| `72cec11` | 2026-11-26 | Align volume icon and track output level with an in-panel slider | `MACOS_BEHAVIOR.md`, `AttachedMusicLyrics.swift`, `MusicView.swift`, `SystemOutputVolume.swift` |
| `2edb7f6` | 2026-11-26 | Keep all forecast slots alongside the live observation | `Weather.swift` |
| `8ae1545` | 2026-11-26 | Reserve a fixed footer below weather data center scrolling | `MACOS_BEHAVIOR.md`, `WeatherDataCenterView.swift`, `WeatherView.swift` |
| `ed1555c` | 2026-11-26 | Reload expanded weather after a proxy change and persist cache provenance | `Models.swift`, `WeatherDataCenterView.swift` |
| `ac5e050` | 2026-11-26 | Advance the local LumiBar build to 127 | `Info.plist` |
| `9809c6d` | 2026-11-26 | Make the entire volume track respond to mouse dragging | `AttachedMusicLyrics.swift` |
| `6f03222` | 2026-11-26 | Record build 127 weather regression results | `weather-observation-qa-2026-11-26.md` |
| `ff63c5e` | 2026-11-26 | Keep the volume readout on one line and dismiss it on outside clicks | `MACOS_BEHAVIOR.md`, `AttachedMusicLyrics.swift`, `MusicView.swift`, `NotchLyricsPanel.swift` |
| `093a4e4` | 2026-11-26 | Float the weather return button above scrolling content again | `MACOS_BEHAVIOR.md`, `WeatherDataCenterView.swift` |
| `2e2b2a6` | 2026-11-26 | Advance the local LumiBar build to 128 | `Info.plist` |
| `364018a` | 2026-11-26 | Prevent incidental weather scrolling when content fits | `MACOS_BEHAVIOR.md`, `WeatherDataCenterView.swift`, `WeatherView.swift` |
| `dad366d` | 2026-11-26 | Exclude bottom spacing when deciding whether weather content fits | `WeatherDataCenterView.swift` |
| `2321663` | 2026-11-26 | Keep weather section titles below the top scroll fade | `MACOS_BEHAVIOR.md`, `WeatherDataCenterView.swift` |
| `dc9f1bd` | 2026-11-26 | Keep Apple Music keychain prompts behind an explicit recovery action | `MACOS_BEHAVIOR.md`, `AppleMusicLyrics.swift`, `AppleMusicSourceSettings.swift`, `Models.swift` |
| `cc9ae64` | 2026-11-26 | Reuse a stable local code-signing identity for LumiBar updates | `AGENTS.md`, `README.md`, `build.sh` |
| `5060428` | 2026-11-26 | Advance the local LumiBar build to 129 | `Info.plist` |
| `f7966f4` | 2026-11-26 | Anchor weather navigation to the clear space above each title | `WeatherDataCenterView.swift` |
| `138bee2` | 2026-11-26 | Choose version increments by release scope and cadence | `AGENTS.md` |
| `63f0987` | 2026-11-26 | Give the lyrics volume control a roomier capsule and native mute icon | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `Info.plist`, `AttachedMusicLyrics.swift` |
| `b916dc8` | 2026-11-26 | Credit Ma Guanqun, Codex and Antigravity in About | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `Appearance.swift` |
| `40742ab` | 2026-11-26 | Allow weather data to scroll past the floating return button when covered | `MACOS_BEHAVIOR.md`, `WeatherDataCenterView.swift` |
| `61c6c1f` | 2026-11-26 | Inset the lyrics volume popover by two points | `MACOS_BEHAVIOR.md`, `AttachedMusicLyrics.swift` |
| `b6236c8` | 2026-11-26 | Record LumiBar build 131 | `CHANGELOG.md`, `Info.plist` |
| `dc9f78b` | 2026-11-26 | Center a vertical volume slider above the lyrics button | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `AttachedMusicLyrics.swift` |
| `2be542e` | 2026-11-26 | Move the lyrics volume button and popover two points left | `MACOS_BEHAVIOR.md`, `AttachedMusicLyrics.swift` |
| `69583a5` | 2026-11-26 | Keep legacy Apple Music keychain authorization out of background operations | `MACOS_BEHAVIOR.md`, `LocalKeychain.h`, `module.modulemap`, `AppleMusicLyrics.swift`, `build.sh` |
| `1dbc29a` | 2026-11-26 | Record LumiBar build 132 | `CHANGELOG.md`, `Info.plist` |
| `abaac44` | 2026-11-26 | Align the lyrics volume control and center its percentage | `MACOS_BEHAVIOR.md`, `AttachedMusicLyrics.swift` |
| `dfd99b6` | 2026-11-26 | Record LumiBar build 133 | `CHANGELOG.md`, `Info.plist` |
| `5ac7606` | 2026-11-26 | Center weather metric titles on their existing numeric values | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `WeatherView.swift` |
| `2a3fcff` | 2026-11-26 | Sync Antigravity’s weather action icon crossfade | `MACOS_BEHAVIOR.md`, `WeatherDataCenterView.swift` |
| `b17530e` | 2026-11-26 | Align the lyrics volume icon and nudge the playback times right | `MACOS_BEHAVIOR.md`, `AttachedMusicLyrics.swift`, `MusicView.swift` |
| `f023a33` | 2026-11-26 | Record LumiBar build 134 | `CHANGELOG.md`, `Info.plist` |
| `db296f7` | 2026-11-26 | Balance the volume control spacing and align its glyphs to the progress rail | `MACOS_BEHAVIOR.md`, `AttachedMusicLyrics.swift` |
| `d7dae4e` | 2026-11-26 | Record LumiBar build 135 | `CHANGELOG.md`, `Info.plist` |
| `4e98425` | 2026-11-26 | Use middle dots between names in About | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `Info.plist`, `Appearance.swift` |
| `7544b6b` | 2026-11-26 | Remove the expanded lyrics volume control and restore playback layout | `MACOS_BEHAVIOR.md`, `AttachedMusicLyrics.swift`, `MusicView.swift`, `NotchLyricsPanel.swift`, `SystemOutputVolume.swift` |
| `131a738` | 2026-11-26 | Record LumiBar build 137 | `CHANGELOG.md`, `Info.plist` |
| `30c6757` | 2026-11-26 | Embed the system volume slider in the lyrics menu | `MACOS_BEHAVIOR.md`, `AttachedLyricsTools.swift`, `NotchLyricsPanel.swift`, `SystemOutputVolume.swift` |
| `c61d223` | 2026-11-26 | Record LumiBar build 138 | `CHANGELOG.md`, `Info.plist` |
| `f2ebde6` | 2026-11-26 | Align weather headings with the entire reading including its note | `MACOS_BEHAVIOR.md`, `WeatherView.swift` |
| `c1d43d2` | 2026-11-26 | Record LumiBar build 139 | `CHANGELOG.md`, `Info.plist` |
| `d8aa389` | 2026-11-27 | Keep cached weather refresh failures alongside the last update time | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `Info.plist`, `WeatherView.swift` |
| `32fefa4` | 2026-11-27 | Hold weather detail geometry while switching cities | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `Info.plist`, `WeatherView.swift` |
| `92ef77e` | 2026-11-27 | Gate automatic lyrics by system media classification | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `Info.plist`, `AttachedLyricsTools.swift`, `LyricLibraryView.swift`, `Media.swift`, `Models.swift`, `MusicView.swift`, `NotchLyricsPanel.swift`, `SystemMedia.swift` |

### 设置独立预览至 155 · 方案到正式版

| 提交 | 日期 | 原提交说明 | 文件 |
| --- | --- | --- | --- |
| `de1aa93` | 2026-11-27 | Organize macOS settings into five native pages | `MACOS_BEHAVIOR.md`, `Appearance.swift` |
| `ff4ef11` | 2026-11-27 | Pin collapsible native settings previews above the form | `MACOS_BEHAVIOR.md`, `Appearance.swift`, `NotchLyricsPanel.swift` |
| `ca904d4` | 2026-11-27 | Search individual settings and reveal the containing control | `MACOS_BEHAVIOR.md`, `Appearance.swift`, `SettingsSearchField.swift` |
| `672d96e` | 2026-11-27 | Boot a separately identified settings preview with fixture data | `App.swift`, `PreviewData.swift` |
| `383bfef` | 2026-11-27 | Align settings switches and segmented controls with their rows | `Appearance.swift` |
| `971b547` | 2026-11-27 | Resolve hidden proxy search targets before opening weather settings | `Appearance.swift` |
| `be82a5c` | 2026-11-27 | Bring the LumiBar repository into the About header | `MACOS_BEHAVIOR.md`, `Appearance.swift` |
| `5cb0db2` | 2026-11-27 | Polish settings sidebar contrast and simplify preview and font cards | `MACOS_BEHAVIOR.md`, `Appearance.swift` |
| `069e069` | 2026-11-27 | Keep settings search targets clear of the scrolled edge and release focus | `MACOS_BEHAVIOR.md`, `App.swift`, `Appearance.swift`, `SettingsSearchField.swift` |
| `eb4b585` | 2026-11-27 | Keep precise settings sliders free of dense visual ticks | `MACOS_BEHAVIOR.md`, `Appearance.swift`, `SettingsSlider.swift` |
| `f5732a6` | 2026-11-27 | Route Command-F through the native settings window | `App.swift`, `Appearance.swift`, `SettingsSearchField.swift` |
| `e06f6a4` | 2026-11-27 | Set settings previews on compact single rows | `MACOS_BEHAVIOR.md`, `Appearance.swift`, `NotchLyricsPanel.swift` |
| `e2e72e5` | 2026-11-27 | Continue the settings sidebar boundary through the title bar | `MACOS_BEHAVIOR.md`, `Appearance.swift` |
| `089d8b2` | 2026-11-27 | Place settings pane titles and actions in the title bar | `MACOS_BEHAVIOR.md`, `Appearance.swift` |
| `3ed83ea` | 2026-11-27 | Enlarge the inline lyrics preview sample | `MACOS_BEHAVIOR.md`, `Appearance.swift`, `NotchLyricsPanel.swift` |
| `76e5292` | 2026-11-27 | Align both About link arrows on the trailing edge | `MACOS_BEHAVIOR.md`, `Appearance.swift` |
| `7136d65` | 2026-11-27 | Give settings title-bar controls more top clearance | `MACOS_BEHAVIOR.md`, `Appearance.swift`, `LyricLibraryControls.swift` |
| `670058b` | 2026-11-27 | Record the settings preview handoff to Antigravity | `AGENTS.md`, `COLLAB.md` |
| `554aa56` | 2026-11-27 | Balance title bar and preview spacing in settings | `MACOS_BEHAVIOR.md`, `Appearance.swift` |
| `8f62b16` | 2026-11-27 | Bring the About card closer to the window title | `MACOS_BEHAVIOR.md`, `Appearance.swift` |
| `50383ce` | 2026-11-27 | Record build 150 settings preview handoff | `COLLAB.md` |
| `8556f82` | 2026-11-27 | Give settings previews and lyric tools separate space | `MACOS_BEHAVIOR.md`, `Appearance.swift` |
| `fd265fc` | 2026-11-27 | Record build 151 settings layout handoff | `COLLAB.md` |
| `47fd2c2` | 2026-11-27 | Align lyric categories beside the settings preview | `MACOS_BEHAVIOR.md`, `Appearance.swift` |
| `cae357c` | 2026-11-27 | Keep the inline lyric preview label on one line | `Appearance.swift` |
| `92cadb5` | 2026-11-27 | Place lyric tabs at the top of the settings form | `MACOS_BEHAVIOR.md`, `Appearance.swift` |
| `296c0e0` | 2026-11-27 | Record build 154 lyric settings handoff | `COLLAB.md` |
| `ccfb06e` | 2026-11-27 | Align the lyric weight control with other settings | `MACOS_BEHAVIOR.md`, `Appearance.swift` |
| `b974143` | 2026-11-27 | Prepare the redesigned settings release 0.2.1 | `CHANGELOG.md`, `Info.plist` |
| `c195e51` | 2026-11-27 | Record the 0.2.1 settings deployment | `COLLAB.md` |

### 156–164 · 网页会话筛选和核验

| 提交 | 日期 | 原提交说明 | 文件 |
| --- | --- | --- | --- |
| `f95655e` | 2026-11-27 | Add a lyrics filter for verified browser music sites | `MACOS_BEHAVIOR.md`, `Appearance.swift`, `Media.swift`, `Models.swift`, `MusicView.swift`, `NotchLyricsOptions.swift`, `NotchLyricsPanel.swift`, `SystemMedia.swift` |
| `48a23fc` | 2026-11-27 | Record the browser lyrics filter preview | `COLLAB.md` |
| `908ac6a` | 2026-11-27 | Hide LumiBar playback controls for filtered browser sessions | `MACOS_BEHAVIOR.md`, `App.swift`, `Appearance.swift`, `Models.swift`, `NotchLyricsOptions.swift`, `NotchLyricsPanel.swift`, `SystemMedia.swift` |
| `6e0376e` | 2026-11-27 | Prepare browser playback filter build 157 | `CHANGELOG.md`, `Info.plist` |
| `ef85ed4` | 2026-11-27 | Record browser playback filter deployment | `COLLAB.md` |
| `088812e` | 2026-11-27 | Verify Firefox Apple Music when system progress is missing | `MACOS_BEHAVIOR.md`, `App.swift`, `AppleMusicWebPlayback.swift`, `Models.swift` |
| `a5b0e4e` | 2026-11-27 | Prepare Firefox lyrics verification build 158 | `CHANGELOG.md`, `Info.plist` |
| `3cba79b` | 2026-11-27 | Record Firefox playback acceptance results | `COLLAB.md` |
| `f09d8e4` | 2026-11-27 | Initialize Firefox accessibility for lyrics source verification | `MACOS_BEHAVIOR.md`, `AppleMusicWebPlayback.swift`, `Media.swift`, `Models.swift` |
| `ca6e400` | 2026-11-27 | Prepare Firefox playback build 159 | `CHANGELOG.md`, `Info.plist` |
| `bd47fed` | 2026-11-27 | Use the verified Firefox web playback clock | `MACOS_BEHAVIOR.md`, `AppleMusicWebPlayback.swift`, `Models.swift` |
| `e9dd74c` | 2026-11-27 | Set Firefox web playback release build 160 | `CHANGELOG.md`, `Info.plist` |
| `4085bde` | 2026-11-27 | Match the Apple Music controls across footer layouts | `AppleMusicWebPlayback.swift` |
| `646dd74` | 2026-11-28 | Identify Apple Music playback sessions reported by Safari WebKit | `MACOS_BEHAVIOR.md`, `App.swift`, `AppleMusicWebPlayback.swift`, `Media.swift` |
| `89ddfe7` | 2026-11-28 | Prepare Apple Music browser verification build 162 | `CHANGELOG.md`, `Info.plist` |
| `c86287d` | 2026-11-28 | Report browser verification and missing accessibility permission | `MACOS_BEHAVIOR.md`, `Appearance.swift`, `AppleMusicWebPlayback.swift`, `Models.swift` |
| `ea1eb74` | 2026-11-28 | Prepare web playback diagnostics build 163 | `CHANGELOG.md`, `Info.plist` |
| `07e8b38` | 2026-11-28 | Resolve browser diagnostic laziness before OSLog interpolation | `AppleMusicWebPlayback.swift` |
| `0849b5a` | 2026-11-28 | Record Safari and Firefox playback authorization findings | `COLLAB.md` |
| `f1f8866` | 2026-11-28 | Record Safari and Firefox playback acceptance after permission restore | `COLLAB.md` |
| `8d48ea7` | 2026-11-28 | Refresh browser permission when settings regain focus | `MACOS_BEHAVIOR.md`, `Appearance.swift`, `AppleMusicWebPlayback.swift` |
| `f12fb63` | 2026-11-28 | Confirm Apple Music web seeks against a fresh page sample | `MACOS_BEHAVIOR.md`, `Models.swift`, `SystemMedia.swift` |
| `65d4805` | 2026-11-28 | Verify Apple Music across non-minimized browser windows | `MACOS_BEHAVIOR.md`, `AppleMusicWebPlayback.swift` |
| `7969b2d` | 2026-11-28 | Prepare browser playback follow-up build 164 | `CHANGELOG.md`, `Info.plist` |
| `31d7df5` | 2026-11-28 | Record build 164 browser playback handoff and QA | `COLLAB.md` |

### 165–171 · 浮窗退场和歌词管理两轮精修

| 提交 | 日期 | 原提交说明 | 文件 |
| --- | --- | --- | --- |
| `49058b6` | 2026-11-28 | Fade menu bar flyouts with AppKit window animations | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `Info.plist`, `App.swift`, `WeatherView.swift` |
| `0baec11` | 2026-11-28 | Record lyric candidate capabilities and rank against the original track | `LyricLibrary.swift`, `LyricMatching.swift`, `Models.swift` |
| `a87489a` | 2026-11-28 | Polish lyric library search, editing and timeline workflows | `MACOS_BEHAVIOR.md`, `App.swift`, `LyricLibraryControls.swift`, `LyricLibraryEditor.swift`, `LyricLibraryView.swift` |
| `3e531b8` | 2026-11-28 | Prepare lyric library preview build 166 | `CHANGELOG.md`, `Info.plist` |
| `fea78a8` | 2026-11-28 | Hand off lyric library preview build 166 for review | `COLLAB.md` |
| `577393c` | 2026-11-28 | Allow scoped manual lyric picks after an edited search | `MACOS_BEHAVIOR.md`, `LyricLibraryView.swift`, `LyricMatching.swift`, `Models.swift` |
| `b753fda` | 2026-11-28 | Preserve IME composition during lyric library navigation | `MACOS_BEHAVIOR.md`, `LyricLibraryView.swift` |
| `3f0989e` | 2026-11-28 | Release lyric library polish in build 167 | `CHANGELOG.md`, `Info.plist` |
| `7625914` | 2026-11-28 | Record build 167 deployment and lyric library checks | `COLLAB.md` |
| `9f07e21` | 2026-11-28 | Align the lyric library and refine browsing controls | `MACOS_BEHAVIOR.md`, `App.swift`, `LyricLibraryControls.swift`, `LyricLibraryEditor.swift`, `LyricLibraryView.swift` |
| `2c39cee` | 2026-11-28 | Present lyric candidate scores and previews in three columns | `MACOS_BEHAVIOR.md`, `LyricLibraryView.swift` |
| `5c6649f` | 2026-11-28 | Lighten the lyric editor and add row editing actions | `MACOS_BEHAVIOR.md`, `App.swift`, `LyricLibraryEditor.swift`, `LyricLibraryView.swift` |
| `80839a6` | 2026-11-28 | Prepare independent lyric library preview build 168 | `CHANGELOG.md`, `Info.plist`, `App.swift`, `PreviewData.swift` |
| `1490e06` | 2026-11-28 | Keep lyric library title and editor controls clear in narrow windows | `LyricLibraryEditor.swift`, `LyricLibraryView.swift` |
| `08c27d5` | 2026-11-28 | Confirm deletion of a song directly from the lyric sidebar | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `LyricLibraryView.swift` |
| `2effaeb` | 2026-11-28 | Hand off lyric library preview build 168 for review | `COLLAB.md` |
| `92abb33` | 2026-11-28 | Align the lyric library sidebar and timeline dividers | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `Info.plist`, `LyricLibraryView.swift` |
| `4c0703e` | 2026-11-28 | Record build 169 divider alignment verification | `COLLAB.md` |
| `5873765` | 2026-11-28 | Preserve the lyric library sidebar width when filtering | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `Info.plist`, `LyricLibraryView.swift` |
| `35576be` | 2026-11-28 | Release the second lyric library polish in build 170 | `CHANGELOG.md` |
| `2f8a85e` | 2026-11-28 | Record the build 170 installation and sidebar verification | `COLLAB.md` |
| `6443406` | 2026-11-28 | Show an idle playback row in the lyric library sidebar | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `Info.plist`, `LyricLibraryView.swift` |
| `b1c3f38` | 2026-11-28 | Record build 171 idle playback deployment | `COLLAB.md` |

### 172–180 · 多选、标签、评分、纯音乐与最新部署

| 提交 | 日期 | 原提交说明 | 文件 |
| --- | --- | --- | --- |
| `c571dd2` | 2026-11-28 | Keep the lyric sidebar badges in fixed slots | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `Info.plist`, `LyricLibraryControls.swift`, `LyricLibraryView.swift` |
| `79a150d` | 2026-11-28 | Select songs manually for library batch actions | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `Info.plist`, `LyricLibraryView.swift` |
| `6495587` | 2026-11-28 | Center the missing timeline message and actions in the detail pane | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `LyricLibraryView.swift` |
| `f244a78` | 2026-11-28 | Move the sidebar lock badge to the lower row | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `Info.plist`, `LyricLibraryView.swift` |
| `dd88ce7` | 2026-11-28 | Record build 174 lyric library deployment and checks | `COLLAB.md` |
| `0f951e8` | 2026-11-28 | Use the sidebar lyric badge colors in track details | `MACOS_BEHAVIOR.md`, `LyricLibraryView.swift` |
| `d252a9c` | 2026-11-28 | Display lyric match scores on a 100-point scale | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `Info.plist`, `LyricLibraryView.swift`, `LyricMatching.swift` |
| `057b4df` | 2026-11-28 | Record build 175 score verification and deployment | `COLLAB.md` |
| `f00e9dd` | 2026-11-28 | Show lyric match scores as whole numbers | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `Info.plist`, `LyricLibraryView.swift`, `LyricMatching.swift` |
| `ff84c08` | 2026-11-28 | Record build 176 integer score deployment | `COLLAB.md` |
| `d72c8d6` | 2026-11-28 | Unify lyric capability colors in match candidates | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `Info.plist`, `LyricLibraryView.swift` |
| `b913aad` | 2026-11-28 | Strengthen the album tint in the now-playing row | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `LyricLibraryView.swift` |
| `aad470b` | 2026-11-28 | Record build 177 color checks and deployment | `COLLAB.md` |
| `3eb17c7` | 2026-11-28 | Use the title alone for compact playback progress | `MACOS_BEHAVIOR.md`, `Appearance.swift`, `NotchLyricsPanel.swift` |
| `c42180c` | 2026-11-28 | Manage durable instrumental marks in the lyric library | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `Info.plist`, `LyricLibrary.swift`, `LyricLibraryControls.swift`, `LyricLibraryView.swift`, `Models.swift` |
| `54890bf` | 2026-11-28 | Select all lyric library filter results in batch mode | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `LyricLibraryView.swift` |
| `72b6099` | 2026-11-28 | Keep the batch action label readable in a narrow sidebar | `LyricLibraryView.swift` |
| `45ead7d` | 2026-11-28 | Record build 178 instrumental workflow verification and deployment | `COLLAB.md` |
| `d0d6e78` | 2026-11-28 | Preserve the approved instrumental and selection behavior in handoff | `COLLAB.md` |
| `69ea409` | 2026-11-28 | Exclude marked instrumentals from adjusted lyric results | `MACOS_BEHAVIOR.md`, `Models.swift` |
| `af4f123` | 2026-11-28 | Show usable controls and status for instrumental lyric details | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `Info.plist`, `MusicView.swift` |
| `b9d195c` | 2026-11-28 | Order library filters and explain manual versus adjusted results | `MACOS_BEHAVIOR.md`, `CHANGELOG.md`, `LyricLibraryView.swift` |
| `29612bb` | 2026-11-28 | Record build 179 filter order and instrumental fixes | `COLLAB.md` |
| `f7757ef` | 2026-11-28 | Clarify locked lyric filters and use a consistent hover delay | `MACOS_BEHAVIOR.md`, `LyricLibraryView.swift` |
| `e212578` | 2026-11-28 | Show and mark instrumentals from the expanded lyric panel | `MACOS_BEHAVIOR.md`, `Models.swift`, `MusicView.swift` |
| `0040c15` | 2026-11-28 | Record LumiBar build 180 | `CHANGELOG.md`, `Info.plist` |
| `3dfb00e` | 2026-11-28 | Place instrumental badge above the title without reflow | `MACOS_BEHAVIOR.md`, `MusicView.swift` |
| `ca34e2d` | 2026-11-28 | Offset the title badge clear of the first line | `MusicView.swift` |
| `50f2c96` | 2026-11-28 | Keep the track summary fixed when marking an instrumental | `MACOS_BEHAVIOR.md`, `MusicView.swift` |
| `94dd64d` | 2026-11-28 | Record build 180 verification and handoff | `COLLAB.md` |

## 变更文件

以下是公开基线到当前验收点仍有净变化的 47 个文件。上面的提交明细另外记录中途加入或被替换的路径。

- 修改 `AGENTS.md`
- 新增 `COLLAB.md`
- 新增 `MACOS_BEHAVIOR.md`
- 新增 `outputs/qa/weather-data-center.md`
- 新增 `outputs/qa/weather-observation-qa-2026-11-26.md`
- 修改 `work/LumiBarMac/CHANGELOG.md`
- 修改 `work/LumiBarMac/README.md`
- 修改 `work/LumiBarMac/Resources/Info.plist`
- 新增 `work/LumiBarMac/Shared/LocalKeychain/LocalKeychain.h`
- 新增 `work/LumiBarMac/Shared/LocalKeychain/module.modulemap`
- 修改 `work/LumiBarMac/Sources/App.swift`
- 修改 `work/LumiBarMac/Sources/Appearance.swift`
- 修改 `work/LumiBarMac/Sources/AppleMusicLyrics.swift`
- 修改 `work/LumiBarMac/Sources/AppleMusicSourceSettings.swift`
- 修改 `work/LumiBarMac/Sources/AppleMusicWebPlayback.swift`
- 修改 `work/LumiBarMac/Sources/AttachedLyricsTools.swift`
- 修改 `work/LumiBarMac/Sources/AttachedMusicLyrics.swift`
- 新增 `work/LumiBarMac/Sources/FeedbackViews.swift`
- 新增 `work/LumiBarMac/Sources/GlassButtonStyles.swift`
- 修改 `work/LumiBarMac/Sources/HDRLyricView.swift`
- 修改 `work/LumiBarMac/Sources/LyricCountdown.swift`
- 修改 `work/LumiBarMac/Sources/LyricExportPanel.swift`
- 修改 `work/LumiBarMac/Sources/LyricLibrary.swift`
- 修改 `work/LumiBarMac/Sources/LyricLibraryControls.swift`
- 修改 `work/LumiBarMac/Sources/LyricLibraryEditor.swift`
- 修改 `work/LumiBarMac/Sources/LyricLibraryView.swift`
- 修改 `work/LumiBarMac/Sources/LyricMatching.swift`
- 修改 `work/LumiBarMac/Sources/Media.swift`
- 新增 `work/LumiBarMac/Sources/MediaSubprocess.swift`
- 修改 `work/LumiBarMac/Sources/Models.swift`
- 新增 `work/LumiBarMac/Sources/MusicTransportStrip.swift`
- 修改 `work/LumiBarMac/Sources/MusicView.swift`
- 修改 `work/LumiBarMac/Sources/Netease.swift`
- 修改 `work/LumiBarMac/Sources/NotchLyricsOptions.swift`
- 修改 `work/LumiBarMac/Sources/NotchLyricsPanel.swift`
- 修改 `work/LumiBarMac/Sources/PreviewData.swift`
- 新增 `work/LumiBarMac/Sources/SettingsSearchField.swift`
- 新增 `work/LumiBarMac/Sources/SettingsSlider.swift`
- 修改 `work/LumiBarMac/Sources/Spectrum.swift`
- 修改 `work/LumiBarMac/Sources/SpectrumColumns.swift`
- 修改 `work/LumiBarMac/Sources/SurfaceStyle.swift`
- 修改 `work/LumiBarMac/Sources/SystemMedia.swift`
- 修改 `work/LumiBarMac/Sources/SystemOutputVolume.swift`
- 修改 `work/LumiBarMac/Sources/Weather.swift`
- 新增 `work/LumiBarMac/Sources/WeatherDataCenterView.swift`
- 修改 `work/LumiBarMac/Sources/WeatherView.swift`
- 修改 `work/LumiBarMac/build.sh`
