# Infivoice AI Input Method

Infivoice 是一个 Windows 本地按键说话工具：按住右 Alt 录音，松开后使用 SenseVoice 在本机识别，再把 Unicode 文本输入到开始录音时的窗口。

> 当前是开发预览版：核心程序和自动测试已经完成，但 Windows 应用兼容矩阵尚未全部实机验收。

[English](README.md)

## 主要特点

- 默认完全本地：音频只在内存处理，不上传、不落盘。
- 支持中文、英文、粤语、日语和韩语，以及常见中英混说。
- 支持右 Alt、右 Ctrl、F8、F9 全局按住说话。
- 若识别期间切换前台窗口，只保存结果，不向错误窗口注入。
- 通过 Unicode `SendInput` 输入，不默认覆盖剪贴板。
- 提供个人词典、可关闭的最近 50 条历史、托盘菜单和开机启动。
- 安装后离线可用，不需要 Python。

Infivoice 是桌面辅助工具，不是正式 TSF/IME，因此不会出现在 Windows 输入法列表中。

## 隐私

- 识别或取消后立即释放内存中的音频。
- 日志只记录状态、耗时和错误码，不记录音频或完整识别文本。
- 不含遥测、云端 Provider 或 API Key。
- 历史只保存在本地，可关闭或一键清空。

本地数据目录为 `%LOCALAPPDATA%\VoiceInput`。为兼容旧版本，暂时保留这个内部目录名。

## 从源码运行

需要 Windows 10/11 x64、.NET 8 SDK 和 PowerShell：

```powershell
git clone https://github.com/strongqluo-ai/infivoice-ai-input-method.git
cd infivoice-ai-input-method
./scripts/Prepare-Model.ps1
dotnet run --project ./tests/VoiceInput.Core.Tests/VoiceInput.Core.Tests.csproj -c Release
dotnet run --project ./src/VoiceInput.Windows/VoiceInput.Windows.csproj -c Release
```

模型脚本从 sherpa-onnx 官方 GitHub Release 下载 SenseVoice Small INT8，取得模型许可并生成 SHA-256 清单。程序启动时会重新校验。模型体积较大且有独立许可，所以不会提交到 Git。

## 构建安装包

```powershell
dotnet restore ./VoiceInput.sln
dotnet build ./VoiceInput.sln -c Release --no-restore
dotnet format ./VoiceInput.sln --verify-no-changes --no-restore
./scripts/Publish-Windows.ps1
iscc ./installer/VoiceInput.iss
```

自包含发布文件位于 `artifacts/publish/win-x64`，Inno Setup 安装包位于 `artifacts/installer`。

## 已知限制

- 受 Windows UIPI 限制，普通权限程序不能可靠输入到管理员窗口。
- 不支持安全桌面、游戏反作弊环境和远程桌面特殊输入。
- MVP 不包含 GPU 加速、云端识别、流式预览、LLM 润色或正式 TSF IME。
- Windows 真机兼容矩阵和代码签名尚未完成。

更多状态见 [实施状态](docs/IMPLEMENTATION-STATUS.md)、[Windows 验收说明](docs/WINDOWS-VALIDATION.md)和[路线图](ROADMAP.md)。

## 参与项目

提交代码前请阅读[贡献指南](CONTRIBUTING.md)和[行为准则](CODE_OF_CONDUCT.md)。普通问题使用 GitHub Issues；漏洞请按[安全政策](SECURITY.md)私下报告。

## 许可证

Infivoice 源代码采用 [MIT License](LICENSE)。SenseVoice 模型及依赖保留各自许可，详见[第三方声明](THIRD-PARTY-NOTICES.md)。
