# LumiBar Mac 与 Windows / Antigravity 接力

2026-11-30 · Windows QA 复测（对照 Mac 0.2.1 build 180）

后续跨端更新在 [Mac ↔ Windows / Antigravity 对接表](CROSS_PLATFORM_HANDOFF.md)登记和回填。

- **下一棒** · `A-20261205-01` 已按 `W-20261205-03` 与 `W-20261205-04` 接续并替换本机 0.7.79，T-37 保持复验。音频通知/后台查询、生活指数复用、归档并发、旧歌词换行与窄窗标题已核验。多屏、新桥在 Explorer 自然重启后、真实设备拔插及系统高对比另列专项。用户本轮只同意隔离高对比验证，不切系统主题，不改已确认视觉设计。
- **Windows 当前构建** · `W-20261205-04` 本机 0.7.79.0 已替换。739/739 后端、113/113 歌词库、50/50 胶囊、17/17 设置、14/14 天气、8/8 隔离高对比、9/9 配置与 9/9 C++ 规则。设置不变，Explorer 未重启，Full 双胶囊及天气媒体恢复。GitHub 公开 Windows 11 x64 EXE 仍为 0.7.74，默认中文思源黑体，西文 Geist。[本轮验收](outputs/qa/windows-remaining-qa-0.7.79-2026-12-05.md)
- **专项实机** · Antigravity H11 的 SDK 联调见 `W-20261130-04`。多人共用同机验收时，外置任务栏接管、混合 DPI 多屏、真播放器切换和明确确认后写音量单独跑，当前内置使用环境保留。
- **Mac 源码** · 当前公开分支为 build 180。本机用于构建的质检提交为 `50f2c96`，验收记录为 `94dd64d`。[构建与逐提交索引](work/LumiBarMac/docs/Mac更新逐提交索引.md)包括 0.1.54 之后的本地历史细节。
- **外观核对** · [视觉参考](work/LumiBarMac/docs/visual/README.md)区分原生截图、样本和较早预览，现行细节见[行为基准](MACOS_BEHAVIOR.md)。
- **Antigravity 协作** · 气象数据中心采用 Antigravity 的正式布局，设置与歌词管理依其提案进行了原生预览复核。网页媒体识别的辅助功能权限、网页时钟和多窗口回归也经过接力。Windows 侧按自己的任务栏、系统媒体和前端协议复用这些行为。[气象模块 QA](outputs/qa/weather-observation-qa-2026-11-26.md) · [协作细节](work/LumiBarMac/docs/Windows同步说明.md#七antigravity-怎么接)
