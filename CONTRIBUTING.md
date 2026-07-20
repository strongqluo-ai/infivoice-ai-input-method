# Contributing to Infivoice

Thank you for helping make local voice input better.

## Before you start

- Search existing issues before opening a new one.
- Use a focused issue for behavior changes that affect privacy, hotkeys, injection, model distribution, or stored data.
- Do not attach private recordings, transcripts, API keys, or unredacted logs.
- Vulnerabilities belong in a private security report, not a public issue; see [SECURITY.md](SECURITY.md).

## Development setup

Use Windows 10/11 x64 with the .NET 8 SDK. Then run:

```powershell
./scripts/Prepare-Model.ps1
dotnet restore ./VoiceInput.sln
dotnet run --project ./tests/VoiceInput.Core.Tests/VoiceInput.Core.Tests.csproj -c Release
dotnet build ./VoiceInput.sln -c Release --no-restore
dotnet format ./VoiceInput.sln --verify-no-changes --no-restore
```

The model and build outputs must remain untracked.

## Pull requests

Keep changes small and explain the user-visible behavior. Add or update a regression test before changing core behavior. For Windows integration changes, record the tested Windows version, microphone path, privilege level, and target applications. Confirm that audio was not written to disk and that logs contain no full transcripts.

Pull requests must pass CI and must not weaken foreground-window protection, model integrity checks, or the permission boundary around elevated applications.

By contributing, you agree that your contribution is licensed under the repository's MIT License.
