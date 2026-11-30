# TPC-Excel の VBA ソース

[source/](../source/) にある TPC-Excel 本体から、マクロ（VBA）のソースコードを取り出したものです。
TPCVisualLoggingApp で解析の計算を作り直すときに、元の計算式を確かめるために使います。

| フォルダ | 元のファイル | 対応 Excel |
|---|---|---|
| [Tpc-Excel_V16A/vba/](Tpc-Excel_V16A/vba/) | `source/Tpc-Excel_V16A/TPC-Excel.xlt` | Excel 2000/2003 |
| [Tpc-Excel2010_V003/vba/](Tpc-Excel2010_V003/vba/) | `source/Tpc-Excel2010_V003/TPC-Excel2010_V003.xltm` | Excel 2010 |
| [Tpc-Excel2024_V10/vba/](Tpc-Excel2024_V10/vba/) | `source/Tpc-Excel2024_V10/TPC-Excel2024_V10.xltm` | Office 2024 |
| [Tpc-Excel2024_V11/vba/](Tpc-Excel2024_V11/vba/) | `source/Tpc-Excel2024_V11/TPC-Excel2024_V11.xltm` | Office 2024 |

4 つの版で解析の計算は同じです。V16A と V003 で違うのは、Excel 2010 に合わせたグラフ表示と印刷の処理です。

**今後の作業の基準は V11 です**（2026-11-30 Shunsuke）。V11 は V10 のボタンの不具合などを直した版で、開発機（買い切りの Office 2024。Microsoft 365 では確かめていない）で動くことを確かめてあります（[ADR-002](../../../02_design/decisions/ADR-002_tpcexcel-maintenance.md)）。V10 は V003 を元に Office 2024 で動くように直した版で、V11 の元になりました。

V11 のフォルダには、サンプルデータ（`source/Tpc-Excel2024_V11/sampl-data/`）もあります。直線精度のサンプル `linsmpl1.csv`、`linsmpl2.csv` は V11 で加わったもので、ほかの 5 つは V16A の `sampl-data/` と同じです。

### V10 から V11 で変わったところ

取り出した VBA ソースを比べて確かめました（2026-11-30、Claude が比べ、Shunsuke に報告）。V11 の作業は TPCExcel のリポジトリで行われ、変更の経緯はそちらの `docs/backlog.md` にあります。

- 解析の計算のモジュール（`Module1`、`Module2`、`Module11`、`Module21`）は、V10 とバイト単位で同じです。`ThisWorkbook`、`Sheet2`、`CFormButton` も同じです。
- メインシートのボタンで動く手続きを、`Sheet1` から新しい標準モジュール `SheetButtons` に移しました。
  - `Option Private Module` を付けたので、マクロの一覧（Alt+F8）に出ません。
  - 各手続きの先頭でボタンが有効かを確かめるので、灰色（無効）のボタンを押しても動きません。V10 では動いていました。
  - 解析実行の確認は、`ActiveSheet` ではなく ﾛｷﾞﾝｸﾞﾃﾞｰﾀ のシートのセルを見ます。
- **CSV の先頭の説明行を取り除くようになりました**（`SheetButtons.RemoveHeaderRows`）。
  - 新しいセッティング PC の CSV は、1 行目に `機械位置[TASK0_AX1] , 機械位置[TASK0_AX2]` のような説明行が付きます（`linsmpl1.csv`、`linsmpl2.csv`）。
  - 読み込み（`Module11` の `LoadCsvFile`）は変えず、読み込んだあとで、先頭 5 行までの、A 列か B 列に空でも数値でもない値がある行を取り除きます。
  - 説明行も 1 行と数えて読み込むので、データがちょうど上限の行数（32,000 行）のファイルでは、最後の 1 行が入りません。画面には知らされません。今のサンプルは多くても約 2,500 行なので、影響はありません。
  - CSV が空行で始まり、その次に説明行があると、説明行が取り除かれずに残ります（コードを読んでの推測で、試していません）。
  - この 2 つは、TPCExcel の `docs/backlog.md` に直す候補として記録しました。
- グラフのシートのボタンを、文字に合わせた幅にし、グラフに重ならない位置に並べるようにしました（新しいモジュール `ChartButtons`、`UserForm1`）。描画領域や計算には触れていません。
  - 対象は、`UserForm1` で `PlaceChartButtons` を呼ぶようにしたグラフのシート 5 枚です。
  - グラフ 3 つを縦に並べるシート（`UserForm1` の 528〜555 行目あたり）と、解析を選んだときに ﾛｷﾞﾝｸﾞﾃﾞｰﾀ のシートに足す移動ボタンは、V10 と同じ決め打ちの位置のままです。
- ユーザーフォーム（`UserForm1` 以外の `UserForm2`、`3`、`4`、`6`、`8`）は、内部の識別子（`Attribute VB_Base`）が変わっただけで、コードは同じです。

### V003 から V10 で変わったところ

取り出した VBA ソースと、Excel ファイルの中身を比べて確かめました（2026-11-30、Claude が比べ、Shunsuke に報告）。

- 解析の計算のモジュール（`Module1`、`Module2`、`Module11`、`Module21`）は、V003 とバイト単位で同じです。`ThisWorkbook`、`Sheet2` も同じです。
- ワークシートにはセルの数式がありません（V003、V10 とも 0 個）。解析の計算はすべて VBA にあります。
- 変わったのは、メインシートのボタンだけです。`CommandButton1`〜`3` を、ActiveX のコントロールからフォームコントロールのボタンに置き換えています。理由は、コードのコメントでは「ActiveX が Microsoft 365 で既定で無効になったため」とされています。
  - `CFormButton`（新規）: フォームコントロールのボタンを、ActiveX のボタンと同じく `.Enabled` で扱うためのラッパー。
  - `Sheet1`: 既存のコードの `CommandButtonN.Enabled` がそのまま動くように、`CFormButton` を返すプロパティを加え、クリックの手続きを `Private` から `Public` にした。
- ユーザーフォーム（`UserForm1`、`2`、`3`、`4`、`6`、`8`）は、内部の識別子（`Attribute VB_Base`）が変わっただけで、コードは同じです。

## 解析の計算がある場所

| 解析 | モジュール | 手続き |
|---|---|---|
| サーボ応答精度 | `Module2` | `speedckeck`、`speedcalc` |
| 真円精度 | `Module21` | `circleckeck`、`AnalyzeErr` |
| 直線精度 | `Module11` | `linearity_chk` |
| CSV の読み込み | `Module11` | `LoadCsvFile`（V11 では `SheetButtons.LoadLoggingData_Click` から呼ぶ。同じモジュールの `read_csv` は、どの版でもどこからも呼ばれていない。2026-11-30 訂正） |
| 定数（シート名、セル番地、最大点数など） | `Module1` | 先頭の `Public Const` |

## 取り出し方

VBA プロジェクトにはパスワードがかかっていますが、これは VBA エディタで開くのを止めるだけで、ソースコードはファイルの中に圧縮して保存されています。
[scripts/extract_vba.py](../../../../scripts/extract_vba.py) がそれを展開します。

```powershell
.\.venv\Scripts\python scripts\extract_vba.py docs\03_reference\tpcexcel\source\Tpc-Excel_V16A\TPC-Excel.xlt docs\03_reference\tpcexcel\converted\Tpc-Excel_V16A\vba
.\.venv\Scripts\python scripts\extract_vba.py docs\03_reference\tpcexcel\source\Tpc-Excel2010_V003\TPC-Excel2010_V003.xltm docs\03_reference\tpcexcel\converted\Tpc-Excel2010_V003\vba
.\.venv\Scripts\python scripts\extract_vba.py docs\03_reference\tpcexcel\source\Tpc-Excel2024_V10\TPC-Excel2024_V10.xltm docs\03_reference\tpcexcel\converted\Tpc-Excel2024_V10\vba
.\.venv\Scripts\python scripts\extract_vba.py docs\03_reference\tpcexcel\source\Tpc-Excel2024_V11\TPC-Excel2024_V11.xltm docs\03_reference\tpcexcel\converted\Tpc-Excel2024_V11\vba
```

- 文字コードは UTF-8、改行は CRLF で出力します。
- ユーザーフォームの見た目（`.frx`）は取り出しません。フォームのモジュールには、イベント処理のコードだけが入っています。
- 取り出したファイルは手で直さないでください。直したいときは、取り出し直してください。
