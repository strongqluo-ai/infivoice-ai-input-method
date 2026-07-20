# MVP 实施状态

更新时间：2026-07-19

## 已实现并可在当前环境验证

- 平台无关状态机：Idle → Recording → Recognizing → PostProcessing → Injecting。
- 300 ms 最短录音、120 秒上限、重复按键、丢失 key-up 和 Escape 取消。
- 原前台窗口句柄 + PID 保护；改变窗口不注入。
- 16/24/32-bit PCM 与 32-bit float 解码、声道混合和 16 kHz 重采样。
- SenseVoice 标签清理、ITN 配置、标点/空格、保守重复词和最长词典匹配。
- JSON 配置损坏备份、SHA-256 模型验证、最近 50 条历史。
- WPF 托盘、不可激活状态浮层、设置、麦克风选择、词典和历史操作。
- WH_KEYBOARD_LL、WASAPI、后台 sherpa-onnx 解码、Unicode SendInput。
- 单实例、开机启动、隐私日志、显式复制/重新输入。
- SenseVoice/Paraformer 同语料基准工具。
- self-contained win-x64 发布及 Inno Setup 安装脚本。

当前 macOS 构建机已验证：核心自动测试、Debug/Release 全解决方案交叉编译、
代码格式检查，以及 self-contained win-x64 发布目录关键文件断言。

## 必须在 Windows 真机完成

- WASAPI 设备断开/默认设备切换和真实音量输入。
- 右 Alt 钩子在不同键盘布局下的按下、松开和拦截行为。
- SendInput 在六类目标应用、管理员权限边界和多行文本中的兼容性。
- 个人语料 SenseVoice/Paraformer CER 对比、200 次稳定性和 P95 延迟。
- Inno Setup 编译、安装、升级、卸载和开机启动。

填写结果见 `docs/WINDOWS-VALIDATION.md`。这些硬件/系统行为不能由 macOS
交叉编译结果替代，未实测前不应标记 MVP 验收通过或公开发布。
