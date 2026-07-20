# Infivoice AI Input Method 开源化设计

## 目标

把现有 Windows 本地语音输入工具整理为公开、可理解、可构建、可贡献的 GitHub 开源项目，并发布到 `strongqluo-ai/infivoice-ai-input-method`。

## 决策

- 产品名称：`Infivoice AI Input Method`。
- 仓库名称：`infivoice-ai-input-method`。
- 开源协议：MIT，允许使用、修改、分发和商业使用，保留版权与许可声明即可。
- 公开品牌统一为 Infivoice；内部 `VoiceInput.*` 命名空间保持不变，避免无收益的大规模重构。
- GitHub 仓库公开，默认分支为 `main`。
- SenseVoice 模型和本地发布产物不进入 Git；贡献者通过官方模型准备脚本下载并校验模型。

## 仓库体验

根 README 以英文为主并链接中文文档，说明功能、隐私边界、平台限制、快速开始、构建、发布和贡献入口。仓库补齐许可证、贡献指南、行为准则、安全政策、支持政策、变更记录、路线图、Issue/PR 模板、CODEOWNERS、Dependabot 和 Windows CI。

程序窗口、托盘提示、程序集元数据和安装包使用 Infivoice 品牌；现有用户数据目录和启动注册表键暂时保留 `VoiceInput`，避免升级后丢失设置或留下重复启动项。

## 自动化与发布边界

CI 在 Windows 上恢复依赖、运行核心测试、检查格式并构建 Release。模型文件不会在普通 CI 中下载，也不生成不可用的公开安装包。首个开源版本标记为 `0.1.0` 开发预览，Windows 真机验收和代码签名仍列为发布前门槛。

## 安全与隐私

提交前检查大文件、模型、构建产物、凭据和私人路径。文档明确音频仅在内存处理、日志不记录音频或完整识别文本，并提供私下报告漏洞的 GitHub Security Advisory 路径。
