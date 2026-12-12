# Windows 0.8.4 对照 Mac 0.2.1 build 238

2026-12-12 · W-20261212-01 · 内置版核查，以下为建议，尚未实施。

[Mac 更新记录](https://github.com/mgqlfc/LumiBar-public/blob/8fa3af3f1e68795f1a3e902d6f91e47e0fc5d4e9/work/LumiBarMac/CHANGELOG.md) · [Mac 交接原文](https://github.com/mgqlfc/LumiBar-public/blob/8fa3af3f1e68795f1a3e902d6f91e47e0fc5d4e9/CROSS_PLATFORM_HANDOFF.md) · [Windows 发布源码](https://github.com/mgqlfc/LumiBar-public/tree/23bbfc5b99d389fbaab3b0e3bd47e721d25223ba/work/LumiBar)

中枢 Mac 项目卡仍写 build 203。本次以 GitHub build 238 为准，重点查 228–238 的 12 条交接，另回看 T-39、T-43、独立频谱与快速换句。中枢两项质检已结案。T-40 是 Mac 实体 HDR/SDR 双屏，T-41 是 Windows 混合缩放双屏，继续分开。Windows 对齐表 59 项完成、6 项进行中、4 项不适用。六项为 P09、L05、U01、U04、U07、S04，统计不含本轮新增建议。

## 优先修复

1. **预警解除后别再出现。** M-20261212-03。Windows 的 App.xaml.cs 214–225 专项查询只更新内存。414 全量查询才存盘，234、410、428 会读回。Backend/WeatherCache.cs 24–33 按天气时间选缓存，Backend/WeatherAlerts.cs 12–16 同 ID 同时间取首条。建议同城同源单独记录预警修订顺序，成功返回空数组也要存，避免更新天气观测时间。WeatherProxyClient.cs 15–17 需区分明确空数组、null、缺字段和失败。验收覆盖提前解除后切城再回、离线重开、同一观测时刻乱序、同 ID 撤销和不同城市交错。
2. **网页视频别抢走音乐控制。** M-20261207-01、M-20261211-01、M-20261212-02。Mac Media.swift 108–120 保留不同进程的已确认音乐。Windows MediaService.cs 117、167 先选会话，190–212 才辨认音乐网站或视频。Backend/MediaRules.cs 的浏览器拦截管歌词，无法纠正先前选中的会话。保留 396–445 按会话发送指令和切换检查。只在已确认的音乐仍存在时，防止其他浏览器视频抢走它。可信音乐网页和桌面播放器按正常操作切换。验收覆盖网易云或 QQ 播放与暂停叠加 Firefox 或 Edge 视频、切到可信音乐页、退出播放器、只剩视频、切歌及拖进度。扩充 BackendTests/Program.cs 317–320。
3. **减少串词和错译。** M-20261212-04、06。Backend/LyricCandidate.cs 23、112–135 对多种改编共用同一标志，162–193 缺少正文署名双冲突检查。参考 Mac LyricMatching.swift 109–129、166–198。仅在前 10 行且 45 秒内歌手和专辑各有唯一明确署名且双双冲突时拦截。缺一项、别名、跨文字、合唱重叠须留余地。明确的混音、加速、慢速、剪辑等分别判断。自动选词、批量重匹配、时长未知的临时预览、跨源补译和逐字均需复用校验，保留手选和锁定。用同名不同录音及同曲异名双向验证。
4. **逐字标签与排序统一。** M-20261212-01、06。Backend/LyricCandidate.cs 145–159、196–204 按有效人声行数及至少 60% 覆盖判定，Backend/LyricLibraryStore.cs 19、LyricLibraryWindow.Actions.cs 261、LyricLibraryWindow.cs 1039–1040、1089、1486 按任一行有逐字算。分类、筛选、状态和评分共用覆盖规则，显示有效行数。保留单行渲染、编辑和 TTML 导出能力。测 1/40、23/40、24/40、短歌与非人声署名。

## 曲库可靠性和新增功能

5. **保留采用依据和处理同源修订。** M-20261212-01、04。Backend/LyricLibraryStore.cs 8–11 未存原候选 ID、采用分与理由。Backend/LyricCandidate.cs 214–226 用本曲信息重建旧分，可能高估。建议分开展示当时采用依据与本次搜索分，旧记录无分不推算为事实。支持同源同录音修订，识别内容变化，不能覆盖手选锁定或编辑稿。Windows 已有同曲更新重绘和优先读缓存。
6. **保存失败可见、可重试。** M-20261212-04。LyricsService.cs 144–149、197–208 自动升级或首次写盘失败可能只记日志。保留可读歌词，提示尚未存入，重试前复核最新修订与手工修改。LyricLibraryWindow.Editor.cs 279–341 已保护草稿，无需重复做编辑器。测写入失败后改词、换曲、重试与重启。
7. **标记这份歌词匹配错误，允许撤销。** T-39、M-20261205-01。Mac LyricLibraryView.swift 1265、1625–1634 与 Models.swift 1518–1580 按录音记住排除项。Windows LyricLibraryWindow.Actions.cs 507、549、779 起已有清空、恢复自动和批量匹配。建议只排除当前录音下的具体候选，手选仍可见，单曲、批量和补译都遵守标记。避免排除整个歌词平台。
8. **分别调节频谱响应。** M-20261206-16。SettingsWindow.cs 325–326、CapsuleWindow.cs 240 和 MusicWindow.cs 566 共用 Sensitivity。可选分离，两个初始值都继承现值，不改既定柱数、颜色、层级和强度。
9. **地名去重。** M-20261212-03。Backend/PublicWeatherPayload.cs 34–38、WeatherService.cs 28–30 和 WeatherWindow.cs 208–210、896。仅显示时去掉与标题完全相同的首段，保留行政区、时区与收藏数据。

## 先验证或沿用 Windows

- M-20261212-05 大曲库与空闲性能。Backend/LyricLibraryStore.cs 89–123 已缓存，LyricLibraryWindow.cs 1033–1058 搜索仍反复统计与排序，1863 已跳过最小化。测 500 首以上连续输入、上下选曲、单曲更新及静置后再决定是否缓存筛选结果。Mac CPU 数字不用于估算 Windows 收益。
- M-20261206-20 快速换句。MusicWindow.cs 507–539 已跟随并淡出。实播快句、换行、译文加入和歌词源切换后再判断有无回跳。
- T-39 天气。WeatherCenterView.cs 576–605、843–855 已按城市和小时对齐空气读数，风力读对应小时。WeatherWindow.cs 655–667 复用高度。保留原位返回。App.xaml.cs 414 已在全量成功后重设状态。
- T-43 和 M-20261212-07。WeatherAlertBadge.cs 14–32 已有无描边和黄色图标深色感叹号。预警与空气质量分开看，空气质量「良」保留 Windows 的金黄图形及清晰正文。
- M-20261212-08、09。保留 Windows 开机开关和再次打开设置，不移植 macOS 登录项、无刘海贴顶布局、HDR 和系统菜单脚本。
- M-20261212-10。GitHub 首页已有两端直链，下次 Windows 发版核对两个分支下载链接。

**核查方法**　读取中枢、GitHub、Windows 源码与现有测试，工程、UI 和用户流程独立复核，参考既有 0.8.4 天气截图。本轮未改应用、未跑新实机测试、未发布或改变对齐状态。以上复验场景是后续验收计划。
