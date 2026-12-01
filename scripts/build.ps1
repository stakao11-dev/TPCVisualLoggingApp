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
    powershell -ExecutionPolicy Bypass -File scripts/build.ps1 -Configuration E2E -Platform x64
    (E2E はモック専用の exe を artifacts/e2e/ に作る構成。constitution 原則 I、ADR-005)
#>
param(
    [string]$Solution,
    [ValidateSet('Debug', 'Release', 'E2E')]
    [string]$Configuration = 'Debug',
    [string]$Platform
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

function Find-MSBuild {
    # 1. vswhere で VS2026 (18.x) の正式版を探す。プレビュー版 (Insiders) は対象にしない (-prerelease を付けない)
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (Test-Path $vswhere) {
        $found = & $vswhere -version '[18.0,19.0)' -products * -requires Microsoft.Component.MSBuild `
            -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
        if ($found) { return $found }
    }
    # 2. vswhere に登録されていない場合は既定のインストール先を探す
    #    - VS 本体 (Community など) は 64 ビットの Program Files に、単体の Build Tools は Program Files (x86) に入るので、両方を見る
    #    - 32 ビットの PowerShell では $env:ProgramFiles が (x86) を指すので、64 ビット側は $env:ProgramW6432 で求める
    #    - VS2026 のフォルダ名は 18 か 2026 のどちらも見る
    $bases = @($env:ProgramW6432, $env:ProgramFiles, ${env:ProgramFiles(x86)}) |
        Where-Object { $_ } | Select-Object -Unique
    foreach ($base in $bases) {
        foreach ($folder in '18', '2026') {
            foreach ($edition in 'Enterprise', 'Professional', 'Community', 'BuildTools') {
                $path = Join-Path $base "Microsoft Visual Studio\$folder\$edition\MSBuild\Current\Bin\MSBuild.exe"
                if (Test-Path $path) { return $path }
            }
        }
    }
    throw 'Visual Studio 2026 (正式版) の MSBuild.exe が見つかりません。VS2026 (Community など) と「.NET デスクトップ開発」のワークロードを入れてください。プレビュー版 (Insiders) は対象にしていません (ADR-007)。'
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
