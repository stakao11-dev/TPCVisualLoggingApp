<#
.SYNOPSIS
    開いている TPC-Excel V11 の「測定結果」シートを、正解値の CSV に書き出す。

.DESCRIPTION
    spec 001 の自動テストで使う正解値を作るためのスクリプト
    (docs/03_reference/tpcexcel/v11-expected-values.md)。

    - 起動している Excel に COM でつなぐ。Excel を起動はしない。
    - TPC-Excel のブック (1 枚目のシートの A3 にデータがあり、F5 に解析方法があるもの) を探す。
      2 つ以上あれば、どちらを書き出すか決められないので止まる。
    - 解析の種類は、「測定結果」シートのどの列に値があるかで見分ける
      (サーボ応答精度は K4、真円精度は Q3、直線精度は L3)。
    - 「測定結果」シート (2 枚目) を、A1 から値のある最後の行・列まで、セルの並びのまま書き出す。
      数値は倍精度の値を丸めずに書き出す (.NET の "R" 形式)。Excel の CSV 保存は最大 15 桁になる。
    - 出力のファイル名は「元のファイル名_解析の種類.csv」(例: servosmpl1_servo.csv)。
      文字コードは UTF-8 (BOM なし)、改行は CRLF。
    - 書き出すたびに、解析の種類、元のファイル名、点数、入力値、Excel の版を export-log.csv に足す。
    - -Close を付けると、書き出したあとでブックを保存せずに閉じる。

    TPC-Excel のブックの操作 (解析方法選択、データの読み込み、入力値、解析実行) は人が行う。
    このスクリプトは、ブックの中身を読むだけで、マクロは実行しない。

    PowerShell 5.1 が日本語を読み違えないよう、このファイルは BOM 付きの UTF-8 で保存する。
    文字列の比較には日本語を使わない (シート名や解析方法の名前は、位置とセルで見分ける)。

.PARAMETER OutDir
    CSV と export-log.csv を書き出すフォルダ。なければ作る。

.PARAMETER Close
    書き出したあとで、TPC-Excel のブックを保存せずに閉じる。

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts/export_tpcexcel_result.ps1 -OutDir C:\work\expected -Close
#>
param(
    [Parameter(Mandatory = $true)][string]$OutDir,
    [switch]$Close
)
$ErrorActionPreference = 'Stop'
$inv = [Globalization.CultureInfo]::InvariantCulture

$xl = [Runtime.InteropServices.Marshal]::GetActiveObject('Excel.Application')

# TPC-Excel のブックを探す
$target = $null
foreach ($wb in $xl.Workbooks) {
    if ($wb.Worksheets.Count -lt 2) { continue }
    $ws1 = $wb.Worksheets.Item(1)
    if ($null -ne $ws1.Range('A3').Value2 -and $null -ne $ws1.Range('F5').Value2) {
        if ($null -ne $target) { throw "More than one TPC-Excel workbook is open. Close the others first." }
        $target = $wb
    }
}
if ($null -eq $target) { throw "No TPC-Excel workbook with loaded data was found." }

$ws1 = $target.Worksheets.Item(1)   # ﾛｷﾞﾝｸﾞﾃﾞｰﾀ
$ws2 = $target.Worksheets.Item(2)   # 測定結果

# 解析の種類を、結果が書かれた列で見分ける
#   servo: H4/K4 (速度)   circle: Q3/R3 (拡大した位置)   line: E3/L3 (L)
$kind = $null
if ($null -ne $ws2.Range('Q3').Value2) { $kind = 'circle' }
elseif ($null -ne $ws2.Range('L3').Value2) { $kind = 'line' }
elseif ($null -ne $ws2.Range('K4').Value2) { $kind = 'servo' }
if ($null -eq $kind) { throw "The result sheet has no results. Press the run button first." }

$srcFile = [string]$ws1.Range('G4').Value2
if ([string]::IsNullOrWhiteSpace($srcFile)) { throw "File name (G4) is empty." }
$base = [IO.Path]::GetFileNameWithoutExtension($srcFile)
$outName = "{0}_{1}.csv" -f $base, $kind

# 入力値 (セル番地は Module1 の定数)
$cells = switch ($kind) {
    'servo'  { @('H6') }
    'circle' { @('H6', 'H7', 'H8', 'H9') }
    'line'   { @('G7', 'H7', 'G8', 'H8', 'H10', 'H11') }
}
$inputs = ($cells | ForEach-Object { "{0}={1}" -f $_, $ws1.Range($_).Value2 }) -join ' '

# データの点数 (ﾛｷﾞﾝｸﾞﾃﾞｰﾀの A3 から下)
$n = 0
$r = 3
while ($null -ne $ws1.Cells.Item($r, 1).Value2) { $n++; $r++ }

# 測定結果のシートを一度に読む
$last = $ws2.Cells.SpecialCells(11)   # xlCellTypeLastCell
$rows = $last.Row
$cols = $last.Column
$vals = $ws2.Range($ws2.Cells.Item(1, 1), $ws2.Cells.Item($rows, $cols)).Value2

# 末尾の空の行と列を切り詰める (TPC-Excel は 32,000 行目までを範囲にしている)
$lastRow = 0; $lastCol = 0
for ($i = 1; $i -le $rows; $i++) {
    for ($j = 1; $j -le $cols; $j++) {
        if ($null -ne $vals[$i, $j] -and [string]$vals[$i, $j] -ne '') {
            if ($i -gt $lastRow) { $lastRow = $i }
            if ($j -gt $lastCol) { $lastCol = $j }
        }
    }
}
$rows = $lastRow
$cols = $lastCol

function Format-Cell($v) {
    if ($null -eq $v) { return '' }
    if ($v -is [double]) { return $v.ToString('R', $inv) }
    $s = [string]$v
    if ($s -match '[",\r\n]') { return '"' + $s.Replace('"', '""') + '"' }
    return $s
}

$sb = New-Object Text.StringBuilder
for ($i = 1; $i -le $rows; $i++) {
    $line = New-Object 'string[]' $cols
    for ($j = 1; $j -le $cols; $j++) { $line[$j - 1] = Format-Cell $vals[$i, $j] }
    [void]$sb.Append(($line -join ',')).Append("`r`n")
}

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$outPath = Join-Path $OutDir $outName
$utf8 = New-Object Text.UTF8Encoding($false)
[IO.File]::WriteAllText($outPath, $sb.ToString(), $utf8)

# 記録
$logPath = Join-Path $OutDir 'export-log.csv'
if (-not (Test-Path $logPath)) {
    [IO.File]::WriteAllText($logPath, "exported_at,output,source_file,analysis,points,inputs,workbook,excel_version,excel_build`r`n", $utf8)
}
$rec = '{0},{1},{2},{3},{4},"{5}",{6},{7},{8}' -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'), $outName, $srcFile, $kind, $n, $inputs, $target.Name, $xl.Version, $xl.Build
[IO.File]::AppendAllText($logPath, $rec + "`r`n", $utf8)

"Exported : $outPath"
"Analysis : $kind   Source: $srcFile   Points: $n"
"Inputs   : $inputs"
"Sheet    : $rows rows x $cols columns"
"Excel    : $($xl.Version) build $($xl.Build)   Workbook: $($target.Name)"

if ($Close) {
    $target.Close($false)
    "Closed the workbook without saving."
}
