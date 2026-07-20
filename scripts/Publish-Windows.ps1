param([string]$Runtime = "win-x64")

$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..")
$model = Join-Path $root "src\VoiceInput.Windows\Models\sensevoice-small-int8\manifest.json"
if (!(Test-Path $model)) {
    & (Join-Path $PSScriptRoot "Prepare-Model.ps1")
}

dotnet run --project (Join-Path $root "tests\VoiceInput.Core.Tests\VoiceInput.Core.Tests.csproj") -c Release
dotnet publish (Join-Path $root "src\VoiceInput.Windows\VoiceInput.Windows.csproj") `
    -c Release -r $Runtime --self-contained true `
    -p:PublishSingleFile=false `
    -o (Join-Path $root "artifacts\publish\$Runtime")
Write-Host "发布目录：$(Join-Path $root "artifacts\publish\$Runtime")"
