<#
.SYNOPSIS
    E2E テスト (quickstart の段 3) を、VS2026 の vstest.console で実行する。モック専用の exe (artifacts/e2e/) だけを起動する。

.DESCRIPTION
    個人の許可設定 (.claude/settings.local.json) で、このスクリプトだけを確認なしで実行できるようにすることを想定している。
    そのため、次のことをスクリプトの中で固定し、引数では変えられないようにしている。
    - 実行するのは tests/TpcVisualLogging.E2ETests の E2E 構成の DLL だけ。
    - 起動される exe は artifacts/e2e/ のモック専用の exe だけ。起動の前の確認 (DLL がない、モック専用の構成でビルドした) は
      テストの MockOnlyGuard が行う (constitution 原則 I、ADR-005)。通常の exe (bin/) は起動しない。
    - 実機テスト (TestCategory=Hardware) は常に除く。-Filter に Hardware を含めた場合は実行せずに止まる (ADR-004)。
    - 始める前に artifacts/e2e/ の exe が開いていたら、実行せずに止まる (scripts/manual-check.ps1 で人が確認している窓かもしれないため)。
    - 終わったら (失敗しても) 後片付けをする。
      - artifacts/e2e/ の exe のうち、E2E を始めたあとに起動したプロセスが残っていたら止める。ほかの場所の exe や、ほかのプロセスには触らない。
      - テストが作った一時フォルダ (%TEMP%\TpcVisualLoggingE2E\ の下) を消す。人の確認用の manual、manual-settings は残す。

    実行中は窓が開き、マウスやフォーカスを取る。人が PC で作業していないときに実行すること。

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts/e2e.ps1
    powershell -ExecutionPolicy Bypass -File scripts/e2e.ps1 -Build
    powershell -ExecutionPolicy Bypass -File scripts/e2e.ps1 -Filter "FullyQualifiedName~UserStory5"
    (-Filter は vstest.console の /TestCaseFilter の書式。-Build を付けると先に scripts/build.ps1 -Configuration E2E -Platform x64 でビルドする)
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
    # test.ps1 と同じ探し方 (ADR-007)
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (Test-Path $vswhere) {
        $installs = & $vswhere -version '[18.0,19.0)' -products * -property installationPath
        foreach ($install in $installs) {
            $path = Join-Path $install 'Common7\IDE\Extensions\TestPlatform\vstest.console.exe'
            if (Test-Path $path) { return $path }
        }
    }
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

# モック専用の exe の場所 (AppSession.ExePath と同じ)
$mockExe = [System.IO.Path]::GetFullPath((Join-Path $root 'artifacts\e2e\TPCVisualLoggingApp.exe'))
$tempRoot = Join-Path ([System.IO.Path]::GetTempPath()) 'TpcVisualLoggingE2E'

function Get-MockApp {
    # artifacts/e2e/ の exe から起動したプロセス
    Get-Process -Name 'TPCVisualLoggingApp' -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -and ([System.IO.Path]::GetFullPath($_.Path) -ieq $mockExe) }
}

function Stop-MockApp([datetime]$startedAfter) {
    # artifacts/e2e/ の exe から、E2E を始めたあとに起動したプロセスだけを止める (人の確認で開いた窓は止めない)
    Get-MockApp |
        Where-Object { $_.StartTime -ge $startedAfter } |
        ForEach-Object {
            Write-Host "残っていたモック専用の exe を止めます (PID $($_.Id))"
            $_.Kill()
            $_.WaitForExit(5000) | Out-Null
        }
}

function Clear-E2ETemp {
    # 人の確認用のフォルダ (manual、manual-settings。scripts/manual-check.ps1 が作る) は残す
    if (-not (Test-Path $tempRoot)) { return }
    foreach ($item in Get-ChildItem -LiteralPath $tempRoot -Force) {
        if ($item.Name -in 'manual', 'manual-settings') { continue }
        try {
            if ($item.PSIsContainer) {
                [System.IO.Directory]::Delete($item.FullName, $true)
            }
            else {
                [System.IO.File]::Delete($item.FullName)
            }
        }
        catch {
            Write-Warning "一時フォルダを消せませんでした: $($item.FullName) ($($_.Exception.Message))"
        }
    }
}

if ($Build) {
    & (Join-Path $PSScriptRoot 'build.ps1') -Configuration E2E -Platform x64
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

$dll = Join-Path $root 'tests\TpcVisualLogging.E2ETests\bin\E2E\net48\TpcVisualLogging.E2ETests.dll'
if (-not (Test-Path $dll)) {
    throw "E2E テストの DLL がありません: $dll`n先にビルドしてください (-Build を付けるか、scripts/build.ps1 -Configuration E2E -Platform x64)。"
}
if (-not (Test-Path $mockExe)) {
    throw "モック専用の exe がありません: $mockExe`n先にビルドしてください (-Build を付けるか、scripts/build.ps1 -Configuration E2E -Platform x64)。"
}

$caseFilter = 'TestCategory!=Hardware'
if ($Filter) { $caseFilter = "($Filter)&$caseFilter" }

$vstest = Find-VsTest
Write-Host "vstest : $vstest"
Write-Host "Tests  : $dll"
Write-Host "App    : $mockExe"
Write-Host "Filter : $caseFilter"
Write-Host '実行中は窓が開き、マウスやフォーカスを取ります。PC を操作しないでください。'

# モック専用の exe が開いていたら始めない (scripts/manual-check.ps1 で人が確認している窓かもしれないので、止めずに知らせる)
$running = @(Get-MockApp)
if ($running.Count -gt 0) {
    throw ("モック専用の exe が開いています (PID " + (($running | ForEach-Object { $_.Id }) -join ', ') +
        ")。人の確認中の窓かもしれないので止めません。閉じてから実行してください。")
}

# 前回の実行で残ったものを片付けてから始める
Clear-E2ETemp

$startedAt = Get-Date
$code = 1
try {
    & $vstest $dll '/Platform:x64' "/TestCaseFilter:$caseFilter"
    $code = $LASTEXITCODE
}
finally {
    Stop-MockApp $startedAt
    Clear-E2ETemp
}
exit $code
