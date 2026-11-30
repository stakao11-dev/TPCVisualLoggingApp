<#
.SYNOPSIS
    Visual Studio 2026 の MSBuild でソリューションをビルドする。

.DESCRIPTION
    MSBuild は PATH に無いため、このスクリプトで VS2026 (18.x) の MSBuild.exe を探して呼び出す
    (docs/02_design/decisions/ADR-007_vs2026-community.md)。
    Claude Code の許可設定 (.claude/settings.json) ではこのスクリプトだけをビルド用に許可している。
    ビルドのみを行い、生成した exe の実行 (= 実機コントローラとの通信) は行わない。

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts/build.ps1
    powershell -ExecutionPolicy Bypass -File scripts/build.ps1 -Configuration Release
    powershell -ExecutionPolicy Bypass -File scripts/build.ps1 -Solution src/Foo.sln -Platform x64
#>
param(
    [string]$Solution,
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug',
    [string]$Platform
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

function Find-MSBuild {
    # 1. vswhere で VS2026 (18.x) を探す
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (Test-Path $vswhere) {
        $found = & $vswhere -version '[18.0,19.0)' -products * -requires Microsoft.Component.MSBuild `
            -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
        if ($found) { return $found }
    }
    # 2. vswhere に登録されていない場合は既定のインストール先を探す
    #    (VS2022 以降は 64 ビットの Program Files に入る。VS2026 のフォルダ名は 18 か 2026 のどちらも見る)
    foreach ($folder in '18', '2026') {
        foreach ($edition in 'Enterprise', 'Professional', 'Community', 'BuildTools') {
            $path = Join-Path $env:ProgramFiles "Microsoft Visual Studio\$folder\$edition\MSBuild\Current\Bin\MSBuild.exe"
            if (Test-Path $path) { return $path }
        }
    }
    throw 'Visual Studio 2026 の MSBuild.exe が見つかりません。VS2026 (Community など) と「.NET デスクトップ開発」のワークロードを入れてください (ADR-007)。'
}

if (-not $Solution) {
    # VS2026 と .NET SDK 10 以降は、新しい形式の .slnx を作ることがあるので、両方を探す
    $slns = @(Get-ChildItem -Path $root -Recurse -Depth 2 -File |
        Where-Object { $_.Extension -in '.sln', '.slnx' } |
        Where-Object { $_.FullName -notmatch '\\(\.venv|\.cache|node_modules)\\' })
    if ($slns.Count -eq 0) { throw 'ソリューション (.sln / .slnx) が見つかりません。-Solution で指定してください。' }
    if ($slns.Count -gt 1) { throw "ソリューションが複数あります。-Solution で指定してください:`n$($slns.FullName -join "`n")" }
    $Solution = $slns[0].FullName
}

$msbuild = Find-MSBuild
$msbuildArgs = @($Solution, '-restore', '-m', '-nologo', '-v:minimal', "-p:Configuration=$Configuration")
if ($Platform) { $msbuildArgs += "-p:Platform=$Platform" }

Write-Host "MSBuild : $msbuild"
Write-Host "Solution: $Solution ($Configuration$(if ($Platform) { "|$Platform" }))"
& $msbuild @msbuildArgs
exit $LASTEXITCODE
