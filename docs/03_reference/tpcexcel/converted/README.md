# TPC-Excel の VBA ソース

[source/](../source/) にある TPC-Excel 本体から、マクロ（VBA）のソースコードを取り出したものです。
TPCVisualLoggingApp で解析の計算を作り直すときに、元の計算式を確かめるために使います。

| フォルダ | 元のファイル | 対応 Excel |
|---|---|---|
| [Tpc-Excel_V16A/vba/](Tpc-Excel_V16A/vba/) | `source/Tpc-Excel_V16A/TPC-Excel.xlt` | Excel 2000/2003 |
| [Tpc-Excel2010_V003/vba/](Tpc-Excel2010_V003/vba/) | `source/Tpc-Excel2010_V003/TPC-Excel2010_V003.xltm` | Excel 2010 |
| [Tpc-Excel2024_V10/vba/](Tpc-Excel2024_V10/vba/) | `source/Tpc-Excel2024_V10/TPC-Excel2024_V10.xltm` | Office 2024（Microsoft 365） |

3 つの版で解析の計算は同じです。V16A と V003 で違うのは、Excel 2010 に合わせたグラフ表示と印刷の処理です。

**今後の作業の基準は V10 です**（2026-11-30 Shunsuke）。V10 は V003 を元に不具合を直し、開発機（Office 2024）で動くことを確かめた版です（[ADR-002](../../../02_design/decisions/ADR-002_tpcexcel-maintenance.md)）。

### V003 から V10 で変わったところ

取り出した VBA ソースと、Excel ファイルの中身を比べて確かめました（2026-11-30、Claude が比べ、Shunsuke に報告）。

- 解析の計算のモジュール（`Module1`、`Module2`、`Module11`、`Module21`）は、V003 とバイト単位で同じです。`ThisWorkbook`、`Sheet2` も同じです。
- ワークシートにはセルの数式がありません（V003、V10 とも 0 個）。解析の計算はすべて VBA にあります。
- 変わったのは、メインシートのボタンだけです。Microsoft 365 で ActiveX のコントロールが既定で無効になったため、`CommandButton1`〜`3` をフォームコントロールのボタンに置き換えています。
  - `CFormButton`（新規）: フォームコントロールのボタンを、ActiveX のボタンと同じく `.Enabled` で扱うためのラッパー。
  - `Sheet1`: 既存のコードの `CommandButtonN.Enabled` がそのまま動くように、`CFormButton` を返すプロパティを加え、クリックの手続きを `Private` から `Public` にした。
- ユーザーフォーム（`UserForm1`〜`8`）は、内部の識別子（`Attribute VB_Base`）が変わっただけで、コードは同じです。

## 解析の計算がある場所

| 解析 | モジュール | 手続き |
|---|---|---|
| サーボ応答精度 | `Module2` | `speedckeck`、`speedcalc` |
| 真円精度 | `Module21` | `circleckeck`、`AnalyzeErr` |
| 直線精度 | `Module11` | `linearity_chk` |
| CSV の読み込み | `Module11` | `read_csv` |
| 定数（シート名、セル番地、最大点数など） | `Module1` | 先頭の `Public Const` |

## 取り出し方

VBA プロジェクトにはパスワードがかかっていますが、これは VBA エディタで開くのを止めるだけで、ソースコードはファイルの中に圧縮して保存されています。
[scripts/extract_vba.py](../../../../scripts/extract_vba.py) がそれを展開します。

```powershell
.\.venv\Scripts\python scripts\extract_vba.py docs\03_reference\tpcexcel\source\Tpc-Excel_V16A\TPC-Excel.xlt docs\03_reference\tpcexcel\converted\Tpc-Excel_V16A\vba
.\.venv\Scripts\python scripts\extract_vba.py docs\03_reference\tpcexcel\source\Tpc-Excel2010_V003\TPC-Excel2010_V003.xltm docs\03_reference\tpcexcel\converted\Tpc-Excel2010_V003\vba
.\.venv\Scripts\python scripts\extract_vba.py docs\03_reference\tpcexcel\source\Tpc-Excel2024_V10\TPC-Excel2024_V10.xltm docs\03_reference\tpcexcel\converted\Tpc-Excel2024_V10\vba
```

- 文字コードは UTF-8、改行は CRLF で出力します。
- ユーザーフォームの見た目（`.frx`）は取り出しません。フォームのモジュールには、イベント処理のコードだけが入っています。
- 取り出したファイルは手で直さないでください。直したいときは、取り出し直してください。
