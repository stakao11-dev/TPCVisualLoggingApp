# Research: spec 001（CSV を読み込んで TPC-Excel と同じ 3 つの解析を行う）

`/speckit-plan` の Phase 0 で決めたこと。各項目は「決定」「理由」「比べた案」の順に書く。根拠は [spec.md](spec.md)、[constitution](../../.specify/memory/constitution.md)、ADR-001〜013。

---

## R1. TPC-Excel と計算をそろえるための細部（原則 II）

V11 の VBA（[converted/Tpc-Excel2024_V11/vba/](../../docs/03_reference/tpcexcel/converted/Tpc-Excel2024_V11/vba/)）を読んで、式だけでなく、丸め方や範囲の決め方まで合わせる。

### サーボ応答精度（`Module2.speedcalc`）

- **決定**: 2 点目以降の各点 i について、速度 = (p[i] − p[i−1]) × 1000 ÷ 制御周期、時間 = (i − 1) × 制御周期（2 点目が 0 ms）。2 つの列で同じ。制御周期は `double` で持つ（癖 A を直す。FR-017）。
- **理由**: VBA は `feed × 1000 / rtctim`（`rtctim` は `Integer`）。整数の ms では、`double` で計算しても同じ値になる。時間は `cnt` に `rtctim` を足していくので、`(i − 1) × 制御周期` と、整数の ms では一致する。小数の制御周期では足し算の誤差が出ないよう、掛け算で求める。
- **比べた案**: 時間を足し算で求める（VBA と同じ）→ 0.25 ms などで誤差がたまるので採らない。整数の ms では結果は同じ。
- **補足**: VBA のループは 1 列目（A 列）が空になるまで回る。アプリでは値が欠けたファイルを読み込まない（FR-009）ので、2 つの列の点の数はいつも同じ。

### 真円精度（`Module21.circleckeck`、`AnalyzeErr`）

- **決定**:
  1. 各点を (x − 中心X, y − 中心Y) に移す。
  2. 角度 θ = `Math.Atan2(y', x')`。**Excel の `WorksheetFunction.Atan2(x, y)` は引数の順が数学の関数と逆**（`ATAN2(x_num, y_num)`）なので、VBA の `Atan2(datX, datY)` は数学の atan2(y, x) にあたる。
  3. 癖 B を直す: VBA は `x' × y' = 0` のとき θ = 0 にしている。アプリは常に `Math.Atan2` で求める（(0, 0) は 0）。TPC-Excel の値（θ = 0）も別に求め、違う点があれば注記を出す（FR-024）。
  4. r = √(x'² + y'²)、拡大した半径 = R + (R ÷ 12 ÷ スケール) × (r − R)、拡大した位置 = (cos θ × 拡大した半径, sin θ × 拡大した半径)。
  5. 開始 30° の範囲（癖 C は同じにする）: 角度[度] = θ × 180 ÷ π を **VBA の `Mod` と同じ規則**で 360 の剰余にし（下記）、負なら 360 を足す。1 点目の角度を基準にし、基準 ± 30 の外に出た最初の点まで（**その点を含む**）を範囲に入れる。0°/360° をまたぐときの扱いも VBA と同じ（またぎを考えない）。
  6. 理想円は角度 0〜360 の 1 度刻み（361 点）で、X = R sin、Y = R cos。破線の円は R ± R/12。
- **VBA の `Mod`**: 割られる数と割る数を整数に丸めてから剰余を求め、符号は割られる数に合わせる。丸めは VBA の整数への変換と同じく**偶数丸め**（0.5 ちょうどは偶数へ）。アプリでは `Math.Round(x, MidpointRounding.ToEven)` で整数にしてから `%` を使う。
  - **確かめること**: V11 の正解値（`cirsmpl1_circle.csv`、`cirsmpl2_circle.csv` の T、U 列）と範囲の点の数が一致すること。0.5 ちょうどの角度は作ったデータで別に確かめる。正解値と食い違ったら、丸めの規則を見直す。
- **理由**: 開始 30° の範囲は境目の点が 1 つ入るかどうかで結果が変わるので、丸めとループの順序まで写す。
- **比べた案**: 角度を丸めずに判定する → 癖 C を直すことになり、ADR-011 の決定（同じにする）に反する。

### 直線精度（`Module11.linearity_chk`）

- **決定**: 基準直線の始点 (rx0, ry0)、終点 (rx1, ry1)、dx = rx1 − rx0、dy = ry1 − ry0 として、各点 (x, y) について
  - Ex = (dy² (x − rx0) − dx dy (y − ry0)) ÷ (dx² + dy²)
  - Ey = (dx² (y − ry0) − dx dy (x − rx0)) ÷ (dx² + dy²)
  - L = √(Ex² + Ey²)
  を、VBA と同じ式の形（同じ順序の演算）で求める。範囲は点の番号の開始〜終了（1 始まり）。
- **理由**: 式の形を変えると、倍精度の丸めの違いが出る。同じ形にしておけば、許容する誤差を小さくできる。
- **TPC-Excel との違い（入力の扱いだけ）**: VBA は、終了がデータの点の数より大きいと、黙ってデータの最後までにする。開始が 0 なら 1 にする。アプリは、範囲がデータの外なら解析せずに知らせる（spec の Edge Cases）。計算の結果の違いではないので、注記の対象にはしない。
- **補足**: VBA は Ex・Ey・L を 1 点目から終了の点まで求める。アプリは結果の CSV（FR-042）のために全点で求める。範囲の点の値は同じになる。

### 許容する誤差

- **決定**: 初めは spec の SC-001 の仮の値（相対誤差 1e-9。0 に近い値は絶対誤差 1e-9 pls を併用）で比べる。実装したら、7 つのサンプルで実際の最大の差を測り、解析ごとの値を決める。
- **注意**: spec 001 は Approved なので、許容する誤差を確定して spec を書き換えるときは、先に ADR を書く（AGENTS.md）。tasks.md にこの手順を入れる。
- **測った結果**（2026-12-01、T066。V11 の 7 つのサンプルを v11-expected-values.md の入力値で解析し、正解値と比べた最大の差）:

  | 解析 | 比べた値 | 最大の相対誤差 | 最大の絶対誤差（\|期待値\| < 1） |
  |---|---|---|---|
  | サーボ応答精度 | 時間、速度（G、H、J、K 列） | 0 | 0 |
  | 真円精度 | 中心を移した位置（A、B 列） | 0 | 0 |
  | 真円精度 | 拡大した位置（Q、R 列）、開始 30° の範囲（T、U 列） | 7.4 × 10⁻¹² | 0 |
  | 直線精度 | Ex、Ey、L（C、D、E 列）、範囲の点（G〜L 列） | 0 | 0 |

  - 開始 30° の範囲の点の数は、cirsmpl1 が 271 点、cirsmpl2 が 410 点で、V11 と一致した。VBA の Mod の丸め（偶数丸め）の規則は、サンプルでは食い違わなかった。
  - 真円精度の拡大した位置の差は、sin・cos の計算の丸めの違いの程度。仮の値（相対誤差 1e-9）に対して十分に小さい。
  - 許容する誤差の確定（ADR と spec の SC-001 の変更）は T130 で行う。

---

## R2. グラフの部品

- **決定**: ScottPlot 5（`ScottPlot` 本体と `ScottPlot.WPF`。開発機で 5.1.59 を確かめた）。
  - サーボ応答精度（時間が等間隔）は `Signal`（間引きを部品が行う）。
  - X-Y の軌跡、真円精度、直線精度の軌跡は `Scatter`。直線精度の軸別（横軸が点の番号）は `Signal`。
  - 100 万点で SC-005（描き直し 1 秒以内）を満たさないときは、表示の段で点を間引く（各画素の列の最小と最大を残す）。間引いても計算と結果の CSV には全点を使う。
- **理由**: 大量の点を描ける（200 万点の PNG を約 0.3 秒。ADR-007 の確認）。本体は .NET Standard 2.0 で、画面を出さずに PNG に描けるので、画像の比較（ADR-013）にも使える。MIT。
- **比べた案**: OxyPlot（2024 年から正式版が出ていない）、LiveCharts2（大量の点に向かない）、有償の部品（費用）、WPF の標準の描画で自作（手間）。検討メモ「グラフの部品」。
- **確かめること（tasks の最初）**: 100 万点の `Scatter` を `WpfPlot` で拡大・縮小したときの速さ。

## R3. 見た目の部品

- **決定**: WPF UI 4.3.0（`FluentWindow`、`ThemesDictionary`、`NumberBox` など。.NET Framework 用の版がある）を使う。使うのは窓、テーマ、入力の部品に限り、画面の作りは標準の WPF の部品（`TabControl`、`Grid` など）で組む。
- **理由**: 今風の見た目にしたい（ADR-008、ADR-009）。.NET Framework 4.8 でビルドできることは確かめた。使う範囲を絞れば、外したくなったときも、窓とテーマの差し替えで済む。
- **比べた案**: PresentationFramework.Fluent（.NET 9 以降の WPF の機能で、.NET Framework 4.8 では使えない）、標準の WPF の見た目のまま（古い見た目になる）。
- **確かめること**: 画面に出したときの見た目と、FlaUI で部品を探せること（ソリューションを作るとき。人が exe を起動する）。

## R4. MVVM の部品

- **決定**: CommunityToolkit.Mvvm 8.4.2（`[ObservableProperty]`、`[RelayCommand]`）。ViewModel の部品は .NET Standard 2.0 で、`LangVersion` を `latest` にする。
- **理由**: .NET Standard 2.0 で使えることを確かめた（ADR-009）。Microsoft が保守している。

## R5. JSON の部品（状態のファイル、PC の設定）

- **決定**: System.Text.Json（NuGet 版。.NET Standard 2.0 と .NET Framework 4.6.2 以上に対応）。知らない項目は読み飛ばし（既定の動き）、足りない項目は既定の値で補う（型の初期値の代わりに、読んだあとで既定の値を入れる処理を置く）。
- **理由**: Microsoft が保守し、新しい .NET に移ったときにそのまま使える（constitution「技術的な制約」）。
- **比べた案**: Newtonsoft.Json（実績は十分。1 つの DLL で済む。新しい .NET では System.Text.Json が標準なので、今から選ぶ理由が薄い）。
- **注意**: .NET Framework では System.Text.Json がいくつかの部品（System.Memory など）を連れてくる。SDK 形式のプロジェクトの、バインドのリダイレクトの自動生成を有効にする。ビルドで警告が出たら Newtonsoft.Json に替える。

## R6. 状態のファイル

- **決定**:
  - 中身は ZIP（`System.IO.Compression`。.NET Framework 4.8 と .NET Standard 2.0 の標準）。作りは [contracts/state-file.md](contracts/state-file.md)。
  - 拡張子は、作業全体のファイルが **`.tpcvw`**、解析ごとのファイルが **`.tpcva`**（TPC Visual の Workspace / Analysis）。中身の作りは同じで、`manifest.json` の `kind` でも見分ける。
  - データは、[contracts/data-csv.md](contracts/data-csv.md) の「アプリが書く CSV」の形で `data/` に入れる。アプリの読み込み（FR-003）でそのまま読める。
  - 形式の版は `manifest.json` の `formatVersion`（整数）。読めるのは、アプリが知っている版以下。新しい版のファイルは、知らない項目を読み飛ばして開き、そのことを知らせる（spec の Edge Cases）。
- **理由**: ADR-011 の決定（ZIP の中に JSON と CSV）と、clarify の答え（2 つの単位。参照しない）に従う。拡張子を分けると、開くときの動き（置き換える／加える）をファイルを選ぶ前に分けられる。
- **比べた案**: 拡張子を 1 つにして中身で見分ける（開くまで動きが分からない）。

## R7. CSV の読み込み

- **決定**:
  - 文字コード: 先頭に UTF-8 の BOM があれば UTF-8、なければ Shift_JIS（コードページ 932）。.NET Standard 2.0 の部品から 932 を使うため、`System.Text.Encoding.CodePages` を入れ、起動時に `CodePagesEncodingProvider` を登録する（.NET Framework 4.8 では不要だが、新しい .NET に移ったときに要る）。
  - 区切りはカンマ。値の前後の空白は取る。数値は `CultureInfo.InvariantCulture` で読む。
  - 説明行: 先頭 5 行までで、空でも数値でもない値を含む行（TPC-Excel の `RemoveHeaderRows` と同じ判定）。
  - 値は列ごとの配列で持つ。位置（DEC）は `double[]`（±2⁵³ までの整数は誤差なく表せる）、HEX は `uint[]`、TIM は `DateTime[]`。
  - 1 行ずつ読み、行の番号を数えながら検査する。欠けた値、数値として読めない値、列の数の違いを見つけたら、ファイル全体を読み終えたあとで、見つけたものをまとめて知らせる（最大 100 件まで表示し、件数も出す）。
  - 読み込みは画面とは別のスレッドで行い、進み具合（読んだバイト数 ÷ ファイルの大きさ）を出し、取り消せる。
  - ViewModel からは `IDatasetSource`（データを作る入口のインターフェイス）を通して使う。spec 002 の取得も同じ入口から加える（原則 III。`/speckit-analyze` の C1）。
  - 項目名の対応表は [contracts/data-csv.md](contracts/data-csv.md)。大文字・小文字を区別しない。
- **理由**: spec の FR-001〜010、Edge Cases、SC-005（100 万点で 10 秒以内）。正規表現を使わずに手で区切ると、100 万行でも数秒で読める見込み。
- **比べた案**: CSV の部品（CsvHelper など）→ 説明行の判定と TPC-Excel と同じ挙動を自前で書く必要があり、部品を入れる利点が小さい。

## R8. 画面の言語

- **決定**:
  - 文字列は、.NET Standard 2.0 の部品 `TpcVisualLogging.Localization` の `Strings.resx`（英語。既定）と `Strings.ja.resx`（日本語）に置く。ViewModel と画面（XAML の `x:Static`）の両方から使う。
  - 起動時に、PC の設定の言語（なければ Windows の表示言語。`ja` で始まれば日本語、ほかは英語）を `CultureInfo.CurrentUICulture` と `DefaultThreadCurrentUICulture` に入れる。起動中は変えない（FR-047）。
  - 数値をファイルに書くときは、いつも `CultureInfo.InvariantCulture`（FR-048）。画面の日時の書き方は、画面の言語に合わせる。
  - 訳し漏れのテスト（SC-007）: 2 つの resx のキーが同じで、どの値も空でないことを単体テストで確かめる。XAML に直接書いた文字がないことは、E2E と目視で確かめる。
  - 画面の部品には、E2E のために言語によらない `AutomationProperties.AutomationId` を付ける（ADR-012、ADR-013。[contracts/ui-automation.md](contracts/ui-automation.md)）。
- **理由**: 起動し直して切り替える（clarify）ので、実行中の差し替えの仕組みが要らない。resx は Visual Studio の標準で、訳の抜けを道具でも確かめられる。
- **比べた案**: XAML のリソース辞書を言語ごとに用意（ViewModel から使いにくい）、実行中に切り替える仕組み（clarify で不要になった）。

## R9. PC に持つ設定

- **決定**: `%LOCALAPPDATA%\TPCVisualLoggingApp\` に、`settings.json`（画面の言語）を置く。名前を付けて保存する目盛（`scales.json`）は持たない（FR-037 を取り下げた。ADR-019。2026-12-03）。作りは [contracts/user-settings.md](contracts/user-settings.md)。読めないときは既定の値で始め、そのことを知らせる（壊れたファイルは `.bak` に名前を変えて残す）。
- **理由**: FR-047。インストール先に書かない（権限が要る）。

## R10. ファイルに書く数値

- **決定**: `double` は `ToString("G17", CultureInfo.InvariantCulture)` で書く。整数の値は整数として書かれる（例: `50000`）。
- **理由**: .NET Framework 4.8 の `"R"` は、まれに往復で値が変わる不具合がある。`G17` なら必ず元の値に戻る（FR-043、SC-004）。
- **結果の CSV の文字コード**: UTF-8（BOM 付き）、改行は CRLF。Excel で開いたときに文字化けしない（FR-043）。

## R11. 速さ（SC-005）と画面の応答

- **決定**:
  - 読み込みと「解析」の計算は、画面とは別のスレッドで行う（`Task.Run`、`IProgress<T>`、`CancellationToken`）。計算中は進み具合を出し、もう一度「解析」を押すと前の計算を取り消す。
  - 目盛の変更は計算し直さず、グラフの軸の範囲だけを変える（FR-013、FR-027）。真円精度の偏差スケールは、拡大した位置だけを求め直す（r と θ は解析の結果として持っておく）。
  - 速さのテスト: 100 万点の作ったデータで、読み込みと計算の時間を単体テストで測る（`[Category("Performance")]`。普段の実行にも入れるが、目標を超えたら警告として記録し、大きく超えたら失敗にする。目安の基準なので、R1 の許容する誤差と同じく、測った結果で目標を見直す）。描き直しの時間は、画面を出さずに ScottPlot で描いて測る。
- **理由**: spec の SC-005 は目安の基準（clarify）。測る仕組みだけは最初から入れる。

## R12. E2E とモック専用の exe（原則 I、ADR-005）

- **決定**:
  - spec 001 には取得（通信）の部品がない。それでも、E2E で exe を起動するときは ADR-005 の条件を満たす作りにしておく（spec 002 で取得が入ったときに、作り直さないため）。
  - ビルドの構成に `E2E` を加える。この構成の出力先は `artifacts/e2e/`（`bin/Debug`、`bin/Release` と分ける）。この構成でビルドした exe には、`[assembly: AssemblyMetadata("TpcVisualLogging.BuildFlavor", "MockOnly")]` が入る。
  - E2E のテストは、起動の前に、exe のフォルダに通信ライブラリの DLL（`Rt64eccomnt64.dll`、`Rt64eccomnt.dll`。[sdk.md](../../docs/03_reference/rtmc64/sdk.md)）と本物の取得部品のアセンブリ（spec 002 で決める名前。それまでは `*.Acquisition.*.dll` の形のもの）がないこと、exe の `AssemblyMetadata` が `MockOnly` であることを、exe を起動せずに確かめる（`System.Reflection.Metadata` で読む）。
  - `MockOnly` の exe は、画面に「モックで動いています」を常に出す。
- **理由**: constitution 原則 I のモック専用の exe の条件。AI エージェントは、この exe に限り、人の確認なしに E2E で起動してよい。通常の exe（`bin/`）を起動するのは人だけ。

## R13. 解析を足しやすくする作り（原則 III）

- **決定**: 解析ごとに、計算（`Analysis` の部品）、ViewModel（`ViewModels` の部品）、画面（`App` の部品）を置き、それらを `IAnalysisModule`（[contracts/analysis-module.md](contracts/analysis-module.md)）でまとめる。起動時に、アセンブリの中の `IAnalysisModule` の実装と、`[AnalysisView]` の属性を付けた画面を探して登録する。新しい解析は、新しいファイルを足すだけで加えられ、既存のクラスは書き換えない。
- **理由**: 原則 III「既存の解析や取得・表示の部品を書き換えずに追加できる」。

## R14. グラフの中身を部品から切り離す（ADR-013 の段 2）

- **決定**: ViewModel は、グラフの部品に依存しない「グラフのモデル」（系列の点、線の種類、軸の範囲、タイトル、注記、グラフに出す設定）を作る。`Plotting` の部品が、それを ScottPlot の `Plot` に描く。段 2 のテストは、グラフのモデルを比べる。画像の比較は、`Plotting` で画面を出さずに PNG に描いて、少数だけ行う。
- **理由**: 大部分のテストを画面の環境に左右されないものにする（ADR-013）。グラフの部品を替えても、ViewModel とテストはそのまま使える。

## R15. テストのデータの置き場所

- **決定**: TPC-Excel のサンプルと正解値（`docs/03_reference/tpcexcel/source/Tpc-Excel2024_V11/`）、セッティング PC の見本（`docs/03_reference/rtmc64/source/tpc-logging/`）は、コピーせずにその場所から読む。テストは、`AGENTS.md` のあるフォルダをさかのぼって探し、リポジトリの根とする。作ったデータ（きれいな円、軸の上の点、欠けのある CSV など）は、テストのコードで作るか、`tests/TpcVisualLogging.UnitTests/TestData/` に置く。
- **理由**: 原本の資料は書き換えない（constitution）。コピーすると、原本と食い違うおそれがある。

## R16. 正解の画像の更新の手順（ADR-013 で plan に回した点）

- **決定**: 正解の画像は `tests/TpcVisualLogging.UnitTests/Baselines/` に置く。食い違ったら、テストが実際の画像と差分の画像を `TestResults/` に書く。人が差分を見て、正しい変化だと判断したときだけ、実際の画像で正解を置き換えてコミットする（コミットメッセージに理由を書く）。AI エージェントは、人の判断なしに正解の画像を置き換えない。
- **理由**: 画像の正しさは人の目で判断するしかない。

## R17. 実機テスト（ADR-004、ADR-013 で plan に回した点）

- **決定**: spec 001 には通信がないので、実機テストは作らない。分類（`[Explicit]`、`[Category("Hardware")]`）と実行の記録の残し方は spec 002 の plan で決める。

## R18. 保存していない変更があるときにアプリを閉じたときの扱い

- **決定**: ~~spec にないので、入れない（原則 V）~~ → **入れる**（2026-12-01 Shunsuke。[ADR-014](../../docs/02_design/decisions/ADR-014_confirm-unsaved-on-exit.md)）。保存していない変更があれば、閉じる前に「保存して閉じる／保存しないで閉じる／キャンセル」を確かめる。変更は、解析ごとの変更（解析ごとのファイルか作業全体の保存で消える）と、作業全体の変更（作業全体の保存でだけ消える）に分けて数える。作業全体のファイルを開くときの確認（FR-039）も同じ画面にする。
- **前提**: spec 001 を ADR-014 に合わせて直した（FR-039a、User Story 5 の受け入れ条件 8〜10、Edge Cases）。data-model と contracts/ui-automation.md にも反映した。
- **理由**: 操作の誤り 1 回で、手をかけた状態を失わないようにする。

## R19. TPC-Excel との違いの表示（FR-044）

- **決定**:
  - その場の注記: 違いが出るグラフの下に、1 行の注記を出す（32,000 点を超えるデータ、整数でない制御周期、軸の上の点）。グラフの中ではなく、グラフの領域の下に置き、プリントスクリーンで写る位置にする。
  - 一覧: メニューの「ヘルプ」→「TPC-Excel との違い」で、違いの一覧（計算の癖 A・B、点数の上限、印刷などの入れない機能）を出す。
- **理由**: spec の Assumptions で plan に回した点。
