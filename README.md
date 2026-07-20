# Infivoice AI Input Method

[![CI](https://github.com/strongqluo-ai/infivoice-ai-input-method/actions/workflows/ci.yml/badge.svg)](https://github.com/strongqluo-ai/infivoice-ai-input-method/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11-0078D4)](https://www.microsoft.com/windows)

Offline, push-to-talk voice input for Windows. Hold Right Alt, speak, release, and Infivoice transcribes locally with SenseVoice before inserting Unicode text into the window where recording started.

> Development preview: the core software is implemented and automatically tested, but the full Windows application compatibility matrix has not yet been completed. See [Project status](#project-status).

[简体中文](README.zh-CN.md)

## Why Infivoice

- Local by default: microphone audio is processed in memory and is not uploaded or saved.
- Practical mixed-language recognition for Chinese, English, Cantonese, Japanese, and Korean.
- Global push-to-talk shortcuts: Right Alt, Right Ctrl, F8, or F9.
- Safe target handling: if the foreground window changes, text is kept in history instead of being injected into the wrong app.
- Unicode input without replacing the clipboard.
- Personal phrase dictionary, optional history, tray controls, and startup registration.
- No Python runtime and no network connection required after installation.

Infivoice is a desktop utility, not a TSF/IME implementation, so it does not appear in the Windows input-method list.

## Privacy

- Audio stays in memory and is released after recognition or cancellation.
- Logs contain state, duration, and error codes—not audio or full transcripts.
- No telemetry, cloud provider, or API key is included.
- Recent text history is local, limited to 50 entries, optional, and clearable.

Local application data is stored under `%LOCALAPPDATA%\VoiceInput`. The legacy-compatible directory name is intentional.

## Requirements

- Windows 10 or Windows 11, x64
- .NET 8 SDK for source builds
- PowerShell 7 or Windows PowerShell 5.1
- Inno Setup 6 only when building the installer

CPU inference is the supported baseline. CUDA/GPU acceleration is not part of the current MVP.

## Quick start from source

```powershell
git clone https://github.com/strongqluo-ai/infivoice-ai-input-method.git
cd infivoice-ai-input-method
./scripts/Prepare-Model.ps1
dotnet run --project ./tests/VoiceInput.Core.Tests/VoiceInput.Core.Tests.csproj -c Release
dotnet run --project ./src/VoiceInput.Windows/VoiceInput.Windows.csproj -c Release
```

`Prepare-Model.ps1` downloads the official `sherpa-onnx-sense-voice-zh-en-ja-ko-yue-int8-2024-07-17` archive, copies only the required model and token files, downloads the model license, and generates a SHA-256 manifest. Infivoice validates the manifest at startup.

The model is intentionally excluded from Git because it is large and governed by its own license. Review [third-party notices](THIRD-PARTY-NOTICES.md) before redistributing a build containing it.

## Build and package

```powershell
dotnet restore ./VoiceInput.sln
dotnet build ./VoiceInput.sln -c Release --no-restore
dotnet format ./VoiceInput.sln --verify-no-changes --no-restore
./scripts/Publish-Windows.ps1
iscc ./installer/VoiceInput.iss
```

Self-contained files are written to `artifacts/publish/win-x64`; the installer is written to `artifacts/installer`. Both directories are ignored by Git.

## Architecture

| Area | Responsibility |
| --- | --- |
| `src/VoiceInput.Core` | State machine, audio conversion, post-processing, configuration, history, and provider interfaces |
| `src/VoiceInput.Windows` | WPF UI, WASAPI capture, keyboard hook, SendInput, tray integration, and SenseVoice runtime |
| `tests/VoiceInput.Core.Tests` | Dependency-light regression test runner for core behavior |
| `tools/VoiceInput.Benchmark` | Recognition latency, stability, and accuracy measurement |
| `scripts` | Verified model preparation and Windows publishing |
| `installer` | Per-user Inno Setup installer |

The recognition, post-processing, model, history, and text-injection boundaries are interfaces so future providers do not leak into the UI state machine.

## Known limitations

- A normal-permission process cannot reliably type into elevated windows because of Windows UIPI.
- Secure desktops, anti-cheat environments, and special Remote Desktop input paths are unsupported.
- The first release does not provide streaming preview, cloud ASR, GPU acceleration, LLM rewriting, or a formal TSF IME.
- Code signing and the complete Windows compatibility matrix are still outstanding.

## Project status

Core regression tests, cross-target Release builds, model integrity checks, and real model smoke tests are complete. Windows hardware validation remains documented in [Windows validation](docs/WINDOWS-VALIDATION.md), with implementation details in [implementation status](docs/IMPLEMENTATION-STATUS.md) and planned work in the [roadmap](ROADMAP.md).

## Contributing and support

Contributions are welcome. Read [CONTRIBUTING.md](CONTRIBUTING.md) and the [Code of Conduct](CODE_OF_CONDUCT.md) before opening a pull request. Use GitHub Issues for reproducible bugs and focused feature proposals; see [SUPPORT.md](SUPPORT.md) for boundaries. Report vulnerabilities privately as described in [SECURITY.md](SECURITY.md).

## License

Infivoice AI Input Method source code is available under the [MIT License](LICENSE). Models and dependencies retain their own licenses; see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
