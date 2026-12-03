# Contract: E2E のための画面の識別子（AutomationId）

ADR-012（画面は 2 つの言語）、ADR-013（E2E は FlaUI、部品は AutomationId で探す）、ADR-005（モック専用の exe）、[research.md](../research.md) R8、R12。

E2E のテストは、表示の文字ではなく、ここに挙げる `AutomationProperties.AutomationId` で部品を探す。名前を変えるときは、この表と E2E のテストを同じ変更で直す。

## 共通

| AutomationId | 部品 |
|---|---|
| `MainWindow` | 主の窓 |
| `MockOnlyBanner` | 「モックで動いています」の表示（`MockOnly` の exe だけ。原則 I） |
| `Menu.File` / `Menu.Analysis` / `Menu.Settings` / `Menu.Help` | 上のメニューの「ファイル」「解析」「設定」「ヘルプ」（中の項目を出すために開く。「解析」の中は `Analysis.Open.<解析の Id>`） |
| `Menu.File.OpenCsv` | 選んでいるタブに CSV を開く（タブの中の `Analysis.OpenCsv` と同じ。タブがなければ使えない。ADR-016） |
| `Menu.File.OpenWorkspace` / `Menu.File.OpenAnalysis` | 作業全体のファイル／解析ごとのファイルを開く |
| `Menu.File.SaveWorkspace` / `Menu.File.SaveWorkspaceAs` | 作業全体を上書き保存（Ctrl+S。まだ名前がなければ名前を付けて保存と同じ）／作業全体に名前を付けて保存（Ctrl+Shift+S）。解析ごとの保存は「ファイル」メニューに置かず、タブの中（`Analysis.Save`）とタブの見出しの右クリック（`Tab.Menu.Save`）に置く（MVP の確認 #35、#36） |
| `Menu.File.ExportResultCsv` | 解析の結果を CSV に書き出す |
| `Menu.File.Exit` | アプリを閉じる（右上の × と同じ。閉じる前の確認 FR-039a を通る） |
| `TitleBarMinimizeButton` / `TitleBarMaximizeButton` / `TitleBarCloseButton` | タイトルバーの最小化・最大化・閉じるのボタン（WPF UI の TitleBar が付ける名前。タイトルバーそのものは UI Automation に出ない） |
| `Menu.Settings.Language` | 言語の設定 |
| `Menu.Help.TpcExcelDifferences` | TPC-Excel との違いの一覧 |
| `StartPage` | タブが 1 つもないときの画面（ADR-016） |
| `StartPage.Open.<解析の Id>` | タブが 1 つもないときの、解析を選ぶボタン（例: `StartPage.Open.Linearity`） |
| `ImportErrorDialog` | 読み込めない理由の一覧 |
| `ImportErrorDialog.Items` / `ImportErrorDialog.Close` | 読み込めない理由の一覧の中身／閉じるボタン |
| `Import.Progress` / `Import.Cancel` | 読み込み中の進み具合／読み込みの取り消し（主の窓の下に、読み込み中だけ出す。spec の Edge Cases「非常に大きなデータ」） |
| `ParityDifferencesDialog` | TPC-Excel との違いの一覧の画面（`Menu.Help.TpcExcelDifferences` で開く） |
| `UnsavedChangesDialog` | 保存していない変更の確認（FR-039a） |
| `UnsavedChangesDialog.Items` | 保存していない解析とデータの一覧 |
| `UnsavedChangesDialog.Save` / `UnsavedChangesDialog.Discard` / `UnsavedChangesDialog.Cancel` | 保存して閉じる（開く）／保存しないで閉じる（開く）／キャンセル |
| `AnalysisTabs` | 解析のタブ。保存していない変更のあるタブは、見出しの名前の終わりに「*」を付ける（FR-039a。MVP の確認 #35） |
| `Tab.Menu.Save` / `Tab.Menu.SaveAs` | タブの見出しを右クリックしたときのメニューの、この解析を上書き保存／名前を付けて保存（`Analysis.Save` / `Analysis.SaveAs` と同じ） |

## 解析の画面（どの解析にも共通）

| AutomationId | 部品 |
|---|---|
| `Analysis.Open.<解析の Id>` | 解析を選ぶメニュー（空のタブができる。例: `Analysis.Open.Circularity`） |
| `Analysis.OpenCsv` | タブの中の「CSV を開く」（ADR-016） |
| `Analysis.Save` / `Analysis.SaveAs` | タブの中の上の帯（「CSV を開く」の近く）の、この解析を解析ごとのファイルに上書き保存（まだ保存先がなければ名前を付けて保存と同じ）／名前を付けて保存（FR-039。MVP の確認 #35、#36） |
| `Analysis.DataFileName` | タブに読み込んだデータのファイル名（名前にファイル名を出す） |
| `Analysis.InitialGuessNote` | 直線精度の基準直線と範囲の初期値が目安で、直す前提の値であることの注記（FR-029） |
| `Analysis.ValidationMessages` | 解析の設定の入力の誤りの一覧（「解析」ボタンの近く） |
| `Analysis.Preview` | 真円精度・直線精度で、最初に「解析」を押すまでグラフの場所に出す X-Y の軌跡（FR-010） |
| `Analysis.Settings.ControlCycleUnit` | サーボ応答精度の制御周期の単位（ms、μs。ADR-017） |
| `Analysis.Run` | 「解析」ボタン |
| `Analysis.SettingsChangedIndicator` | 入力欄がグラフの設定と違うことの印 |
| `Analysis.Settings.<設定の名前>` | 入力欄（例: `Analysis.Settings.Radius`） |
| `Analysis.Columns.<列の名前>` | 解析に使う列の選択（例: `Analysis.Columns.X`） |
| `Analysis.Columns.NeedsSelection` | 「解析に使う列を選んでください」の表示（選んでいない枠があるとき。FR-015） |
| `Analysis.Columns.<列の名前>.NeedsReview` | 列の役割を直した結果、役割から選ぶ列と違うようになった枠の知らせ（選んである列は変えない） |
| `Data.ColumnRoles.Open` / `Data.ColumnRoles.Summary` | 列の役割の画面を開くボタン／列の役割の短いまとめ（例: 「9 列」） |
| `ColumnRolesDialog` | 列の役割の画面（別の画面。1 列 1 行の表。FR-006） |
| `ColumnRolesDialog.Rows` | 列の役割の画面の表（1 列 1 行。中の部品は `Data.Columns.<列の番号>.*`） |
| `ColumnRolesDialog.Usage` | この解析が使う列の役割の説明 |
| `Data.Columns.<列の番号>.Item` / `.Task` / `.Axis` | 列の役割の画面の、項目・タスク・軸（列の番号は 0 始まり。例: `Data.Columns.2.Item`） |
| `Data.Columns.<列の番号>.UsedAs` | 列の役割の画面の、解析に使っている枠の印（例: 「X に使用」） |
| `ColumnRolesDialog.OK` / `ColumnRolesDialog.Cancel` | 直した役割を反映する／何も変えずに閉じる |
| `Analysis.Chart.<グラフの名前>` | グラフ（例: `Analysis.Chart.Main`、`Analysis.Chart.Locus`、`Analysis.Chart.L`）。グラフの隅に出す今の目盛の値（FR-038。1 行に 1 つの軸）を、この部品の HelpText にも出す（グラフの中の文字は UI Automation で読めないため。E2E で目盛の変化を確かめるのに使う） |
| `Analysis.AppliedSettings` | グラフに出す、計算に使った設定（FR-016a） |
| `Analysis.ParityNote` | TPC-Excel との違いの注記 |
| `Compare.Partner` | 比べる相手のタブを選ぶ部品（同じ解析で、データのあるほかのタブを、タブの見出しで並べる。選ぶと比べ始める。[ADR-018](../../../docs/02_design/decisions/ADR-018_compare-across-tabs.md)） |
| `Compare.NoPartner` | 比べる相手の候補がないときの知らせ（同じ解析のほかのタブで CSV を開くよう案内する） |
| `Compare.Stop` | 比べるのをやめる |
| `Compare.StoppedNotice` | 比べるのをやめた知らせ（相手のタブを閉じた、相手のタブのデータを置き換えた。FR-032） |
| `Compare.Side.Left` / `Compare.Side.Right` | 帯に出すデータと解析の設定の「左／右」の切り替え（FR-034）。中の部品は 1 つのデータのときと同じ（`Analysis.Settings.<設定の名前>`、`Analysis.Run`、`Analysis.Columns.<列の名前>` など） |
| `Compare.Offset.Left` / `Compare.Offset.Right` | 横軸のずらし量（FR-034a。サーボ応答精度は ms、直線精度は点の数） |
| `Compare.Offset.Left.Up` / `.Down`、`Compare.Offset.Right.Up` / `.Down` | ずらし量を 1 刻み（1 点ぶん）変える ▲▼ のボタン（ADR-018 の追記） |
| `Compare.Splitter` | 並べるときの左右の境界（つかんで動かし、ダブルクリックで元に戻す） |
| `Analysis.Splitter.Locus` / `Analysis.Splitter.L` / `Analysis.Splitter.Ex` | 直線精度の、軌跡と L・Ex・Ey の境界、L と Ex の境界、Ex と Ey の境界 |
| `Analysis.Chart.<グラフの名前>.Maximize` | 複数のグラフを出す解析（直線精度）の、各グラフの隅の「最大化／元に戻す」（押すたびに切り替わる。今の状態は切り替えの状態で読む。FR-031a、[ADR-020](../../../docs/02_design/decisions/ADR-020_maximize-chart-and-band-layout.md)）。例: `Analysis.Chart.Ex.Maximize` |
| `Display.IndexAxis` | 直線精度の L・Ex・Ey の横軸の選び方（点の番号／範囲の中の番号。FR-034b）。帯の「表示」（「解析」ボタンの下） |
| `Display.Series1Visible` / `Display.Series2Visible` | サーボ応答精度の第 1 列・第 2 列の表示・非表示（FR-019）。帯の「表示」 |
| `Compare.Mode.SideBySide` / `Compare.Mode.Overlay` | 並べる／重ねる |
| `Compare.OverlayUnavailableReason` | 重ねられない理由 |
| `Compare.Notice` | 重ねている途中で重ねられなくなり、「並べる」に切り替えた知らせ |
| `Compare.Left` / `Compare.Right` | 並べるときの左右のグラフ（中の部品は `Analysis.Chart.<グラフの名前>`） |
| `Compare.Header.Left` / `Compare.Header.Right` | 並べるときの左右の見出し（ファイル名。FR-034） |
| `Compare.Overlay` | 重ねるときのグラフ（中の部品は `Analysis.Chart.<グラフの名前>`） |
| `Analysis.Settings.DeviationScale` | 真円精度の偏差スケール（帯の「解析の設定」の並び。FR-022、[ADR-019](../../../docs/02_design/decisions/ADR-019_scale-by-mouse-and-deviation-scale.md)） |
| `Analysis.Settings.FitDeviationScale` | 偏差スケールの「データに合わせる」（FR-022） |
| `Scale.Reset` | 帯の「表示範囲を元に戻す」（すべての軸を初めの表示範囲に戻す。FR-035） |
