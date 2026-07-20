# Infivoice Open Source Release Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Turn the existing Windows voice-input MVP into a polished MIT-licensed public repository and publish it to `strongqluo-ai/infivoice-ai-input-method`.

**Architecture:** Keep the stable `VoiceInput.*` code namespaces and storage compatibility while changing all user-facing product metadata to Infivoice. Add repository governance and Windows CI around the existing build and model preparation boundaries; the large model remains an authenticated-at-runtime, ignored download.

**Tech Stack:** C#/.NET 8, WPF, PowerShell, Inno Setup, GitHub Actions, Markdown, YAML

---

### Task 1: Add open-source governance and documentation

**Files:** `LICENSE`, `README.md`, `README.zh-CN.md`, `CONTRIBUTING.md`, `CODE_OF_CONDUCT.md`, `SECURITY.md`, `SUPPORT.md`, `CHANGELOG.md`, `ROADMAP.md`, `THIRD-PARTY-NOTICES.md`

- [x] Add the standard MIT license text with copyright `2026 Strong Luo`.
- [x] Replace the README with honest English onboarding and add equivalent Chinese onboarding.
- [x] Add concrete contribution, conduct, security, support, changelog, and roadmap policies.
- [x] Resolve every relative Markdown file link; expect zero missing targets.

### Task 2: Apply Infivoice product branding

**Files:** `src/VoiceInput.Windows/VoiceInput.Windows.csproj`, WPF views/bootstrapper, `installer/VoiceInput.iss`

- [x] Add product, title, author, repository, MIT license, copyright, and `0.1.0` assembly metadata while retaining the executable and namespaces.
- [x] Use `Infivoice AI Input Method` in visible window, message box, and tray strings.
- [x] Brand the installer while retaining its AppId, executable, startup value, and data path for upgrades.
- [x] Run `dotnet build VoiceInput.sln -c Release`; expect zero warnings and errors.

### Task 3: Add GitHub collaboration automation

**Files:** `.github/CODEOWNERS`, PR and Issue templates, `.github/workflows/ci.yml`, `.github/dependabot.yml`, `.editorconfig`

- [x] Add privacy-aware contribution templates and direct security reports away from public issues.
- [x] Add Windows CI for restore, format verification, Release core tests, and Release build without downloading the model.
- [x] Add monthly NuGet and GitHub Actions Dependabot updates and editor conventions.
- [x] Parse all YAML files and confirm CI does not download a model.

### Task 4: Verify repository safety and software quality

**Files:** `.gitignore` and any file flagged by verification

- [x] Ignore OS/editor noise, local logs, test results, packages, secrets, models, and build outputs while retaining the model README.
- [x] Scan candidates for files over 10 MB, private paths, secrets, model binaries, and build outputs; expect none.
- [x] Run Release tests, Release build, format verification, and Windows self-contained publish; expect 24 tests, zero warnings/errors, and successful publish.
- [x] Review the complete diff and fix all critical or important findings.

### Task 5: Publish the GitHub repository

**Files:** Git metadata and GitHub repository settings only

- [x] Confirm `strongqluo-ai/infivoice-ai-input-method` does not contain unrelated work.
- [ ] Stage reviewed files, rename the branch to `main`, and create the initial commit.
- [ ] Create the public GitHub repository, push `main`, and configure its description and topics.
- [ ] Verify public visibility, MIT license detection, default branch, remote commit, and initial CI success.
