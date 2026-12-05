# LumiBar 0.8.1 Windows 预发布验收

2026-12-05 · W-20261205-15

| 项目 | 实际结果 |
| --- | --- |
| 公开源码 | `main` 提交 `3401e55a97c43db206c899639ad318f2974575ec`。相对 0.7.83 纳入 29 项文本改动。回读 GitHub 差异核对路径，公开字体沿用思源黑体及 Geist。 |
| GitHub Actions | [Build Release #10](https://github.com/mgqlfc/LumiBar-public/actions/runs/47499448132) 全部通过。后端 749/749、前端配置 9/9、原生任务栏桥、字体校验、安装器构建和发布均成功。 |
| 预发布 | [`v0.8.1-preview.1`](https://github.com/mgqlfc/LumiBar-public/releases/tag/v0.8.1-preview.1) 对应上述源码提交。唯一上传的安装包是 Windows 11 x64 内置版 EXE。 |
| 公开下载 | [LumiBar-0.8.1-Windows11-x64-Setup.exe](https://github.com/mgqlfc/LumiBar-public/releases/download/v0.8.1-preview.1/LumiBar-0.8.1-Windows11-x64-Setup.exe) 完整下载 `101,781,585` 字节，产品版本 `0.8.1`，未签名。 |
| SHA-256 | `b87e74b3079674616af82c3d1c00737f940d374749e166ec47c9c9fe650a207b` 与完整下载、GitHub 附件元信息及发布说明一致。 |

安装器沿用 0.7.83 的 AppId 和用户数据目录。发布验收核对安装器配置、云端构建和下载完整性。本轮没有在使用中的机器上重复运行安装器。

中枢按 Windows 0.8.1.0 更新对齐证据。59/65 个适用条目已完成，6 个部分完成，4 个不适用，加权 94%。T-37 已结案，实体双屏和混合 DPI 见 T-41。P09 的受控滑块接管已验证，网易云与 Apple Music 实测页面兼容性留专项。
