<#
.SYNOPSIS
    人の確認のために、テスト用のサンプルを決まったフォルダにコピーし、そこを初期フォルダにしてモック専用の exe (artifacts/e2e/) を起動する。

.DESCRIPTION
    - サンプルの CSV (TPC-Excel の sampl-data と、ロギングの tpc-logging) を %TEMP%\TpcVisualLoggingE2E\manual\ にコピーする。
      原本 (docs/03_reference/*/source/) は開かないので、確認中に保存しても原本のフォルダは汚れない。
      サンプルは毎回上書きする。確認中に保存したファイルは、-Clean を付けない限り残す。
    - 環境変数 TPCVL_INITIAL_DIR にそのフォルダを入れて起動する。ファイルを選ぶ画面 (開く、保存する) がそのフォルダから始まる
      (contracts/user-settings.md)。
    - 環境変数 TPCVL_SETTINGS_DIR に %TEMP%\TpcVisualLoggingE2E\manual-settings\ を入れる。利用者の設定 (%LOCALAPPDATA%) を書き換えず、
      画面の言語などは確認のたびに引き継ぐ。
    - 起動するのは artifacts/e2e/ のモック専用の exe だけ。起動の前に、E2E テストの MockOnlyGuard と同じ確認
      (通信ライブラリの DLL がない、本物の取得部品がない、モック専用の構成でビルドした) を行い、1 つでも満たさなければ起動しない
      (constitution 原則 I、ADR-005)。通常の exe (bin/) は起動しない。
    - scripts/e2e.ps1 の後片付けは、manual と manual-settings のフォルダを消さない。

    個人の許可設定 (.claude/settings.local.json) で、確認なしで実行できるようにすることを想定している。

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts/manual-check.ps1
    powershell -ExecutionPolicy Bypass -File scripts/manual-check.ps1 -Build
    powershell -ExecutionPolicy Bypass -File scripts/manual-check.ps1 -Clean
    (-Build を付けると先に scripts/build.ps1 -Configuration E2E -Platform x64 でビルドする。
     -Clean を付けると、コピーの前に manual のフォルダを空にする。確認中に保存したファイルも消える)
#>
param(
    [switch]$Build,
    [switch]$Clean
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

$tempRoot = Join-Path ([System.IO.Path]::GetTempPath()) 'TpcVisualLoggingE2E'
$manualDir = Join-Path $tempRoot 'manual'
$settingsDir = Join-Path $tempRoot 'manual-settings'
$mockExe = [System.IO.Path]::GetFullPath((Join-Path $root 'artifacts\e2e\TPCVisualLoggingApp.exe'))

$sampleFolders = @(
    (Join-Path $root 'docs\03_reference\tpcexcel\source\Tpc-Excel2024_V11\sampl-data'),
    (Join-Path $root 'docs\03_reference\rtmc64\source\tpc-logging')
)

function Test-MockOnlyExe([string]$exe) {
    # E2E テストの MockOnlyGuard (tests/TpcVisualLogging.E2ETests/Support/MockOnlyGuard.cs) と同じ確認。満たさない理由の一覧を返す
    $problems = @()
    if (-not (Test-Path $exe)) { return @("exe がない: $exe") }
    $dir = Split-Path -Parent $exe
    foreach ($name in 'Rt64eccomnt64.dll', 'Rt64eccomnt.dll') {
        if (Get-ChildItem -Path $dir -Filter $name -Recurse -File -ErrorAction SilentlyContinue) {
            $problems += "通信ライブラリの DLL がある: $name"
        }
    }
    foreach ($file in Get-ChildItem -Path $dir -Filter '*.Acquisition.*.dll' -Recurse -File -ErrorAction SilentlyContinue) {
        $problems += "本物の取得部品のアセンブリがある: $($file.Name)"
    }

    # AssemblyMetadata("TpcVisualLogging.BuildFlavor", "MockOnly") の値の並び (キーと値の SerString) を、exe を読み込まずにバイト列で探す
    $utf8 = [System.Text.Encoding]::UTF8
    $key = $utf8.GetBytes('TpcVisualLogging.BuildFlavor')
    $value = $utf8.GetBytes('MockOnly')
    $pattern = [byte[]](@([byte]$key.Length) + $key + @([byte]$value.Length) + $value)
    # Latin-1 は 1 バイトを 1 文字に置き換えるので、バイト列の検索を文字列の検索で行える
    $latin1 = [System.Text.Encoding]::GetEncoding(28591)
    $haystack = $latin1.GetString([System.IO.File]::ReadAllBytes($exe))
    $needle = $latin1.GetString($pattern)
    if ($haystack.IndexOf($needle, [System.StringComparison]::Ordinal) -lt 0) {
        $problems += 'モック専用の構成でビルドされていない (TpcVisualLogging.BuildFlavor = MockOnly がない)'
    }
    return $problems
}

if ($Build) {
    & (Join-Path $PSScriptRoot 'build.ps1') -Configuration E2E -Platform x64
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

$problems = @(Test-MockOnlyExe $mockExe)
if ($problems.Count -gt 0) {
    throw ("モック専用の exe の確認に通らないので起動しません (ADR-005):`n" + ($problems -join "`n") +
        "`n先にビルドしてください (-Build を付けるか、scripts/build.ps1 -Configuration E2E -Platform x64)。")
}

if ($Clean -and (Test-Path $manualDir)) {
    [System.IO.Directory]::Delete($manualDir, $true)
}
New-Item -ItemType Directory -Force -Path $manualDir | Out-Null
New-Item -ItemType Directory -Force -Path $settingsDir | Out-Null

$copied = 0
foreach ($folder in $sampleFolders) {
    if (-not (Test-Path $folder)) {
        Write-Warning "サンプルのフォルダがありません: $folder"
        continue
    }
    foreach ($file in Get-ChildItem -Path $folder -Filter '*.csv' -File) {
        $dest = Join-Path $manualDir $file.Name
        Copy-Item -LiteralPath $file.FullName -Destination $dest -Force
        # 原本が読み取り専用でも、コピーは書けるようにする
        [System.IO.File]::SetAttributes($dest, [System.IO.FileAttributes]::Normal)
        $copied++
    }
}

# 起動する exe に環境変数を引き継ぐ (このスクリプトのプロセスの中だけで変わる)
$env:TPCVL_INITIAL_DIR = $manualDir
$env:TPCVL_SETTINGS_DIR = $settingsDir
$process = Start-Process -FilePath $mockExe -PassThru

Write-Host "サンプル   : $copied 個を $manualDir にコピーしました"
Write-Host "初期フォルダ: $manualDir (ファイルを選ぶ画面はここから始まります)"
Write-Host "設定       : $settingsDir"
Write-Host "起動       : $mockExe (PID $($process.Id))"
