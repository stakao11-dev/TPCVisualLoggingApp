# Contract: E2E のための画面の識別子（AutomationId）

ADR-012（画面は 2 つの言語）、ADR-013（E2E は FlaUI、部品は AutomationId で探す）、ADR-005（モック専用の exe）、[research.md](../research.md) R8、R12。

E2E のテストは、表示の文字ではなく、ここに挙げる `AutomationProperties.AutomationId` で部品を探す。名前を変えるときは、この表と E2E のテストを同じ変更で直す。

## 共通

| AutomationId | 部品 |
|---|---|
| `MainWindow` | 主の窓 |
| `MockOnlyBanner` | 「モックで動いています」の表示（`MockOnly` の exe だけ。原則 I） |
| `Menu.File.OpenCsv` | CSV を開く |
| `Menu.File.OpenWorkspace` / `Menu.File.OpenAnalysis` | 作業全体のファイル／解析ごとのファイルを開く |
| `Menu.File.SaveWorkspace` / `Menu.File.SaveAnalysis` | 作業全体を保存／今の解析を解析ごとのファイルに保存 |
| `Menu.File.ExportResultCsv` | 解析の結果を CSV に書き出す |
| `Menu.File.Exit` | アプリを閉じる（右上の × と同じ。閉じる前の確認 FR-039a を通る） |
| `TitleBarMinimizeButton` / `TitleBarMaximizeButton` / `TitleBarCloseButton` | タイトルバーの最小化・最大化・閉じるのボタン（WPF UI の TitleBar が付ける名前。タイトルバーそのものは UI Automation に出ない） |
| `Menu.Settings.Language` | 言語の設定 |
| `Menu.Help.TpcExcelDifferences` | TPC-Excel との違いの一覧 |
| `DatasetList` | データの一覧。各行は `Dataset.<表示の順の番号>` |
| `ImportErrorDialog` | 読み込めない理由の一覧 |
| `UnsavedChangesDialog` | 保存していない変更の確認（FR-039a） |
| `UnsavedChangesDialog.Items` | 保存していない解析とデータの一覧 |
| `UnsavedChangesDialog.Save` / `UnsavedChangesDialog.Discard` / `UnsavedChangesDialog.Cancel` | 保存して閉じる（開く）／保存しないで閉じる（開く）／キャンセル |
| `AnalysisTabs` | 解析のタブ |

## 解析の画面（どの解析にも共通）

| AutomationId | 部品 |
|---|---|
| `Analysis.Open.<解析の Id>` | 解析を開くメニュー（例: `Analysis.Open.Circularity`） |
| `Analysis.Run` | 「解析」ボタン |
| `Analysis.SettingsChangedIndicator` | 入力欄がグラフの設定と違うことの印 |
| `Analysis.Settings.<設定の名前>` | 入力欄（例: `Analysis.Settings.Radius`） |
| `Analysis.Columns.<列の名前>` | 解析に使う列の選択（例: `Analysis.Columns.X`） |
| `Analysis.Chart.<グラフの名前>` | グラフ（例: `Analysis.Chart.Main`、`Analysis.Chart.Locus`、`Analysis.Chart.L`） |
| `Analysis.AppliedSettings` | グラフに出す、計算に使った設定（FR-016a） |
| `Analysis.ParityNote` | TPC-Excel との違いの注記 |
| `Compare.Start` / `Compare.Stop` | 比べる／やめる |
| `Compare.Mode.SideBySide` / `Compare.Mode.Overlay` | 並べる／重ねる |
| `Compare.OverlayUnavailableReason` | 重ねられない理由 |
| `Scale.<軸の名前>.Min` / `Scale.<軸の名前>.Max` | 目盛の数値の入力 |
| `Scale.DeviationScale` | 偏差スケール |
| `Scale.Save` / `Scale.Load` | 目盛の保存／呼び出し |
