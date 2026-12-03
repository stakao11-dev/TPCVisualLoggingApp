<#
.SYNOPSIS
    単体テストと ViewModel のテスト (quickstart の段 1・2) を、VS2026 の vstest.console で実行する。

.DESCRIPTION
    Claude Code の許可設定 (.claude/settings.json) では、テストの実行はこのスクリプトだけを確認なしで許可している。
    そのため、次のことをスクリプトの中で固定し、引数では変えられないようにしている。
    - 実行するのは tests/TpcVisualLogging.UnitTests の DLL だけ。画面を出さず、exe も起動しない。
      E2E (モック専用の exe を起動するテスト) はここでは実行しない。E2E は vstest.console を直接呼び、人の確認を得て実行する。
    - 実機テスト (TestCategory=Hardware) は常に除く。-Filter に Hardware を含めた場合は実行せずに止まる (ADR-004)。
      実機テストを足すときは、[Category("Hardware")] と [Explicit] の両方を付けること。

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts/test.ps1
    powershell -ExecutionPolicy Bypass -File scripts/test.ps1 -Build
    powershell -ExecutionPolicy Bypass -File scripts/test.ps1 -Filter "FullyQualifiedName~ChartMaximize"
    (-Filter は vstest.console の /TestCaseFilter の書式。-Build を付けると先に scripts/build.ps1 で Debug|x64 をビルドする)
#>
param(
    [string]$Filter,
    [switch]$Build
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

if ($Filter -and $Filter -match 'Hardware') {
    throw '-Filter に Hardware を含めることはできません。実機テストは、人が装置の状態と周りの安全を確かめてから、vstest.console を直接呼んで実行してください (ADR-004)。'
}

function Find-VsTest {
    # 1. vswhere で VS2026 (18.x) の正式版を探す (build.ps1 と同じ考え方。ADR-007)
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (Test-Path $vswhere) {
        $installs = & $vswhere -version '[18.0,19.0)' -products * -property installationPath
        foreach ($install in $installs) {
            $path = Join-Path $install 'Common7\IDE\Extensions\TestPlatform\vstest.console.exe'
            if (Test-Path $path) { return $path }
        }
    }
    # 2. vswhere に登録されていない場合は既定のインストール先を探す
    $bases = @($env:ProgramW6432, $env:ProgramFiles, ${env:ProgramFiles(x86)}) |
        Where-Object { $_ } | Select-Object -Unique
    foreach ($base in $bases) {
        foreach ($folder in '18', '2026') {
            foreach ($edition in 'Enterprise', 'Professional', 'Community', 'BuildTools') {
                $path = Join-Path $base "Microsoft Visual Studio\$folder\$edition\Common7\IDE\Extensions\TestPlatform\vstest.console.exe"
                if (Test-Path $path) { return $path }
            }
        }
    }
    throw 'Visual Studio 2026 (正式版) の vstest.console.exe が見つかりません (ADR-007)。'
}

if ($Build) {
    & (Join-Path $PSScriptRoot 'build.ps1') -Platform x64
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

$dll = Join-Path $root 'tests\TpcVisualLogging.UnitTests\bin\Debug\net48\TpcVisualLogging.UnitTests.dll'
if (-not (Test-Path $dll)) {
    throw "テストの DLL がありません: $dll`n先にビルドしてください (-Build を付けるか、scripts/build.ps1 -Platform x64)。"
}

$caseFilter = 'TestCategory!=Hardware'
if ($Filter) { $caseFilter = "($Filter)&$caseFilter" }

$vstest = Find-VsTest
Write-Host "vstest : $vstest"
Write-Host "Tests  : $dll"
Write-Host "Filter : $caseFilter"
& $vstest $dll '/Platform:x64' "/TestCaseFilter:$caseFilter"
exit $LASTEXITCODE
