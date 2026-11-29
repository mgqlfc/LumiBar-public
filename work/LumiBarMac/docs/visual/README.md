# Windows 同步视觉参考

这里收录 Mac 原生窗口的截图及隔离样本。按下面的条目编号对照同步说明。旧版本图用于判断排布、间距与密度，现行文案、尺寸、状态和时序以 [Windows 同步说明](../Windows同步说明.md) 和 [行为基准](../../../../MACOS_BEHAVIOR.md) 为准。截图状态无需登录或读取用户曲库来复现。

| 图片 | 来源 | 同步条目 | 对照重点 |
| --- | --- | --- | --- |
| [天气速览 · 浅色](screenshots/01-weather-quick-light.png) | 0.2.0 原生验证 | W01 | 侧置实况、数字与单位、AQI 小点。 |
| [天气速览 · 深色](screenshots/02-weather-quick-dark.png) | 0.2.0 原生验证 | W01 | 同一个速览的深色对照。 |
| [基础天气详情](screenshots/03-weather-detail.png) | 0.2.0 原生验证 | W04–W07 | 看城市栏、小时曲线和底栏对齐。现行五日标题与更新反馈以行为说明为准。 |
| [Antigravity 气象中心](screenshots/04-weather-center.png) | build 126 早期 QA | W13–W17 | 看同窗层级、图表和卡片。现行降水为一小时，返回钮及滚动看文档。 |
| [Antigravity 空气质量卡](screenshots/05-weather-air.png) | build 126 早期 QA | W13–W15 | 看 AQI 主读数与污染物的空间分配。 |
| [同位气象入口](screenshots/06-weather-to-center.png) | ea9d342 原生验证 | W16–W17 | 看左页入口的锚点，返回态的位置与交互以行为基准为准。 |
| [音乐三键条](screenshots/08-music-transport.png) | build 122 原生验证 | U02–U07 | 看小型播控和玻璃轮廓，最终浮出高度与淡出规则看文字。 |
| [收起歌词间奏](screenshots/09-lyrics-compact.png) | build 122 原生验证 | L01–L07 | 看两行排版和三点在歌词前的关系。 |
| [展开歌词间奏](screenshots/10-lyrics-expanded.png) | build 122 原生验证 | L03–L07 | 看三点独立焦点行。使用 Windows 自己的展开边缘与播控。 |
| [无词标题进度](screenshots/11-instrumental-progress.png) | build 178 隔离样本 | L05 | 参考标题一半点亮、歌手和两侧音符的层级。 |
| [展开纯音乐徽标](screenshots/12-instrumental-mark.png) | build 180 隔离样本 | G12 | 看长歌名前上方的徽标与管理入口。局部透明窗口截图用于布局。 |
| [天气设置](screenshots/13-settings-weather.png) | build 151 原生验证 | S01–S04 | 单行预览和右侧天气模式。 |
| [Lumi 歌词设置](screenshots/14-settings-lyrics.png) | build 154 原生验证 | S01–S04 | 看正文分类、预览和歌词管理／歌词来源。 |
| [设置搜索定位](screenshots/15-settings-search.png) | 独立原生预览 | S02 | 只看搜索滚动定位，高层布局以 13–14 为准。 |
| [关于页](screenshots/16-settings-about.png) | build 151 原生验证 | S06 | 看应用卡片、顶部 GitHub 和特别鸣谢。 |
| [歌词管理宽窗](screenshots/17-library-browse.png) | build 169 独立预览 | G01–G07 | 看双栏、时间轴、分割线。筛选最终命名见 23。 |
| [歌词管理窄栏与来源筛选](screenshots/18-library-narrow.png) | build 169 独立预览 | G03–G05 | 看窄布局和来源标记。 |
| [候选三列和整数分](screenshots/19-library-score.png) | build 177 隔离样本 | L11–L12、G06 | 看评分、颜色与理由；排序沿自己的原始分。 |
| [右侧原地编辑](screenshots/20-library-editor.png) | build 168 独立预览 | G08 | 看表格层级和工具栏替换。 |
| [删除本曲确认](screenshots/21-library-delete.png) | build 168 独立预览 | G10 | 看确认对象和高风险操作。 |
| [批量勾选和全选结果](screenshots/22-library-batch.png) | build 178 隔离样本 | G11–G12 | 看操作位与批量勾选。 |
| [最终筛选名与说明](screenshots/23-library-locked.png) | build 180 隔离样本 | G03 | 看已锁定词文案与固定延时提示。 |

## 建议先看的几张

![天气详情](screenshots/03-weather-detail.png)

![气象数据中心](screenshots/04-weather-center.png)

![候选歌词](screenshots/19-library-score.png)

## 继续对照

- [Windows 0.7.56 原始参考](../../../../outputs/Mac前端还原包/README.md)保留当时的真实 WinUI 浅深色对照，适合确认 Windows 自身的外观基础。
- 是否采用 Mac 的转场由 Windows 两个前端自行决定。静态截图表达层级和位置，播放同步、快点、缩放和退场用同步表里的行为目标验收。
