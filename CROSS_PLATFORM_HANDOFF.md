# LumiBar Mac ↔ Windows 对接表

Mac、Windows 内置版和 Antigravity 共用这个入口。每次有功能、修复、UI、文档或发布更新，就在「最新交接」顶部加一条。另一端直接用同一条编号回填，方便下次接手时看到还有什么待定。

## 最新交接

| 编号 · 日期 | 来源 → 接收方 | 改动与公开依据 | 接收方结论 / 下一步 |
| --- | --- | --- | --- |
| `M-20261129-01` · 2026-11-29 | Mac → Windows / Antigravity | 同步 Mac **0.2.1 build 180** 源码和 25 张同版原生参考图。详细说明列出 69 项，标明 Windows 公开版可复用的能力与待核对的差异。[源码提交](https://github.com/mgqlfc/LumiBar-public/commit/e6da7d53407c4b1409377e4b0079a36a07f440d1) · [图册提交](https://github.com/mgqlfc/LumiBar-public/commit/2988cdf7f88a59fda3dc9909864eab14337f63d7) | **待核对**。以 Windows 当前工作树为准，对照公开 **0.7.58** 基线，把采用、已有或暂缓的条目标回原编号。公共逻辑先核对 Windows 后端，再看内置与 Antigravity 各自的表现。 |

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
