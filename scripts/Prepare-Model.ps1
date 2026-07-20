param(
    [string]$Destination = (Join-Path $PSScriptRoot "..\src\VoiceInput.Windows\Models\sensevoice-small-int8"),
    [string]$CacheDirectory = (Join-Path $env:LOCALAPPDATA "VoiceInputBuildCache")
)

$ErrorActionPreference = "Stop"
$archiveName = "sherpa-onnx-sense-voice-zh-en-ja-ko-yue-int8-2024-07-17.tar.bz2"
$archiveUrl = "https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/$archiveName"
$modelLicenseUrl = "https://raw.githubusercontent.com/modelscope/FunASR/main/MODEL_LICENSE"
$archive = Join-Path $CacheDirectory $archiveName
$extract = Join-Path $CacheDirectory "sensevoice-extract"

New-Item -ItemType Directory -Force $CacheDirectory | Out-Null
if (!(Test-Path $archive)) {
    Invoke-WebRequest $archiveUrl -OutFile $archive
}

if (Test-Path $extract) { Remove-Item $extract -Recurse -Force }
New-Item -ItemType Directory -Force $extract | Out-Null
tar -xjf $archive -C $extract
$source = Get-ChildItem $extract -Directory | Select-Object -First 1
if (!$source) { throw "模型压缩包中没有顶层目录。" }

New-Item -ItemType Directory -Force $Destination | Out-Null
Copy-Item (Join-Path $source.FullName "model.int8.onnx") $Destination -Force
Copy-Item (Join-Path $source.FullName "tokens.txt") $Destination -Force
Invoke-WebRequest $modelLicenseUrl -OutFile (Join-Path $Destination "MODEL_LICENSE")

$files = @("model.int8.onnx", "tokens.txt", "MODEL_LICENSE") | ForEach-Object {
    $file = Join-Path $Destination $_
    @{ relativePath = $_; sha256 = (Get-FileHash $file -Algorithm SHA256).Hash }
}
$manifest = @{ id = "sensevoice-small-int8-2024-07-17"; files = $files }
$manifest | ConvertTo-Json -Depth 4 | Set-Content (Join-Path $Destination "manifest.json") -Encoding UTF8
Write-Host "模型已准备并校验：$Destination"
