---

description: "spec 001（CSV を読み込んで TPC-Excel と同じ 3 つの解析を行う）の作業の一覧"
---

# Tasks: CSV を読み込んで TPC-Excel と同じ 3 つの解析を行う

**Input**: Design documents from `/specs/001-csv-analysis/`

**Prerequisites**: [plan.md](plan.md), [spec.md](spec.md), [research.md](research.md), [data-model.md](data-model.md), [contracts/](contracts/), [quickstart.md](quickstart.md)

**Tests**: 入れる。constitution「開発の進め方」が、解析の計算（原則 II、III）とデータの欠けの扱い（原則 IV）に自動テストを必須にしている。テストの段と道具は ADR-013（段 1: 単体、段 2: ViewModel、段 3: E2E）。各ストーリーでは、テストを先に書き、失敗することを確かめてから作る。

**Organization**: ユーザーストーリーごとにまとめる。

## Format: `[ID] [P?] [Story] Description`

- **[P]**: 並べて進められる（別のファイルで、終わっていないタスクに依存しない）
- **[Story]**: どのユーザーストーリーのタスクか（US1〜US7）

## Path Conventions

plan.md「Project Structure」に従う。下では次の略を使う。

| 略 | パス |
|---|---|
| `Data/` | `src/TpcVisualLogging.Data/` |
| `Analysis/` | `src/TpcVisualLogging.Analysis/` |
| `Persistence/` | `src/TpcVisualLogging.Persistence/` |
| `Localization/` | `src/TpcVisualLogging.Localization/` |
| `ViewModels/` | `src/TpcVisualLogging.ViewModels/` |
| `Plotting/` | `src/TpcVisualLogging.Plotting/` |
| `App/` | `src/TpcVisualLogging.App/` |
| `UnitTests/` | `tests/TpcVisualLogging.UnitTests/` |
| `E2ETests/` | `tests/TpcVisualLogging.E2ETests/` |

## 守ること（すべてのタスク）

- **exe の起動**: 通常の exe（`bin/`）を起動するのは人だけ（constitution 原則 I）。AI エージェントが起動してよいのは、E2E のテストがモック専用の exe（`artifacts/e2e/`）を起動する場合だけ。「人が確かめる」と書いたタスクは、人に exe の起動と確認を頼む。
- **テストの実行**: `.claude/settings.json` で ask。人の確認を得てから回す。
- **ビルド**: `scripts/build.ps1` で行う。
- **原本の資料**（`docs/03_reference/*/source/`）は書き換えない。テストはその場所から読む（research R15）。
- **文字列**: 画面に出す文字は、必ず `Localization/Strings.resx`（英語）と `Localization/Strings.ja.resx`（日本語）の両方に足す（FR-045）。XAML やコードに直接書かない。
- **AutomationId**: 画面の部品には [contracts/ui-automation.md](contracts/ui-automation.md) の名前を付ける。
- **コミット**: 日本語で 1 行、「何を、どうしたか」。

---

## Phase 1: Setup（ソリューションとプロジェクト）

**Purpose**: plan.md の構成でソリューションを作り、ビルドが通る状態にする

- [X] T001 `src/TPCVisualLoggingApp.slnx` と `src/Directory.Build.props` を作る。Directory.Build.props には `LangVersion` latest、`Nullable` enable、`TreatWarningsAsErrors` true、`Deterministic` true（plan の Technical Context）と、パッケージの場所のプロパティ `TpcRtmc64EcSdkDir`（既定は `$(MSBuildThisFileDirectory)..\docs\03_reference\rtmc64\sdk\RT64EC_V310A\`。spec 002 の構造体を比べるテストで使う。ADR-015。spec 001 では使わない）を入れる。.NET Standard 2.0 で null 許容の属性（`NotNullWhen` など）が足りなければ、`Data/` に内部の属性の定義を足す。ソリューションには下の T002〜T010 のプロジェクトと、構成 `Debug`、`Release`、`E2E`、プラットフォーム `x64` を入れる。`scripts/build.ps1` が見つけるソリューションは、リポジトリにこれ 1 つだけにする
- [X] T002 [P] `src/TpcVisualLogging.Data/TpcVisualLogging.Data.csproj` を作る（`netstandard2.0`、NuGet: `System.Text.Encoding.CodePages`）
- [X] T003 [P] `src/TpcVisualLogging.Analysis/TpcVisualLogging.Analysis.csproj` を作る（`netstandard2.0`、参照: Data だけ）
- [X] T004 [P] `src/TpcVisualLogging.Persistence/TpcVisualLogging.Persistence.csproj` を作る（`netstandard2.0`、NuGet: `System.Text.Json`、参照: Data）
- [X] T005 [P] `src/TpcVisualLogging.Localization/TpcVisualLogging.Localization.csproj` と、空の `Strings.resx`（英語。既定）、`Strings.ja.resx` を作る（`netstandard2.0`、`Strings` クラスは public で生成する）
- [X] T006 [P] `src/TpcVisualLogging.ViewModels/TpcVisualLogging.ViewModels.csproj` を作る（`netstandard2.0`、NuGet: `CommunityToolkit.Mvvm` 8.4.2、参照: Data、Analysis、Persistence、Localization）
- [X] T007 [P] `src/TpcVisualLogging.Plotting/TpcVisualLogging.Plotting.csproj` を作る（`netstandard2.0`、NuGet: `ScottPlot` 5.1.59 以降の 5.x、参照: ViewModels。WPF に依存しない）
- [X] T008 `src/TpcVisualLogging.App/TpcVisualLogging.App.csproj` を作る（`net48`、`UseWPF`、`PlatformTarget` x64、`AssemblyName` TPCVisualLoggingApp、NuGet: `WPF-UI` 4.3.0、`ScottPlot.WPF`（T007 と同じ版）、参照: すべての src のプロジェクト、`AutoGenerateBindingRedirects` true）。構成 `E2E` では、出力先を `$(MSBuildThisFileDirectory)..\..\artifacts\e2e\` にし（プロジェクトを単体でビルドしても同じ場所になるよう、`SolutionDir` は使わない）、`[assembly: AssemblyMetadata("TpcVisualLogging.BuildFlavor", "MockOnly")]` を入れる（research R12）
- [X] T009 [P] `tests/TpcVisualLogging.UnitTests/TpcVisualLogging.UnitTests.csproj` を作る（`net48`、x64、NuGet: `NUnit` 5.0.0、`NUnit3TestAdapter` 6.3.1、`Microsoft.NET.Test.Sdk` 18.12.0、参照: Data、Analysis、Persistence、Localization、ViewModels、Plotting）
- [X] T010 [P] `tests/TpcVisualLogging.E2ETests/TpcVisualLogging.E2ETests.csproj` を作る（`net48`、x64、NUnit は T009 と同じ版、`FlaUI.UIA3` 5.0.0、`System.Reflection.Metadata`。App を参照しない）
- [X] T011 [P] `.gitignore` に `artifacts/`、`TestResults/`、`bin/`、`obj/`、`.vs/` を足す（すでにあるものは足さない）
- [X] T012 `scripts/build.ps1` の `-Configuration` の `ValidateSet` に `E2E` を足し、スクリプトの説明（`.EXAMPLE`）にも E2E の例を足す（`.claude/settings.json` の権限の書き方は変わらないことを確かめる）。そのうえで、`scripts/build.ps1 -Platform x64` と `scripts/build.ps1 -Configuration E2E -Platform x64` で、警告もエラーもなくビルドできることを確かめる。System.Text.Json のバインドのリダイレクトで警告が出たら、research R5 に従って Newtonsoft.Json に替えるかを人に確かめる

**Checkpoint**: 空のソリューションがビルドでき、テストのプロジェクトが（テストなしで）動く

---

## Phase 2: Foundational（すべてのストーリーの前提）

**Purpose**: データの型、読み込みの骨組み、解析の共通の部品、画面の骨組み、テストの道具、E2E の起動前の確認

**⚠️ CRITICAL**: この段階が終わるまで、ユーザーストーリーの作業は始めない

### テストの道具

- [X] T013 [P] `UnitTests/Support/RepoPaths.cs` を作る。テストの dll の場所から上にたどって `AGENTS.md` のあるフォルダをリポジトリの根とし、`docs/03_reference/tpcexcel/source/Tpc-Excel2024_V11/sampl-data/`、`.../expected/`、`docs/03_reference/rtmc64/source/tpc-logging/` のパスを返す（research R15）
- [X] T014 [P] `UnitTests/Support/ExpectedValues.cs` を作る。V11 の正解値の CSV（`expected/*_servo.csv`、`*_circle.csv`、`*_line.csv`）を読み、列の記号（A、B、…、U）と行で値を取り出す。入力値は [v11-expected-values.md](../../docs/03_reference/tpcexcel/v11-expected-values.md) の表をテストのコードに写す（サーボは制御周期 4、cirsmpl1 は半径 50000・中心 (−210000, 400000)・スケール 50、cirsmpl2 は半径 50000・中心 (750000, 800000)・スケール 50、linsmpl1 は (0, 0)→(300000, 400000)・1〜1743、linsmpl2 は (0, 0)→(−400000, −350000)・1〜1722）
- [X] T015 [P] `UnitTests/Support/Tolerance.cs` を作る。相対誤差 1e-9（0 に近い値は絶対誤差 1e-9）で比べる関数と、比べた中での最大の差を記録する仕組み（あとで許容する誤差を決めるため。research R1）
- [X] T016 [P] `UnitTests/Support/SyntheticData.cs` を作る。きれいな円（半径、中心、点の数を指定）、まっすぐな直線、一定の速度の直線の動き、真上・真下・真左・真右に点を置いた円、点の数を指定した大きなデータ（100 万点など）を作る（SC-003、SC-005）

### データの型（data-model §1）

- [X] T017 [P] `Data/Dataset.cs`、`Data/Column.cs`、`Data/ColumnRole.cs`、`Data/ValueKind.cs`、`Data/SourceFormat.cs` を作る。data-model §1 の項目を持つ。`Column.Values` は `ValueKind` が `Decimal` なら `double[]`、`Hex` なら `uint[]`、`Time` なら `DateTime[]`。`Dataset.PointCount` は「すべての列で同じ」。`ColumnRole.Item` は `CommandPosition`、`MachinePosition`、`VirtualCommandPosition`、`AxisStatus`、`Clock`、`Unknown`。位置の項目だけが解析に使えることを判定するメソッドを持つ
- [X] T018 [P] `Data/Csv/ImportError.cs` と `Data/Csv/ImportResult.cs` を作る。`ImportError` は `LineNumber`（1 始まり。説明行も数える）、`ColumnNumber`（1 始まり、null 可）、`Kind`（`MissingValue`、`EmptyLine`、`ColumnCountMismatch`、`NotNumber`、`InvalidHex`、`InvalidTime`、`EmptyFile`、`NoDataRows`、`UnreadableEncoding`）
- [X] T019 [P] `Data/ItemNameTable.cs` を作る。[contracts/data-csv.md](contracts/data-csv.md)「項目名の対応表」の日本語・英語の名前と Item の対応を 1 か所に持ち、大文字・小文字を区別せず、前後の空白を取って引ける。逆引き（Item と言語から名前）も持つ

### 読み込みの骨組み（FR-001、FR-002、FR-008、FR-009）

- [X] T020 `UnitTests/Data/CsvImporterCoreTests.cs` を書く（先に書き、失敗することを確かめる）。対象: UTF-8 の BOM の有無による文字コードの判定（BOM なしは Shift_JIS）、CRLF と LF、` , ` の区切り、値の前後の空白、先頭 5 行までの説明行の判定（空でも数値でもない値を含む行）、最後の空の行を数えない、空のファイル・データの行がないファイル・途中の空の行・空の値・列の数の違い・数値でない値で読み込まず、すべての `ImportError` の行と列を返すこと（FR-009）、取り消し、進み具合
- [X] T021 `Data/IDatasetSource.cs`（データを作る入口のインターフェイス。`Task<ImportResult> LoadAsync(IProgress<double>, CancellationToken)` の形。spec 002 の取得も同じ入口から加えられるようにする。原則 III）と、その実装の `Data/Csv/CsvImporter.cs` を作り、T020 を通す。説明行のない 2 列と、TPC-Excel 形式（説明行あり・なしの 2 列）を `Decimal` で読む。多列の説明行の見分けは US2 で足すので、ここでは説明行を `HeaderLines` に残し、列の役割を `Unknown` にしておく。説明行のない列の役割も `Unknown` のままにし、解析に使う列の既定（1 列目と 2 列目）は data-model §2 の「解析に使う列」で決める（列の役割に X・Y という値はない）。1 行ずつ読み、正規表現を使わない（research R7）。`IProgress<double>` と `CancellationToken` を受け取る。起動時に `CodePagesEncodingProvider` を登録するための `Data/EncodingSetup.cs` も作る

### 解析の共通の部品（contracts/analysis-module.md の計算の層）

- [X] T022 [P] `Analysis/Common/IAnalysisCalculator.cs`、`Analysis/Common/AnalysisInput.cs`（選んだ列の `double[]` と点の数）、`Analysis/Common/SettingsError.cs`、`Analysis/Common/ParityNotes.cs`（32,000 点を超える、整数でない制御周期、癖 B の点がある、の 3 つ。FR-044）を作る
- [X] T023 [P] `UnitTests/Analysis/VbaMathTests.cs` を書く。VBA の `Mod`（割られる数と割る数を偶数丸めで整数にしてから剰余、符号は割られる数）を、0.5 ちょうど、負の数、360 を超える数で確かめる（research R1）
- [X] T024 `Analysis/Common/VbaMath.cs` を作り、T023 を通す

### 画面の骨組み（ViewModel）

- [X] T025 [P] `ViewModels/Charts/ChartModel.cs` などのグラフのモデルを作る（data-model §4: `Title`、`AppliedSettingsText`、`ScaleText`、`Series[]`（名前、X・Y の配列、描き方、点の大きさ、色の番号、等間隔か）、`Axes`（名前、範囲、縦横同じ縮尺か、目盛の数値を出すか）、`Notes[]`）。グラフの部品に依存しない（research R14）
- [X] T026 [P] `ViewModels/Scales/ScaleState.cs` を作る。軸の名前ごとに (Min, Max) か「自動」、真円精度の `DeviationScale`。範囲を変える API と変更の通知を持つ（マウスと数値の入力、保存は US4 で足す）
- [X] T027 `ViewModels/Hosting/IAnalysisModule.cs`、`ViewModels/Hosting/AnalysisContext.cs`、`ViewModels/Hosting/ColumnRequirement.cs` を作る（[contracts/analysis-module.md](contracts/analysis-module.md) の ViewModel の層。`SaveSettings` / `LoadSettings` は US5 で使う）
- [X] T028 `UnitTests/ViewModels/AnalysisViewModelBaseTests.cs` を書く。テストの中だけの試しの解析で、data-model §3「状態の移り変わり」（未計算 → 「解析」 → 計算済み・同じ → 入力欄を変える → 違う（印が付き、グラフは前のまま）→ 「解析」 → 同じ、元の値に戻すと同じ）、検査を通らない入力で「解析」を押すと計算せずに誤りを出すこと、計算中にもう一度「解析」を押すと前の計算を取り消すこと、`LastAnalyzedAt` が最後に計算した日時になること
- [X] T029 `ViewModels/Hosting/AnalysisViewModelBase.cs` を作り、T028 を通す。入力欄の設定と計算に使った設定（`InputSettings`、`AppliedSettings`）、「解析」のコマンド（別のスレッドで計算し、進み具合と取り消し）、入力欄が違うことの印、グラフのモデル、`ScaleState`、`ParityNotes` を持つ
- [X] T030 `UnitTests/ViewModels/AnalysisModuleDiscoveryTests.cs` を書く。テストの中だけの試しの `IAnalysisModule` を足すと、モジュールの一覧（メニュー）に出て、既存のクラスを書き換えずに開けること（原則 III）。2 つのタブを開き、一方の入力欄・計算に使った設定・目盛を変えてから別のタブに切り替えて戻っても、同じ値で表示されること（FR-014）
- [X] T031 `ViewModels/Hosting/AnalysisModuleRegistry.cs`（アセンブリの中の `IAnalysisModule` を探して登録し、`Order` で並べる）と `ViewModels/Hosting/AnalysisHostViewModel.cs`（解析のタブの一覧、選んでいるタブ、タブを開く・閉じる。タブを切り替えても ViewModel を作り直さず、設定を保つ。FR-014）を作り、T030 を通す
- [X] T032 `ViewModels/Shell/MainViewModel.cs` と `ViewModels/Shell/DatasetListViewModel.cs` を作る。データの一覧（ファイル名で示す。同じ名前があれば ` (2)` などを添える）、データを閉じる、選んだデータで解析を開く（FR-011、FR-012）

### 画面の骨組み（描画と WPF）

- [X] T033 `Plotting/ChartRenderer.cs` を作る。グラフのモデルを ScottPlot の `Plot` に描く（等間隔の系列は `Signal`、それ以外は `Scatter`、線・点・破線、縦横同じ縮尺、目盛の数値の非表示、タイトル、凡例、注記、`AppliedSettingsText` と `ScaleText` をグラフの領域の隅に）。画面を出さずに PNG に描く `RenderToPng(ChartModel, width, height)` も持つ
- [X] T034 [P] `UnitTests/Support/ImageComparer.cs` を作る。正解の画像（`UnitTests/Baselines/*.png`）と描いた画像を、許容差つきで画素で比べ、食い違ったら実際の画像と差分の画像を `TestResults/` に書く（ADR-013、research R16。正解の画像の置き換えは人が判断する）
- [X] T035 `App/Composition/AnalysisViewAttribute.cs` と `App/Composition/Bootstrapper.cs` を作る。起動時に `EncodingSetup` を呼び、`IAnalysisModule` と `[AnalysisView]` の付いた画面を探し、ViewModel の型から画面を選ぶ `DataTemplate` をコードで作る（contracts/analysis-module.md）。言語は、今は Windows の表示言語で決める（`ja` で始まれば `ja`、ほかは英語。PC の設定からの読み込みは US7 で足す）
- [X] T036 `App/MainWindow.xaml` を作る。WPF UI の `FluentWindow`。左にデータの一覧、中央に解析のタブ、右に「解析の設定」と「目盛」の帯（ADR-008、FR-012、FR-013）、メニュー（ファイル、設定、ヘルプ）。部品に contracts/ui-automation.md の AutomationId（`MainWindow`、`DatasetList`、`AnalysisTabs`、`Menu.*`）を付ける。`MockOnly` の exe のときだけ `MockOnlyBanner` を常に出す（原則 I、research R12）
- [X] T037 `App/Plotting/ChartView.xaml` を作る。`WpfPlot` にグラフのモデルを `ChartRenderer` で描き、グラフのモデルが変わったら描き直す。AutomationId は `Analysis.Chart.<名前>`

### E2E の骨組み（原則 I、ADR-005）

- [X] T038 `E2ETests/Support/MockOnlyGuard.cs` を作る。exe を起動する前に、exe のフォルダ（`artifacts/e2e/`）に `Rt64eccomnt64.dll`、`Rt64eccomnt.dll`、`*.Acquisition.*.dll` がないこと、exe の `AssemblyMetadata("TpcVisualLogging.BuildFlavor")` が `MockOnly` であること（`System.Reflection.Metadata` で exe を起動せずに読む）を確かめ、1 つでも満たさなければ起動しない（research R12）
- [X] T039 `E2ETests/Support/AppSession.cs`（`MockOnlyGuard` を通したあとで FlaUI の UIA3 で起動し、AutomationId で部品を探し、終わったら閉じる）と `E2ETests/SmokeTests.cs`（起動して `MainWindow` と `MockOnlyBanner` が出ること）を作る
- [X] T040 `UnitTests/Safety/NoCommunicationTests.cs` を書く。src のどのアセンブリも、通信ライブラリの DLL や `*.Acquisition.*` を参照しておらず、`DllImport` もないことを確かめる（FR-049、原則 I）

**Checkpoint**: 2 列の CSV を読み込めて、空の解析のタブを開ける骨組みができた。E2E がモック専用の exe だけを起動する。ここからストーリーに進める

---

## Phase 3: User Story 1 - TPC-Excel 形式の CSV を読み込み、3 つの解析を TPC-Excel と同じ結果で見る (Priority: P1) 🎯 MVP

**Goal**: 2 列の CSV を開き、X-Y の軌跡を見て、サーボ応答精度・真円精度・直線精度を TPC-Excel V11 と同じ結果で表示する

**Independent Test**: V11 の 7 つのサンプルを v11-expected-values.md の入力値で解析し、計算の途中の値が V11 の正解値と許容する誤差の中で一致する（SC-001）。作ったデータで SC-003 を満たす

### Tests for User Story 1 ⚠️

> 先に書き、失敗することを確かめてから作る

- [X] T041 [P] [US1] `UnitTests/Data/TwoColumnSampleImportTests.cs` を書く。V11 の 7 つのサンプルを読み込み、点の数（servosmpl1 1,513、servosmpl2 2,549、servosmpl3 689、cirsmpl1 1,511、cirsmpl2 1,415、linsmpl1 1,743、linsmpl2 1,722）と、linsmpl1・2 の 1 行目が説明行として取り除かれて `HeaderLines` に残ること（User Story 1 の受け入れ条件 1）
- [X] T042 [P] [US1] `UnitTests/Parity/ServoResponseParityTests.cs` を書く。servosmpl1〜3 を制御周期 4 で計算し、時間・速度 1・速度 2 を V11 の正解値の G、H、K 列（4 行目から）と比べる（SC-001。`[TestCaseSource]` でサンプルごとに回す）
- [X] T043 [P] [US1] `UnitTests/Parity/CircularityParityTests.cs` を書く。cirsmpl1・2 を計算し、中心を移した位置（A、B）、拡大した位置（Q、R）、開始 30° の範囲（T、U 列に値がある行）を V11 の正解値（3 行目から）と比べる。範囲の点の数が一致することも確かめる（research R1 の `Mod` の丸めの確認）
- [X] T044 [P] [US1] `UnitTests/Parity/LinearityParityTests.cs` を書く。linsmpl1・2 を計算し、全点の Ex、Ey、L（C、D、E 列）と、範囲の点の番号・X・Y・Ex・Ey・L（G〜L 列）を V11 の正解値と比べる
- [X] T045 [P] [US1] `UnitTests/Analysis/SyntheticAnalysisTests.cs` を書く（SC-003）。きれいな円（50,000 点）で真円のずれが 0、まっすぐな直線（50,000 点）で Ex・Ey・L が 0、一定の速度の動き（50,000 点）で速度が一定、真上・真下・真左・真右の点が正しい角度（90°、270°、180°、0°）になり、癖 B の点として `ParityNotes` に入ること、32,000 点を超えると `ParityNotes` に入ること
- [X] T046 [P] [US1] `UnitTests/Analysis/SettingsValidationTests.cs` を書く。制御周期が 0 以下、半径が 0 以下、偏差スケールが 0 以下、直線の始点と終点が同じ、範囲が 1 より小さい・点の数より大きい・開始が終了より後、のそれぞれで `Validate` が誤りを返すこと。制御周期 0.5・0.25 は通り、`ParityNotes` に「整数でない制御周期」が入ること（FR-017、FR-021）
- [X] T047 [P] [US1] `UnitTests/ViewModels/ServoResponseViewModelTests.cs` を書く。2 列のデータで開くと 1 列目と 2 列目が選ばれること、制御周期 4 で「解析」するとグラフのモデルに 2 つの系列（列ごとに表示・非表示を切り替えられる）、横軸「時間 [ms]」、縦軸「速度 [pps]」、注記「量子化誤差 250 pps」、`AppliedSettingsText` に制御周期が入ること（受け入れ条件 2、8。FR-016a、FR-019、FR-020）
- [X] T048 [P] [US1] `UnitTests/ViewModels/CircularityViewModelTests.cs` を書く。cirsmpl2 で半径 50000、中心 (750000, 800000)、偏差スケール 50 で「解析」すると、グラフのモデルに理想円、理想円 ± R/12 の破線の円、拡大したデータ、開始 30° の範囲、スタート点の系列があり、縦横同じ縮尺、範囲は中心から ±7R/6、目盛の数値を出さないこと（受け入れ条件 3。FR-026）。タイトルに解析の名前・日時・ファイル名、`AppliedSettingsText` に半径・中心・偏差スケールが入ること
- [X] T049 [P] [US1] `UnitTests/ViewModels/LinearityViewModelTests.cs` を書く。直線精度を開くと始点に最初の点、終点に最後の点、範囲に全体が入り「目安」の印があること（データを先に読んでも、解析を先に開いてからデータを選んでも。FR-029）、(0, 0)→(300000, 400000)・1〜1743 で「解析」すると、軌跡（範囲の点と理想直線）と L・Ex・Ey の 3 段（横軸は点の番号で共通、縦軸は pls）のグラフのモデルができること（受け入れ条件 4、5。FR-031）
- [X] T050 [P] [US1] `UnitTests/Plotting/ChartImageTests.cs` を書く。servosmpl1、cirsmpl2、linsmpl1 の 3 つのグラフを画面を出さずに PNG に描き、正解の画像と比べる（ADR-013。正解の画像は、人が見て正しいと判断してから `UnitTests/Baselines/` に置く）
- [X] T051 [P] [US1] `E2ETests/UserStory1Tests.cs` を書く。モック専用の exe で `linsmpl1.csv` を開き、`DatasetList` に出ること、直線精度を開いて `Analysis.Run` を押すと `Analysis.Chart.Locus` と `Analysis.Chart.L` が出ること、`Analysis.Settings.EndX` を変えると `Analysis.SettingsChangedIndicator` が出て、`Analysis.Run` で消えること（受け入れ条件 6、7）

### Implementation for User Story 1

- [X] T052 [P] [US1] `Analysis/ServoResponse/ServoResponseSettings.cs`、`ServoResponseResult.cs`、`ServoResponseCalculator.cs` を作る。research R1「サーボ応答精度」のとおり、2 点目以降の各点 i で速度 = (p[i] − p[i−1]) × 1000 ÷ 制御周期、時間 = (i − 1) × 制御周期（掛け算で求める）、量子化誤差 = 1000 ÷ 制御周期。制御周期は `double`、検査は「> 0」。整数でなければ `ParityNotes` に入れる。T042、T046 を通す
- [X] T053 [P] [US1] `Analysis/Circularity/CircularitySettings.cs`、`CircularityResult.cs`、`CircularityCalculator.cs` を作る。research R1「真円精度」の 1〜6 のとおり（θ = `Math.Atan2(y', x')`、拡大した半径 = R + (R ÷ 12 ÷ スケール) × (r − R)、開始 30° の範囲は `VbaMath.Mod` で、外に出た最初の点を含む、理想円は 0〜360 度の 1 度刻みで X = R sin・Y = R cos、破線の円は R ± R/12）。VBA の角度（x' × y' = 0 なら 0）も求め、違う点を `ParityNotes` に入れる。r と θ を結果に持ち、偏差スケールを変えたときに拡大した位置だけを求め直す関数を分けて持つ（research R11）。検査は半径「> 0」、偏差スケール「> 0」。T043、T045、T046 を通す
- [X] T054 [P] [US1] `Analysis/Linearity/LinearitySettings.cs`、`LinearityResult.cs`、`LinearityCalculator.cs` を作る。research R1「直線精度」の式を、VBA と同じ演算の順で書く。全点で Ex・Ey・L を求め、範囲の点（1 始まりの番号）を別に持つ。検査は「始点と終点が同じでない」「1 ≤ RangeStart ≤ RangeEnd ≤ 点の数」。T044、T045、T046 を通す
- [X] T055 [US1] 32,000 点を超えるデータで `ParityNotes` に「TPC-Excel では先頭 32,000 点だけが解析される」を入れる処理を `Analysis/Common/ParityNotes.cs` の生成の補助として足し、3 つの計算から使う（spec の Edge Cases、FR-044）
- [X] T056 [P] [US1] `ViewModels/Analyses/ServoResponse/ServoResponseViewModel.cs` と `ServoResponseModule.cs` を作る（`AnalysisViewModelBase` を継ぐ。列の既定は 1 列目と 2 列目、グラフのモデルは T047 のとおり、系列ごとの表示・非表示）。T047 を通す
- [X] T057 [P] [US1] `ViewModels/Analyses/Circularity/CircularityViewModel.cs` と `CircularityModule.cs` を作る（偏差スケールは目盛として扱い、変えたらすぐ拡大した位置だけを求め直す。FR-027）。T048 を通す
- [X] T058 [P] [US1] `ViewModels/Analyses/Linearity/LinearityViewModel.cs` と `LinearityModule.cs` を作る（初期値と「目安」の印、軌跡と 3 段のグラフのモデル、軸別の横軸は 3 段で共通）。T049 を通す
- [X] T059 [US1] 先に `UnitTests/ViewModels/MainViewModelImportTests.cs` を書く（偽の `IDatasetSource` で、成功、`ImportError` の一覧、取り消し、メモリ不足の例外〔`OutOfMemoryException`〕で「読み込めない」と知らせて落ちないこと、説明行が列の名前として出ること）。そのうえで `ViewModels/Shell/MainViewModel.cs` に「CSV を開く」のコマンドを足す。ViewModel は `IDatasetSource` だけを使い、`CsvImporter` の型を直接使わない（原則 III）。別のスレッドで読み込み、進み具合を出し、取り消せる。読み込めなければ `ImportError` の一覧（最大 100 件と件数）を出す（FR-009）。メモリが足りないときは、読み込めないことを知らせる（spec の Edge Cases）。読み込んだら X-Y の軌跡を、どの解析よりも先に見られるようにする（FR-010。`ViewModels/Shell/DatasetPreviewViewModel.cs` に、1 列目と 2 列目の X-Y の軌跡のグラフのモデルを作る）。データの列の名前として、説明行の内容をそのまま（訳さずに）出す（FR-002、FR-046。User Story 1 の受け入れ条件 1）
- [X] T060 [US1] TPC-Excel との違いの表示を作る。解析の画面のグラフの下に `ParityNotes` の注記を出す（`Analysis.ParityNote`）。メニューの「ヘルプ」→「TPC-Excel との違い」で一覧（計算の癖 A・B、32,000 点の上限、入れない機能）を出す `ViewModels/Shell/ParityDifferencesViewModel.cs` と `App/Views/ParityDifferencesDialog.xaml`（FR-044、research R19）
- [X] T061 [P] [US1] `App/Analyses/ServoResponseView.xaml` を作る（`[AnalysisView(typeof(ServoResponseViewModel))]`。帯の「解析の設定」に制御周期の入力欄と「解析」ボタン、入力欄が違うときの印、グラフに注記と計算に使った設定。AutomationId は contracts/ui-automation.md）
- [X] T062 [P] [US1] `App/Analyses/CircularityView.xaml` を作る（半径、中心 X・Y の入力欄、偏差スケールは帯の「目盛」に置く）
- [X] T063 [P] [US1] `App/Analyses/LinearityView.xaml` を作る（始点・終点・範囲の入力欄と「目安」の印、左に軌跡、右に L・Ex・Ey の 3 段）
- [X] T064 [P] [US1] `App/Views/DatasetPreviewView.xaml`（X-Y の軌跡と、列の名前〔説明行〕の一覧）と `App/Views/ImportErrorDialog.xaml`（`ImportErrorDialog`）を作る
- [X] T065 [US1] User Story 1 で使う文字列（メニュー、解析の名前、入力欄、ボタン、軸の名前、注記、誤りのメッセージ、TPC-Excel との違いの一覧）を `Localization/Strings.resx` と `Localization/Strings.ja.resx` の両方に足す
- [X] T066 [US1] T041〜T051 がすべて通ることを確かめる。T015 の記録から、解析ごとに V11 の正解値との最大の差を出し、`specs/001-csv-analysis/research.md` の R1「許容する誤差」に追記する
- [X] T067 [US1] 人が通常の exe を起動して、[quickstart.md](quickstart.md)「人が画面で確かめる」の 1 を確かめる（原則 I。AI エージェントは起動しない）。T050 の正解の画像も、このとき人が見て決める。→ 2026-12-01 Shunsuke が確かめた（気づいた点は [2026-12-01_spec001-mvp-review.md](../../docs/02_design/discussions/2026-12-01_spec001-mvp-review.md) の #1〜#8）。T050 の正解の画像は、まだ置いていない

**Checkpoint**: MVP。2 列の CSV で 3 つの解析が TPC-Excel と同じ結果で動く

---

## Phase 3b: MVP の確認の反映（ADR-016、ADR-017。User Story 1 の作り直し）

**Purpose**: MVP を画面で確かめた結果（[2026-12-01_spec001-mvp-review.md](../../docs/02_design/discussions/2026-12-01_spec001-mvp-review.md)）のうち、仕様の変更になったものを入れる。#1、#2、#5、#6 は直した（PR #13）。#7 は US4 で作る。

- 解析を先に選び、空のタブにデータを読み込む流れにする（ADR-016。FR-010〜012、015、029、032、039、039a）
- X-Y の軌跡は、真円精度・直線精度のタブの中で、最初に「解析」を押すまでだけ出す（ADR-016。FR-010）
- 制御周期を ms と μs のどちらでも入れられるようにする（ADR-017。FR-016a、017、021）

**Independent Test**: 起動 → 解析を選ぶ → タブで CSV を開く → 「解析」の流れで、User Story 1 の受け入れ条件 1〜11 を満たす。V11 との一致（SC-001）は変わらない

### Tests for Phase 3b ⚠️

- [X] T135 [P] [US1] `UnitTests/ViewModels/AnalysisFirstFlowTests.cs` を書く。解析を選ぶと空のタブ（データなし、`Primary` が null）ができて選ばれること、タブが 1 つもないときは最初の画面を出す状態であること、タブの中の「CSV を開く」で読み込んだデータがそのタブのものになり、タブの見出しが「解析の名前 - ファイル名」になること、読み込んだときにそのタブの解析の決まりで解析に使う列が選ばれること（FR-015）、直線精度では読み込んだときに初期値が入ること（FR-029）、データのあるタブで別の CSV を開くと確かめてから置き換え、置き換えたら入力欄は残りグラフは消えること（直線精度の初期値は入れ直す。spec の Edge Cases）、確かめで「いいえ」なら置き換えないこと、読み込めなかったときはタブのデータが前のままであること
- [X] T136 [P] [US1] `UnitTests/ViewModels/LocusPreviewTests.cs` を書く。真円精度・直線精度のタブで、データを読み込んでから最初に「解析」を押すまで X-Y の軌跡のグラフのモデルがあり、「解析」のあとはないこと、サーボ応答精度のタブでは読み込んでもないこと（FR-010。ADR-016）
- [X] T137 [P] [US1] `UnitTests/ViewModels/ControlCycleUnitTests.cs` を書く。初めの単位が ms であること、単位を μs にして 625 を入れると計算に 0.625 ms が渡り、結果が 0.625 ms で入れたときと同じになること、グラフに出す設定が「制御周期 625 μs」になること、625 μs で「整数でない制御周期」の注記が出ること、4000 μs（= 4 ms）では出ないこと、単位を変えると入力欄が違う印が付くこと（ADR-017。FR-016a、017、021）

### Implementation for Phase 3b

- [X] T138 [US1] `ViewModels/Hosting/AnalysisViewModelBase.cs` と `AnalysisContext` を、データなしで作れるように直す（`Dataset` は null 可。`LoadDataset(Dataset)` でデータを入れ、列の既定を選び直し、計算に使った設定と結果とグラフを消す。データがないときの「解析」は誤りにする）。`AnalysisViewModel<,>` の派生に、データを入れたときの処理（直線精度の初期値など）を書ける仮想メソッドを足す
- [X] T139 [US1] `ViewModels/Shell/MainViewModel.cs` を直す。`OpenAnalysis(moduleId)` は空のタブを作る。「CSV を開く」は選んでいるタブに読み込む（データがあれば `IConfirmService` で確かめる）。`DatasetListViewModel.cs` と `CloseDatasetCommand` はなくす（ADR-016）。タブが 1 つもないかどうか（最初の画面を出すか）を持つ。`Services.cs` に `IConfirmService`（はい／いいえ）を足す。T135 を通す
- [X] T140 [US1] X-Y の軌跡を、データの一覧の下から解析のタブの中へ移す。`IAnalysisModule` に「X-Y の軌跡を出すか」を足し（サーボ応答精度は出さない、真円精度・直線精度は出す）、`AnalysisViewModelBase` が、データを読み込んでから最初に「解析」を押すまで X-Y の軌跡のグラフのモデル（`Preview`）を持つ。`DatasetPreviewViewModel.cs` はこれに使う形に直す。T136 を通す
- [X] T141 [US1] `Analysis/ServoResponse` は変えずに、`ViewModels/Analyses/ServoResponse/ServoResponseViewModel.cs` に単位（`ControlCycleUnit`: ms、μs）を足す。計算には ms の値を渡し、グラフに出す設定は選んだ単位で書く。T137 を通す
- [X] T142 [US1] 画面を直す。`App/MainWindow.xaml` から左のデータの一覧と X-Y の軌跡をなくし、タブが 1 つもないときに最初の画面（`App/Views/StartPage.xaml`。3 つの解析のボタン `StartPage.Open.<Id>`）を出す。各解析の画面に「CSV を開く」（`Analysis.OpenCsv`）を置き、データがないときは案内を出す。真円精度・直線精度の画面は、`Preview` があるあいだグラフの場所に X-Y の軌跡（`Analysis.Preview`）を出す。サーボ応答精度の画面に単位の選択（`Analysis.Settings.ControlCycleUnit`）を置く。`App/Services/AppDialogs.cs` に `IConfirmService` を実装する
- [X] T143 [US1] Phase 3b で使う文字列（最初の画面、タブの中の「CSV を開く」、データがないときの案内、置き換えの確かめ、単位の名前、「制御周期 {0} μs」）を 2 つの resx に足す
- [X] T144 [US1] `E2ETests/UserStory1Tests.cs` を新しい流れに直す（起動 → `StartPage.Open.Linearity` → `Analysis.OpenCsv` で `linsmpl1.csv` → `Analysis.Preview` が出る → `Analysis.Run` → 印の出入り）。サーボ応答精度で X-Y の軌跡が出ないことと、単位の選択があることも確かめる。`AppSessionExtensions.OpenCsv` を、タブの中のボタンからも開ける形に直す
- [X] T145 [US1] すべてのテスト（単体、E2E）を通し、V11 との一致（SC-001）が変わらないことを確かめる。人が通常の exe を起動して、quickstart.md「人が画面で確かめる」の 1 を確かめ直す（原則 I）。→ 2026-12-01 Shunsuke が確かめた（同じメモの #9、#10）

**Checkpoint**: MVP を新しい流れで確かめ直した

---

## Phase 4: User Story 2 - セッティング PC の多列の CSV を読み込み、列の役割を確かめて解析する (Priority: P2)

**Goal**: 64ch 形式・2ch 形式の説明行から列の役割を見分け、利用者が確かめて直し、解析に使う列が自動で選ばれる

**Independent Test**: セッティング PC の 5 つの見本を開き、すべての列の役割が説明行どおりに見分けられ、値の型どおりに読める（SC-002）

### Tests for User Story 2 ⚠️

- [X] T068 [P] [US2] `UnitTests/Data/MultiColumnSampleImportTests.cs` を書く。`tpc_6ch_sample.csv`、`tpc_6ch_sample(en).csv`、`tpc_9ch_sample.csv`、`tpc_9ch_sample(en).csv`、`tpc_2ch_sample(en).csv` で、列ごとのタスク・軸・項目・型が説明行どおりであること（6ch は CH01・02 が仮想指令位置、CH03・04 が指令位置、CH05・06 が機械位置。9ch は並びが違い、軸ステータスが `0000020D` などの `uint`、時計が `DateTime`。2ch(en) は AX1 の指令位置と AX2 の機械位置）、点の数（1,543、1,614、1,702、1,599、1,471）（SC-002。受け入れ条件 1〜3）
- [X] T069 [P] [US2] `UnitTests/Data/HeaderParsingTests.cs` を書く。64ch 形式・2ch 形式の説明行の分解、項目名の大文字・小文字の違い、対応表にない項目名（`Unknown` と元の名前）、時計の `[...]` がない形、どれにも当たらない説明行（`X , Y`）、説明行のない 3 列以上（役割は `Unknown`、初めは 1 列目と 2 列目が選ばれる）、HEX の列の 16 進でない値・TIM の列の日時でない値で読み込まないこと（受け入れ条件 6、7。FR-005、FR-009）
- [X] T070 [P] [US2] `UnitTests/ViewModels/ColumnSelectionTests.cs` を書く。多列のデータで真円精度・直線精度を開くと X 軸と Y 軸の機械位置（軸の番号が小さい 2 つ）、サーボ応答精度は同じ軸の指令位置と機械位置（軸の番号が小さいほう）が選ばれ、変えられること。選べる列がなければ「列を選んでください」の状態になること。列の役割を直すと `RoleEditedByUser` が true になること（受け入れ条件 4〜6。FR-006、FR-015）
- [X] T071 [P] [US2] `UnitTests/Parity/MultiColumnEquivalenceTests.cs` を書く。多列の CSV から選んだ 2 列で解析した結果と、同じ値を 2 列の CSV にして解析した結果が同じになること（受け入れ条件 8）

### Implementation for User Story 2

- [X] T072 [US2] `Data/Csv/HeaderParser.cs` を作る。[contracts/data-csv.md](contracts/data-csv.md)「説明行の形と、列の見分け方」のとおり、64ch 形式（`CHnn:` 項目 `(` 型 `)` 空白 `[TASKn;AXm]`）と 2ch 形式（項目 `[TASKn_AXm]`）を分解し、`ItemNameTable` で項目を当てる。T069 を通す
- [X] T073 [US2] `Data/Csv/CsvImporter.cs` に、説明行から `SourceFormat`（`Ch64`、`Ch2`、`TwoColumn`、`NoHeaderMultiColumn`）を決め、列ごとに `ValueKind` に従って読む処理を足す（HEX は 8 桁までの 16 進、TIM は `yyyy/MM/dd HH:mm:ss`）。T068、T069 を通す
- [X] T074 [US2] `ViewModels/Hosting/ColumnRequirement.cs` と各モジュール（`ServoResponseModule.cs`、`CircularityModule.cs`、`LinearityModule.cs`）に、data-model §2「解析に使う列」の自動で選ぶ規則を書く。T070、T071 を通す
- [X] T075 [US2] `ViewModels/Shell/ColumnRolesViewModel.cs` を作る。データの列の一覧（説明行の文字はそのまま。FR-046）、役割の表示と直す操作（項目、タスク、軸）、`Unknown` の列の役割を選ぶ操作（FR-006）
- [X] T076 [P] [US2] `App/Views/ColumnRolesView.xaml` を作る（解析のタブのデータの列の一覧と役割の編集。ADR-016）。解析の画面の帯に、解析に使う列を選ぶ部品（`Analysis.Columns.<名前>`）を足す
- [X] T077 [US2] User Story 2 で使う文字列（列の役割の名前、項目の名前、型の名前、「不明な項目」、「列を選んでください」）を 2 つの resx に足す
- [X] T078 [US2] 人が通常の exe を起動して、quickstart.md「人が画面で確かめる」の 2 を確かめる。→ 2026-12-01 Shunsuke が確かめた（気づいた点は [2026-12-01_spec001-mvp-review.md](../../docs/02_design/discussions/2026-12-01_spec001-mvp-review.md) の #11〜#15。#11〜#14 を直したあと、列の役割の画面を確かめ直した）

**Checkpoint**: 2 列と多列のどちらの CSV でも解析できる

---

## Phase 5: User Story 3 - パラメータを変える前と後のデータを、同じ目盛で比べる (Priority: P2)

**Goal**: 同じ解析を 2 つのデータで「並べる」「重ねる」で比べ、目盛はいつも共通、見出しにファイル名

**Independent Test**: 並べる・重ねるのどちらでも、目盛を変えると両方に同じ目盛が反映され、見出しにファイル名が出る

### Tests for User Story 3 ⚠️

- [X] T079 [P] [US3] `UnitTests/ViewModels/ComparisonTests.cs` を書く。「比べるデータを開く」で相手の CSV を開くと（ADR-016）`ComparisonState` ができ、主と相手が同じ `ScaleState` を共有し、一方の目盛を変えると両方のグラフのモデルの軸の範囲が変わること（FR-033）、目盛をそろえない設定がないこと、帯の解析の設定が左右別にあり目盛は 1 つ（FR-034）、見出し・凡例にそれぞれのファイル名（FR-034）、比べるのをやめると主の解析に戻ること（受け入れ条件 1〜4、7）。2 つのデータの点の数が違っても、目盛の「自動」が両方を含む範囲になること（spec の Edge Cases）
- [X] T080 [P] [US3] `UnitTests/ViewModels/OverlayTests.cs` を書く。サーボ応答精度・直線精度で「重ねる」とグラフのモデルに 2 つのデータの系列が見分けのつく描き方と凡例（ファイル名）で入ること。真円精度で、計算に使った半径が同じなら重ねられ、理想円と破線の円は 1 組だけ、ずれ・開始 30° の範囲・スタート点はデータごとに見分けられること。半径が違えば `CanOverlay` が false で理由と 2 つの半径を返し、重ねている途中で一方の半径を変えて「解析」すると `SideBySide` に切り替わって知らせること（受け入れ条件 5、6。FR-032）
- [X] T081 [P] [US3] `E2ETests/UserStory3Tests.cs` を書く。真円精度を選び、`Analysis.OpenCsv` で 1 つ目、`Compare.OpenCsv` で 2 つ目の CSV を開き、`Compare.Mode.SideBySide` で 2 つのグラフが並ぶこと、解析を選ぶ・CSV を開く・比べるデータを開く・「並べる」を選ぶの 4 回以内の操作で並べて比べられること（SC-006）、半径を違えると `Compare.Mode.Overlay` が使えず `Compare.OverlayUnavailableReason` が出ること

### Implementation for User Story 3

- [X] T082 [US3] `ViewModels/Hosting/ComparisonState.cs` を作り、`AnalysisHostViewModel.cs` に「比べる」「やめる」「並べる／重ねる」を足す。「並べる」は同じモジュールの ViewModel を 2 つ作って `ScaleState` を共有させる（ADR-008。解析ごとに作らない）。`AnalysisViewModelBase.cs` に、相手の `AnalysisTarget` と `CanOverlay(primary, secondary, out reason)` の既定の実装（true）を足す。T079 を通す
- [X] T083 [P] [US3] `ServoResponseViewModel.cs` と `LinearityViewModel.cs` に「重ねる」のグラフのモデル（2 つのデータの系列）を足す
- [X] T084 [P] [US3] `CircularityViewModel.cs` に「重ねる」のグラフのモデルと、`CanOverlay`（計算に使った半径が同じかどうか。中心は違ってよい）を足す。半径が違うようになったら `SideBySide` に切り替えて知らせる。T080 を通す
- [X] T085 [US3] `App/Views/AnalysisHostView.xaml` を作る（解析を 1 つ広く出す、並べるときは左右に 2 つ、見出しにファイル名、帯は解析の設定を左右に並べて目盛は 1 つ）。`Compare.*` の AutomationId を付ける。比べる相手を選ぶ画面（同じ解析で、ほかのデータの一覧）を `App/Views/ComparePickerDialog.xaml` に作る（→ ADR-016 で、比べる相手はタブの中で CSV をもう 1 つ開いて選ぶ形になったので、作らなかった。解析の画面は、比べるときに組み立て直せるよう、グラフ・解析の設定・目盛の 3 つの部品に分けた。contracts/analysis-module.md「画面の層」）
- [X] T086 [US3] User Story 3 で使う文字列（比べる、やめる、並べる、重ねる、重ねられない理由）を 2 つの resx に足す
- [X] T087 [US3] 人が通常の exe を起動して、quickstart.md「人が画面で確かめる」の 3 を確かめる。→ 2026-12-01 Shunsuke が確かめた（気づいた点は [2026-12-01_spec001-mvp-review.md](../../docs/02_design/discussions/2026-12-01_spec001-mvp-review.md) の #16、#17。ADR-018 で、比べる相手をほかのタブから選ぶ形と、横軸の起点を合わせる機能に変えた。作り直しは Phase 5b）

**Checkpoint**: 変える前と後を同じ目盛で比べられる

---

## Phase 5b: User Story 3 の作り直し（ADR-018。比べる相手はほかのタブ、横軸の起点を合わせる）

**Goal**: 比べる相手を同じ解析のほかのタブから選ぶ形にし、帯は「左／右」の切り替えにする。横軸のずらし量と、直線精度の「範囲の中の番号」で起点を合わせられるようにする（[ADR-018](../../docs/02_design/decisions/ADR-018_compare-across-tabs.md)、FR-032〜034b、User Story 3 の受け入れ条件 1〜10、SC-006）

**Independent Test**: 同じ解析の 2 つのタブを開いた状態から、相手のタブを選ぶ 1 回の操作で重ねて比べられ、ずらし量で動き始めを合わせられ、相手のタブを閉じると比べるのをやめて知らせる

**残すもの**: PR #16 で作った、重ねたグラフの作り方、目盛の共有、並べるときの自動の範囲のそろえ方（ChartHarmonizer）、画面の部品の分け方（グラフ・解析の設定・目盛）、真円精度の半径の判定

### Tests for Phase 5b ⚠️

- [X] T146 [P] [US3] `UnitTests/ViewModels/ComparisonTests.cs` を作り直す。相手の候補（同じ解析で、データがあり、どの組にも入っていないほかのタブ。候補がなければ知らせる）、相手を選ぶと比べ始め、重ねられるなら `Overlay`・できなければ `SideBySide` で始まること、見出しに相手のファイル名（「⇔」）、相手のタブが比べている間は主の目盛を使い、やめると比べる前の目盛に戻ること、帯の「右」の解析の設定が相手のタブの ViewModel そのものであること、1 つのタブは 1 つの組にだけ入れること、相手のタブを閉じる・データを置き換えると比べるのをやめて知らせること、主のタブを閉じるとやめること（受け入れ条件 1〜3、7、10。FR-032〜034）
- [X] T147 [P] [US3] `UnitTests/ViewModels/AxisAlignmentTests.cs` を書く。横軸のずらし量で、並べる・重ねるのどちらでも、そのデータの系列の横の値だけがずれ、計算の結果（Result）は変わらないこと、グラフに出す設定にずらし量が出ること（サーボ応答精度は ms、直線精度は点の数）、直線精度の横軸を `RangeIndex` にすると範囲の始まりが 1 になり、比べるときは両方に効くこと（受け入れ条件 8、9。FR-034a、FR-034b）
- [X] T148 [P] [US3] `E2ETests/UserStory3Tests.cs` を作り直す。真円精度のタブを 2 つ開いてそれぞれに CSV を読み込み、`Compare.Partner` で相手を選ぶ 1 回の操作で比べ始めること（SC-006）、`Compare.Side.Right` で相手の解析の設定を出して半径を違えると `Compare.Mode.Overlay` が使えず `Compare.OverlayUnavailableReason` が出ること、相手のタブを閉じると比べるのをやめること。サーボ応答精度で `Compare.Offset.Right` を入れられること

### Implementation for Phase 5b

- [X] T149 [US3] `ViewModels/Hosting/ComparisonState.cs`、`AnalysisHostViewModel.cs`（`AnalysisTabViewModel`）を作り直す。相手はほかのタブの ViewModel（作らない）。相手の目盛を一時的に主の目盛にし、やめたら戻す。相手の候補、1 つの組にだけ入れる決まり、タブを閉じる・データを置き換えたときにやめて知らせる処理、見出しの「⇔」、比べ方の初め。`MainViewModel.cs` の「比べるデータを開く」（`OpenCompareCsvCommand`、`OpenCompareCsvAsync`）を消す。T146 を通す
- [X] T150 [US3] 横軸のずらし量を足す。`ComparisonState` がデータごとのずらし量を持ち、`AnalysisViewModelBase` に表示だけのずらし量（`DisplayXOffset`）を渡す。`ServoResponseViewModel.cs`（ms）と `LinearityViewModel.cs`（L・Ex・Ey の点の数）のグラフのモデル（並べる・重ねる）と、グラフに出す設定の文に反映する。T147 を通す
- [X] T151 [US3] `ScaleState` に直線精度の横軸の選び方（`IndexAxis`）を足し、`LinearityViewModel.cs` のグラフのモデル（並べる・重ねる）と `App/Analyses/LinearityScaleView.xaml`（新しく作る。`Scale.IndexAxis`）に反映する。T147 を通す
- [X] T152 [US3] `App/Views/AnalysisHostView.xaml` を作り直す。帯の「比べる」に相手の選択（`Compare.Partner`、候補がなければ `Compare.NoPartner`）、比べ方、ずらし量（`Compare.Offset.Left` / `.Right`）、やめる。データと解析の設定は「左／右」の切り替え（`Compare.Side.Left` / `.Right`）で 1 つ分だけ出す。`Compare.OpenCsv` をなくす。T148 を通す
- [X] T153 [US3] Phase 5b で使う文字列（比べる相手、候補がないときの案内、左／右、ずらし量、範囲の中の番号、相手のタブを閉じた知らせ）を 2 つの resx に足し、使わなくなった文字列（比べるデータを開く、など）を消す
- [X] T154 [US3] 人が通常の exe を起動して、quickstart.md「人が画面で確かめる」の 3 を確かめ直す。→ 2026-12-02 Shunsuke が確かめた（気づいた点は [2026-12-01_spec001-mvp-review.md](../../docs/02_design/discussions/2026-12-01_spec001-mvp-review.md) の #18〜#22。#18〜#20、#22 を直し、#21 は spec 003）

**Checkpoint**: トライを繰り返したタブの中から 2 つを選んで、起点を合わせて重ねられる

---

## Phase 6: User Story 4 - 目盛をマウスで変える (Priority: P3)（初めの作り。ADR-019 で作り直し: Phase 6b）

**Goal**: 目盛をマウスと数値で変え、名前を付けて保存し、起動し直しても呼び出せる

**Independent Test**: 目盛をマウスと数値で変えられ、保存した目盛を起動し直したあとでも呼び出せる

### Tests for User Story 4 ⚠️

- [X] T088 [P] [US4] `UnitTests/ViewModels/ScaleEditingTests.cs` を書く。帯の数値の入力で軸の範囲が変わり、計算し直さないこと（受け入れ条件 2）、偏差スケールが 1・2・5 の刻み（…10、20、50、100…）で上下し、拡大した位置だけが求め直されること（受け入れ条件 3）、「自動に戻す」で自動の目盛になること、直線精度の軸別は横軸が 3 段で共通・縦軸はグラフごとであること（受け入れ条件 6）、`ScaleText` に今の目盛の値が入ること（FR-038）
- [X] T089 [P] [US4] `UnitTests/Persistence/SavedScaleStoreTests.cs` を書く。[contracts/user-settings.md](contracts/user-settings.md) の `scales.json` で、保存・呼び出し、同じ解析の種類で同じ名前のときに上書きを確かめること、知らない項目を読み飛ばすこと、壊れたファイルを `.bak` に名前を変えて既定で始めること（保存先のフォルダはテストで差し替える）

### Implementation for User Story 4

- [X] T090 [US4] `ViewModels/Scales/ScaleState.cs` に、数値の入力、自動に戻す、偏差スケールの 1・2・5 の刻み、`ScaleText` の作成を足す。T088 を通す
- [X] T091 [US4] `Persistence/UserSettings/SavedScaleStore.cs` を作る（`%LOCALAPPDATA%\TPCVisualLoggingApp\scales.json`。フォルダは差し替えられるようにする）。T089 を通す
- [X] T092 [US4] `ViewModels/Scales/SavedScalesViewModel.cs` を作る（名前を付けて保存、同じ種類の解析で呼び出す。FR-037）
- [X] T093 [US4] `App/Plotting/ChartView.xaml` に、マウスのホイールで拡大・縮小、ダブルクリックで自動の目盛に戻す操作を足し、変わった範囲を `ScaleState` に書き戻す（比べるときは共有の `ScaleState` を通して両方に反映。FR-035）。真円精度では、偏差スケールをマウスで 1・2・5 の刻みで変える操作（例: Ctrl + ホイール）を足す
- [X] T094 [US4] `App/Views/ScaleBandView.xaml` を作る（帯の「目盛」: 軸ごとの最小・最大の入力、自動に戻す、偏差スケール、目盛の保存・呼び出し。AutomationId は `Scale.*`）
- [X] T095 [US4] User Story 4 で使う文字列を 2 つの resx に足す
- [X] T096 [US4] 人が通常の exe を起動して、quickstart.md「人が画面で確かめる」の 4 を確かめる（マウスの操作は人が確かめる）。→ 2026-12-03 Shunsuke が確かめた（気づいた点は [2026-12-01_spec001-mvp-review.md](../../docs/02_design/discussions/2026-12-01_spec001-mvp-review.md) の #23〜#29。ADR-019 で、目盛の数値の入力と保存した目盛をなくし、偏差スケールの扱いを変えた。作り直しは Phase 6b）

**Checkpoint**: 目盛を自由に変え、同じ見方を繰り返せる

---

## Phase 6b: User Story 4 の作り直し（ADR-019。目盛はマウスで動かし、偏差スケールは解析の設定の並びに）

**Goal**: 目盛の数値の入力欄と保存した目盛をなくし、ドラッグでの移動と軸ごとの拡大・縮小を足す。偏差スケールを解析の設定の並びに移し、初期値（半径 ÷ 1000）と「データに合わせる」を足す。帯の並びを データ → 解析の設定 → 「解析」 → 表示 → 比べる → 目盛 にする（[ADR-019](../../docs/02_design/decisions/ADR-019_scale-by-mouse-and-deviation-scale.md)、FR-022、FR-027、FR-034a、FR-035〜FR-037、User Story 4）

**Independent Test**: マウスだけで目盛を変えて初めの表示範囲に戻せ、真円精度で半径を入れると偏差スケールに半径 ÷ 1000 が入り、「データに合わせる」で全点が破線の内側に入る

**残すもの**: PR #18 の ChartView のマウス操作（ホイール、ダブルクリック、Ctrl + ホイール）、ScaleState の書き戻しと 1・2・5 の刻み、今の目盛の表示

### Tests for Phase 6b ⚠️

- [X] T155 [P] [US4] `UnitTests/ViewModels/ScaleEditingTests.cs` を作り直す。数値の入力と保存した目盛のテストを消し、「表示範囲を元に戻す」ですべての軸が初めの表示範囲に戻ること、横だけ・縦だけの書き戻し（片方の軸の名前だけを書き戻すと、もう片方は変わらない）、直線精度の横軸が 3 つで共通・縦軸がグラフごとであること（FR-036）、今の目盛の値（FR-038）を確かめる
- [X] T156 [P] [US4] `UnitTests/ViewModels/DeviationScaleTests.cs` を書く。半径を入れると偏差スケールに半径 ÷ 1000 が入ること（30000 → 30）、利用者が入れたあとは半径を変えても上書きしないこと、半径が空なら空、「データに合わせる」がずれの最大値を 1・2・5 の刻みで切り上げた値になること（まだ「解析」していなければ使えない）、比べるときは 2 つのデータの両方が収まる値になること、偏差スケールを変えても計算し直さないこと（FR-022、FR-027）
- [X] T157 [P] [US4] `UnitTests/ViewModels/AxisAlignmentTests.cs` に、ずらし量のホイールが 10 刻み、Shift + ホイールが 1 刻み、▲▼ が 1 刻みであることを足す（FR-034a）
- [X] T158 [P] [US4] `E2ETests/UserStory4Tests.cs` を作り直す。保存した目盛のテストを消し、グラフの上のホイール・左ドラッグ・ダブルクリックで目盛が変わって戻ること、`Scale.Reset` で戻ること、真円精度で `Analysis.Settings.Radius` を入れると `Analysis.Settings.DeviationScale` に半径 ÷ 1000 が入り、`Analysis.Settings.FitDeviationScale` で値が変わること

### Implementation for Phase 6b

- [X] T159 [US4] 保存した目盛を消す（`Persistence/UserSettings/SavedScaleStore.cs` とその DTO は、状態のファイル（US5）で目盛の形を使うなら `ScaleDocument` だけを残す。`ViewModels/Scales/ScaleEditorViewModel.cs` の `ScaleAxisEditor`・`SavedScalesViewModel`、`AnalysisContext.SavedScales`、`MainViewModel` の `savedScales`、`App/Views/ScaleBandView.xaml` の数値の欄と保存、それらのテストと文字列）。T155 を通す
- [X] T160 [US4] `App/Plotting/ChartView.xaml.cs` に、左ドラッグでの移動と、軸の目盛の数字の上のホイールでその軸だけの拡大・縮小を足す（真円精度はいつも縦横の両方）。書き戻しは `ScaleState.SetRanges`。T158 を通す
- [X] T161 [US4] `CircularityViewModel.cs` で、偏差スケールの初期値（半径 ÷ 1000。利用者が入れていなければ）と「データに合わせる」（`FitDeviationScaleCommand`。比べるときは相手の結果も見る）を作る。`App/Analyses/CircularitySettingsView.xaml` に偏差スケールの入力欄と「データに合わせる」を移し、`CircularityScaleView.xaml` から消す。T156 を通す
- [X] T162 [US4] 解析の画面の部品に「表示」（`AnalysisViewPart.Display`）を足し、`AnalysisHostView.xaml` の「解析」ボタンのすぐ下に置く。サーボ応答精度の第 1 列・第 2 列と、直線精度の L・Ex・Ey の横軸の選び方を「表示」に移す（AutomationId は `Display.*`）。帯の「目盛」は「表示範囲を元に戻す」（ツールチップ「グラフをダブルクリックしても戻せます」）だけにする
- [X] T163 [US4] 比べるときの横軸のずらし量のホイールを 10 刻み、Shift + ホイールを 1 刻みにし、入力欄と ▲▼ に刻みのツールチップを付ける（`AnalysisHostView.xaml.cs`、ADR-019）。T157 を通す
- [X] T164 [US4] Phase 6b で使う文字列を 2 つの resx に足し、使わなくなった文字列（保存した目盛、目盛の最小・最大など）を消す
- [X] T165 [US4] 人が通常の exe を起動して、quickstart.md「人が画面で確かめる」の 4 を確かめ直す（2026-12-03 Shunsuke が確かめた。気づいた点は [2026-12-01_spec001-mvp-review.md](../../docs/02_design/discussions/2026-12-01_spec001-mvp-review.md) の #30〜#32。#30 は T166 で直した。#31 は ADR-020 で Phase 6c、#32 は spec 003（backlog B-010）。T166 の直しも 2026-12-03 Shunsuke が確かめた）
- [X] T166 [US4] MVP の確認 #30: 解析にない部品（真円精度の「表示」、どの解析にもない目盛の部品）の場所に ViewModel の型の名前が出ていたのを直す（`App/Composition/AnalysisPartSelector.cs` で、部品がないときは何も出さない形を返す）。`E2ETests/UserStory4Tests.cs` に、3 つの解析で帯に型の名前が出ないことを確かめるテストを足す（直す前に失敗することを確かめた）

**Checkpoint**: マウスだけで目盛を変え、偏差スケールを要求精度から決められる

---

## Phase 6c: 1 つのグラフを広く出す（ADR-020、FR-031a）

**Goal**: 複数のグラフを出す解析（直線精度）で、各グラフの隅のボタンで 1 つだけをグラフの場所いっぱいに出し、もう一度押すとすべてのグラフに戻せる（[ADR-020](../../docs/02_design/decisions/ADR-020_maximize-chart-and-band-layout.md)、FR-031、FR-031a、User Story 4 の受け入れ条件 7）

**Independent Test**: 直線精度で Ex の「最大化」を押すと Ex だけが広く出て、もう一度押すと境界の位置も含めて前の並びに戻る。並べているときは左右の Ex が一緒に大きくなる

### Tests for Phase 6c ⚠️

- [X] T167 [P] [US4] `UnitTests/ViewModels/ChartMaximizeTests.cs` を書く。大きくしているグラフの名前（`ILayoutMemory.MaximizedChart`。初めは null）を、同じ名前で切り替えると null に戻り、別の名前で切り替えるとそのグラフに移ること、目盛と計算の結果は変わらないこと、並べるときは左右の解析で同じグラフになること（どちらで切り替えても）、重ねるときは重ねたグラフの側で持つこと、比べるのをやめると相手のタブは比べる前の状態に戻ること（並べるときの 2 つのテストが、実装の前に失敗することを確かめた）
- [X] T168 [P] [US4] `E2ETests/UserStory4Tests.cs` に足す。直線精度で「解析」のあと `Analysis.Chart.Ex.Maximize` を押すと、`Analysis.Chart.Ex` がグラフの場所いっぱいになり、ほかのグラフが見えなくなること、もう一度押すと 4 つのグラフが前と同じ位置と大きさに戻ること（境界を動かしてから試す）。サーボ応答精度と真円精度のグラフには `.Maximize` がないこと（`Linearity_MaximizeOneChart_AndRestoreLayout`、`SingleChartAnalyses_HaveNoMaximize`）

### Implementation for Phase 6c

- [X] T169 [US4] `ViewModels/Hosting/ILayoutMemory.cs` に `MaximizedChart` と切り替えの処理を足し、`AnalysisViewModelBase` と `OverlayChartsViewModel` で持つ。並べるときは `ComparisonState` が左右で同じにし、やめたら相手を比べる前の状態に戻す。T167 を通す
- [X] T170 [US4] グラフの場所で 1 つだけを広く出す部品を作る（`App/Views/ChartMaximize.cs`。大きくするグラフを Grid のすべての行・列にまたがらせ、ほかの部品を隠す。行・列の大きさは変えない。`SplitLayout` と同じく Grid に付ける形で、解析の名前で分岐しない。原則 III）。`App/Plotting/ChartView.xaml` の右上の隅に「最大化／元に戻す」の切り替えボタン（`Analysis.Chart.<グラフの名前>.Maximize`。ツールチップ付き）を足し、複数のグラフを出す場所でだけ出す。`App/Analyses/LinearityChartsView.xaml` で使う。元に戻したら境界は `SplitLayout` の覚えた位置に戻す。T168 を通す（ボタンは `App/Plotting/ChartMaximizeButton.cs`。マウスでも UI Automation の切り替えでも、押したら大きくするか元に戻すよう頼み、状態は大きくしているかに結び付けて出す）
- [X] T171 [US4] Phase 6c で使う文字列（ボタンのツールチップ。`Chart_MaximizeTip`、`Chart_RestoreAllTip`）を 2 つの resx に足す
- [X] T172 [US4] 人が通常の exe を起動して、quickstart.md「人が画面で確かめる」の 4 のうち、1 つのグラフを広く出す操作を確かめる（気づいた点は [2026-12-01_spec001-mvp-review.md](../../docs/02_design/discussions/2026-12-01_spec001-mvp-review.md) の #33、#34。T173、T174 で直す。直したあとも 2026-12-03 Shunsuke が確かめた）
- [X] T173 [US4] MVP の確認 #33: 「最大化／元に戻す」の絵が、大きくする前と後で見分けにくかったのを直す（`App/Plotting/ChartView.xaml`）。大きくする前は「□ から外へ出る矢印」、大きくしているときは「重なった 2 つの □」にし、大きくしているときは強調の色の地に白い絵にする。ボタンを 24×24、絵を 14 にする。E2E は切り替えの状態（On／Off）で確かめているので変えない
- [X] T174 [US4] MVP の確認 #34: 「最大化」の絵の矢印が小さすぎて見えにくかったのを直す（`App/Plotting/ChartView.xaml`）。記号のフォントの絵をやめ、太い線（2）で描いた絵にする。大きくする前は四隅へ向かう外向きの矢印 2 本、大きくしているときは中心へ向かう内向きの矢印 2 本。ボタンは 24×24 のまま

**Checkpoint**: 直線精度で、見たいグラフだけを 1 回の操作で広く出し、1 回で戻せる

---

## Phase 7: User Story 5 - データと解析の状態を保存して、開き直す (Priority: P3)

**Goal**: 作業全体（`.tpcvw`）と解析ごと（`.tpcva`）の 2 つの単位で保存・読み込みし、保存していない変更は閉じる前に確かめる

**Independent Test**: 保存して起動し直して開くと、データ、列の役割、解析の設定、目盛、比べる組み合わせが同じになる（SC-004）

### Tests for User Story 5 ⚠️

- [X] T097 [P] [US5] `UnitTests/Data/DataCsvWriterTests.cs` を書く。[contracts/data-csv.md](contracts/data-csv.md)「アプリが書くデータの CSV」の形で書いた CSV を `CsvImporter` で読むと、すべての値（`Decimal` は `G17` で往復、`Hex`、`Time`）が同じになること。説明行が日本語でも英語でも読め、日本語の項目名が化けずに列の役割が見分けられること（UTF-8 の BOM で UTF-8 と判定されること。状態のファイルの ZIP から取り出したファイルをそのまま読む場合も含む。FR-041）
- [X] T098 [P] [US5] `UnitTests/Persistence/StateFileTests.cs` を書く（[contracts/state-file.md](contracts/state-file.md)）。比べる組は、主のタブと相手のタブ、比べ方、横軸のずらし量で持つ（ADR-018。比べている主のタブの解析ごとのファイルには、相手の解析とデータも入る）。作業全体（3 つのデータ、真円精度と直線精度のタブ、直線精度で比べている）と解析ごと（比べている直線精度）を保存して読むと、データのすべての値、列の役割（直した印も）、入力欄の設定と計算に使った設定、目盛、比べる組み合わせが同じになること（SC-004、受け入れ条件 1、2）。`formatVersion` を 2 にして知らない項目を足したファイルを開け、新しい版の知らせが出ること、必須でない項目を消したファイルを既定の値で開けること、ZIP でない・`manifest.json` がない・`files` にあるファイルがない・データの CSV が読めない、のそれぞれで開かずに理由を返すこと、`kind` と拡張子が違えば `kind` に従って知らせること、ZIP の中の CSV を取り出して `CsvImporter` で読めること（受け入れ条件 5〜7）
- [X] T099 [P] [US5] `UnitTests/ViewModels/WorkspaceSaveLoadTests.cs` を書く。作業全体のファイルを開くと今の作業が置き換わり、解析ごとのファイルを開くと加わること（Id が重なれば振り直す。受け入れ条件 3）、作業全体の中の 1 つの解析を解析ごとのファイルに保存できること（受け入れ条件 4）、英語の画面で保存したファイルを日本語の画面で開けること（逆も。User Story 7 の受け入れ条件 4）
- [X] T100 [P] [US5] `UnitTests/ViewModels/UnsavedChangesTests.cs` を書く（FR-039a、ADR-014）。解析の中の変更（入力欄、計算に使った設定、目盛、比べる組み合わせ、解析に使う列）で `AnalysisInstance.IsDirty` が true になり、その解析を `.tpcva` に保存するか作業全体を保存すると false になること。作業全体の変更（タブを開く・閉じる、タブに CSV を読み込む・置き換える、列の役割を直す。ADR-016）で `IsWorkspaceDirty` が true になり、作業全体の保存でだけ false になること。入力欄を元の値に戻すと変更なしになること。閉じる・作業全体のファイルを開く操作で、`HasUnsavedChanges` が false なら確かめず、true なら確認を求め、「保存して閉じる」（名前がなければ保存先を選ぶ。取り消し・失敗なら閉じない）、「保存しないで閉じる」、「キャンセル」のとおりに動くこと、確認に保存していない解析の名前とデータのファイル名が並ぶこと（受け入れ条件 8〜10）
- [X] T101 [P] [US5] `E2ETests/UserStory5Tests.cs` を書く。CSV を開いて解析の設定を変えたまま主の窓を閉じると `UnsavedChangesDialog` が出て、`UnsavedChangesDialog.Cancel` で閉じないこと

### Implementation for User Story 5

- [X] T102 [US5] `Data/Csv/DataCsvWriter.cs` を作る（64ch 形式の説明行を列の役割から作る、`G17`、HEX は 8 桁の大文字、TIM は `yyyy/MM/dd HH:mm:ss`、区切り ` , `、CRLF、UTF-8（**BOM 付き**。読み込みの規則で UTF-8 と判定されるため。contracts/data-csv.md））。T097 を通す
- [X] T103 [US5] `Persistence/StateFile/Manifest.cs`、`SessionDocument.cs`（データ、解析、比べる組み合わせ、目盛の DTO。解析の設定は `JsonElement`）、`StateFileWriter.cs`、`StateFileReader.cs` を作る。ZIP は `System.IO.Compression`、JSON は System.Text.Json、数値は `G17`。版の扱い（知らない項目を読み飛ばす、足りない項目を既定で補う、新しい版の知らせ）と壊れたファイルの検査は contracts/state-file.md のとおり。T098 を通す
- [X] T104 [US5] 各モジュール（`ServoResponseModule.cs`、`CircularityModule.cs`、`LinearityModule.cs`）に `SaveSettings` / `LoadSettings`（入力欄の設定、計算に使った設定、目盛）を書く
- [X] T105 [US5] `ViewModels/Shell/WorkspaceMapper.cs` を作る（Workspace ↔ `SessionDocument`。作業全体はすべて、解析ごとは 1 つの解析とそのデータ。結果は保存せず、開いたら計算に使った設定で計算し直す。data-model §5）。`MainViewModel.cs` に「作業全体を開く・保存」「解析ごとのファイルを開く・保存」のコマンドを足す。T099 を通す
- [X] T106 [US5] 保存していない変更を数える処理を作る。`ViewModels/Shell/MainViewModel.cs` に `IsWorkspaceDirty` と `HasUnsavedChanges`、`AnalysisViewModelBase.cs` に `IsDirty` と `LastSavedSnapshot`（比べにくいときは変更ありのまま）を足し、保存したあとに印を消す（data-model §3、§5）
- [X] T107 [US5] `ViewModels/Shell/UnsavedChangesViewModel.cs` と、閉じる・作業全体のファイルを開く操作での確認の流れ（data-model §3「閉じるときの確認」）を作る。T100 を通す
- [X] T108 [US5] `App/Views/UnsavedChangesDialog.xaml`（`UnsavedChangesDialog.*`）を作り、`App/MainWindow.xaml.cs` の `Closing` で確認の流れを呼ぶ。ファイルを選ぶ画面（`.tpcvw`、`.tpcva` のフィルター）を `App/Services/FileDialogService.cs` に作り、ViewModel からはインターフェイスで呼ぶ。T101 を通す
- [X] T109 [US5] User Story 5 で使う文字列（ファイルの種類、保存・開くのメニュー、確認の画面、壊れたファイル・新しい版の知らせ）を 2 つの resx に足す
- [X] T110 [US5] 人が通常の exe を起動して、quickstart.md「人が画面で確かめる」の 5 を確かめる（2026-12-03 Shunsuke が確かめた。気づいた点は [2026-12-01_spec001-mvp-review.md](../../docs/02_design/discussions/2026-12-01_spec001-mvp-review.md) の #35、#36。Phase 7b で直す）

**Checkpoint**: 作業を保存して続きから再開でき、保存し忘れを防げる

---

## Phase 7b: 保存の操作の作り直し（MVP の確認 #35〜#37）

**Goal**: 解析ごとの保存をタブの中（帯のボタンとタブの見出しの右クリック）に移し、作業全体も解析ごとも「上書き保存」と「名前を付けて保存」に分ける。保存していないタブの見出しに「*」を付け、作業全体のファイルの名前を窓のタイトルに出す。メニューと保存のボタンにアイコンを付け、「開く」と「保存」を見分けやすくする（FR-039、FR-039a。[contracts/ui-automation.md](contracts/ui-automation.md)、[data-model.md](data-model.md) の `AnalysisInstance.FilePath`。spec は操作の置き場所と分け方を決めていないので ADR は書かない）

**Independent Test**: タブの中の「保存」で解析ごとのファイルに保存したあと、設定を変えてもう一度「保存」を押すと、保存先を聞かずに同じファイルに上書きされる。「名前を付けて保存」では別のファイルに保存でき、以後の上書き保存はそのファイルになる。作業全体も Ctrl+S／Ctrl+Shift+S で同じように動く

### Tests for Phase 7b ⚠️

- [X] T176 [P] [US5] `UnitTests/ViewModels/SaveCommandsTests.cs` を書く。作業全体: 上書き保存は、名前がなければ保存先を選び（取り消せば保存しない）、あれば選ばずにそのファイルに書くこと、名前を付けて保存はいつも保存先を選び、以後の上書き保存の先と窓のタイトル（`MainViewModel.WindowTitle`。ファイル名と、変更があれば「*」）が変わること、作業全体のファイルを開くと上書き保存の先がそのファイルになること。解析ごと: タブごとに保存先（`AnalysisTabViewModel.FilePath`）を覚え、上書き保存はそこに書き、なければ保存先を選ぶこと、名前を付けて保存で保存先が変わること、解析ごとのファイルを開いてできたタブ（比べる組なら主のタブだけ）は開いたファイルを保存先に持ち、作業全体のファイルから開いたタブ・新しいタブ・比べる相手として一緒に入っていたタブは持たないこと、タブの見出し（`DisplayHeader`。比べる相手の一覧や確認の画面に使う `Header` には付けない）が変更のあるときだけ「*」で終わること
- [X] T177 [P] [US5] `E2ETests/UserStory5Tests.cs` に足す。`Menu.File` に `Menu.File.SaveAnalysis` がなく、`Menu.File.SaveWorkspace` と `Menu.File.SaveWorkspaceAs` があること、タブの中に `Analysis.Save` と `Analysis.SaveAs` があること、解析の設定を変えるとタブの見出しが「*」で終わること

### Implementation for Phase 7b

- [X] T178 [US5] `ViewModels/Shell/MainViewModel.cs` の保存のコマンドを分ける（`SaveWorkspaceCommand`（上書き）、`SaveWorkspaceAsCommand`、タブを引数に取る `SaveAnalysisCommand`（上書き）と `SaveAnalysisAsCommand`）。`AnalysisTabViewModel` に `FilePath` を足し、解析ごとのファイルを開いたとき・保存したときに入れる。`WindowTitle` を足す。タブに変更の印を付けた見出し（`DisplayHeader`）を足す。T176 を通す
- [X] T179 [US5] 画面を直す。`App/MainWindow.xaml` の「ファイル」メニューから「解析を保存」を消し、「作業全体に名前を付けて保存…」を足す。Ctrl+S／Ctrl+Shift+S を作業全体の保存に結び付ける。窓のタイトル（`TitleBar` と `Title`）を `WindowTitle` に結び付ける。タブの中の上の帯（「CSV を開く」の近く）に `Analysis.Save`、`Analysis.SaveAs` のボタンを、タブの見出しに右クリックのメニュー（`Tab.Menu.Save`、`Tab.Menu.SaveAs`）を足す。MVP の確認 #37: 「ファイル」メニューの項目とタブの中の保存のボタン・右クリックのメニューに、WPF UI の `SymbolIcon` でアイコンを付ける（開く: 開いたフォルダー、CSV を開く: 表の書類、上書き保存: フロッピー、名前を付けて保存: フロッピーと鉛筆、終了: 扉と矢印（SignOut24。ArrowExit24 と Door24 は、WPF UI の名前の一覧にはあるがフォントに絵がなく、正しく描かれない）。タブの中の「CSV を開く」のボタンにも、保存のボタンと見分けられるよう表の書類のアイコンを付ける。「開く」と「保存」は形の違うアイコンにし、メニューとボタンで同じものを使う）。「ファイル」メニューは区切り線で「開く」の組と「保存」の組に分ける。T177 を通す
- [X] T180 [US5] Phase 7b で使う文字列（メニューとボタンの名前、窓のタイトルの書き方）を 2 つの resx に足し、使わなくなった `Menu_File_SaveAnalysis` を消す
- [X] T181 [US5] 人が通常の exe を起動して、quickstart.md「人が画面で確かめる」の 5 のうち、保存の操作を確かめ直す（2026-12-22 Shunsuke が確かめた。終了のアイコンは、初めの ArrowExit24 が正しく描かれなかったので SignOut24 に替え、替えたあとも確かめた）

**Checkpoint**: どのタブを、どのファイルに保存するかが画面から分かり、上書きと別名での保存を使い分けられる。「開く」と「保存」をアイコンで見分けられる

---

## Phase 8: User Story 6 - 解析の結果を CSV に書き出す (Priority: P3)

**Goal**: 計算の途中の値を CSV に書き出す（TPC-Excel の「測定結果」シートにあたる）

**Independent Test**: 7 つのサンプルの結果を書き出し、V11 の「測定結果」シートの同じ項目と一致する（SC-008）

### Tests for User Story 6 ⚠️

- [ ] T111 [P] [US6] `UnitTests/Parity/ResultCsvParityTests.cs` を書く。7 つのサンプルの結果の CSV を書き出して読み戻し、[contracts/result-csv.md](contracts/result-csv.md) の表の「V11」の列と、T015 の許容する誤差の中で一致すること（SC-008。受け入れ条件 1〜3）
- [ ] T112 [P] [US6] `UnitTests/Persistence/ResultCsvFormatTests.cs` を書く。UTF-8 の BOM、CRLF、1 行目の項目名が画面の言語（日本語・英語）に合うこと、数値が `G17` で、Windows の地域の設定を小数点が `,` の文化にしても `.` で書かれること（受け入れ条件 4。FR-043、FR-048）

### Implementation for User Story 6

- [ ] T113 [US6] `Persistence/ResultCsv/ResultCsvWriter.cs` と、解析ごとの列の定義（`ServoResponseResultCsv.cs`、`CircularityResultCsv.cs`、`LinearityResultCsv.cs`）を作る（contracts/result-csv.md のとおり。項目名は `Localization` から）。T111、T112 を通す
- [ ] T114 [US6] `MainViewModel.cs` に「結果を CSV に書き出す」のコマンドを足す（比べているときは選んでいるデータの結果。ファイル名の候補は `<元のファイル名>_<解析>.csv`）。メニューに `Menu.File.ExportResultCsv` を足す
- [ ] T115 [US6] User Story 6 で使う文字列（結果の CSV の項目名、メニュー）を 2 つの resx に足す
- [ ] T116 [US6] 人が通常の exe を起動して、quickstart.md「人が画面で確かめる」の 6 を確かめる（書き出した CSV を Excel で開く）

**Checkpoint**: 解析の結果を表計算ソフトで使える

---

## Phase 9: User Story 7 - 画面を日本語と英語のどちらでも使う (Priority: P3)

**Goal**: 初めて起動したときは Windows の表示言語に合わせ、設定で変えると次に起動したときから切り替わる

**Independent Test**: 2 つの言語のそれぞれで、訳し漏れがなく、主な流れが操作できる（SC-007）

### Tests for User Story 7 ⚠️

- [ ] T117 [P] [US7] `UnitTests/Localization/ResourceCompletenessTests.cs` を書く。`Strings.resx` と `Strings.ja.resx` のキーが同じで、どの値も空でないこと（SC-007）
- [ ] T118 [P] [US7] `UnitTests/Persistence/UserSettingsStoreTests.cs` を書く。`settings.json`（[contracts/user-settings.md](contracts/user-settings.md)）の読み書き、`uiLanguage` がないときに Windows の表示言語（`ja` で始まれば日本語、ほかは英語）を使うこと、壊れたファイルを `.bak` に名前を変えること
- [ ] T119 [P] [US7] `UnitTests/ViewModels/LanguageSettingTests.cs` を書く。言語を変えると設定に書かれ、「次に起動したときから切り替わります」の知らせが出て、今の画面の言語と開いている作業は変わらないこと（受け入れ条件 3。FR-047）
- [ ] T120 [P] [US7] `E2ETests/LanguageTests.cs` を書く。設定の場所を差し替えて（T122）英語と日本語のそれぞれで起動し、User Story 1 の主な流れ（直線精度を選ぶ → タブで CSV を開く → 解析）が AutomationId だけで操作できること、どちらの言語でもファイル名と CSV の説明行が訳されずにそのまま出ること（受け入れ条件 1、2、5。FR-046）

### Implementation for User Story 7

- [ ] T121 [US7] `Persistence/UserSettings/UserSettingsStore.cs` を作る（`%LOCALAPPDATA%\TPCVisualLoggingApp\settings.json`。フォルダは差し替えられるようにする）。T118 を通す
- [ ] T122 [US7] `App/Composition/Bootstrapper.cs` で、起動時に `UserSettingsStore` から言語を読み、`CultureInfo.CurrentUICulture` と `DefaultThreadCurrentUICulture` に入れる（research R8）。`MockOnly` の exe に限り、環境変数で設定のフォルダを差し替えられるようにする（E2E で利用者の設定を書き換えないため）
- [ ] T123 [US7] `ViewModels/Shell/LanguageSettingViewModel.cs` と `App/Views/LanguageSettingDialog.xaml`（`Menu.Settings.Language`）を作る。T119 を通す
- [ ] T124 [US7] 画面の日時の書き方（グラフのタイトルの「解析した日時」など）を画面の言語に合わせ、ファイルに書く数値と日時は `CultureInfo.InvariantCulture` にしていることを、src 全体で見直す（FR-048）
- [ ] T125 [US7] T117 を通す。訳し漏れや、XAML・コードに直接書いた文字があれば直す
- [ ] T126 [US7] 人が通常の exe を起動して、quickstart.md「人が画面で確かめる」の 7 を確かめる（英語の画面の見た目、文字が切れないこと）

**Checkpoint**: 日本語と英語のどちらでも使える

---

## Phase 10: Polish & Cross-Cutting Concerns

**Purpose**: 速さの目安、仕上げ、文書

- [ ] T127 [P] `UnitTests/Performance/LargeDataTests.cs` を書く（`[Category("Performance")]`）。T016 の 100 万点のデータを CSV に書いて読み込む時間（目標 10 秒以内）、3 つの解析の計算の時間、`ChartRenderer` で画面を出さずに描く時間（目標 1 秒以内）を測り、`TestResults/` に記録する。目標を超えたら警告、目標の 3 倍を超えたら失敗（SC-005。research R11。3 倍は目安で、測った結果で見直す）
- [ ] T128 測った結果が SC-005 から大きく離れていたら、表示の段の間引き（research R2。各画素の列の最小と最大を残す）を `Plotting/ChartRenderer.cs` に入れるか、目標を見直すかを人に確かめる。100 万点を通常の exe で拡大・縮小したときの速さは、人が確かめる
- [ ] T129 [P] `E2ETests/AutomationIdContractTests.cs` を書く。[contracts/ui-automation.md](contracts/ui-automation.md) の主な AutomationId が、画面に実際にあること
- [ ] T130 許容する誤差を確定する。T066 で記録した最大の差から解析ごとの値を決め、ADR を書いて（`docs/02_design/decisions/` の次の番号）、spec の SC-001 を直すことを人に提案する。0 に近い値の比べ方（research R1 と T015 の絶対誤差 1e-9）も、spec に書く。spec は Approved なので、人の承認なしに書き換えない（AGENTS.md）
- [ ] T175 T050 の正解の画像（servosmpl1、cirsmpl2、linsmpl1）を `UnitTests/Baselines/` に置く。今は正解の画像がなく、`ChartImageTests` は毎回 Inconclusive になって何も確かめていない（2026-12-03 の点検で見つけた。必要になったときに検討する、と Shunsuke が決めた）。画面の作り直し（ADR-016〜020）でグラフの見た目が落ち着いてから、描いた画像を人が見て正しいと判断して置く（research R16。AI エージェントは自分で正解と決めない）。spec 001 を終える前に、置くか、画像の比較をやめるかを人に確かめる
- [x] T131 [P] `docs/00_onboarding/onboarding_dev.md` に、ソリューションの構成、ビルドとテストの回し方（ask の扱い）、E2E とモック専用の exe、正解の画像の更新の手順（research R16）を足す
- [X] T132 [P] `.claude/settings.json` の権限で、テスト（vstest.console）と E2E の実行が想定どおりに ask になっているかを確かめる。変える場合は `.claude/README.md` の表も同じ作業で直す（AGENTS.md）→ 2026-12-03: 単体テストは `scripts/test.ps1`（DLL を固定し、`TestCategory=Hardware` を常に除く）だけを allow にした。E2E と vstest.console の直接の実行は ask のまま。`*bin/Debug/*` などの ask はテストの DLL のパスにも当たっていたので、`*bin*TPCVisualLoggingApp.exe*` に絞った
- [ ] T133 コードの見直し（解析の名前で分岐する処理が親や共通の部品にないこと〔原則 III〕、知らせずに値を捨てる処理がないこと〔原則 IV〕、通信の処理がないこと〔FR-049〕）
- [ ] T134 [quickstart.md](quickstart.md) の手順を最後まで通す（自動テストはすべて、人が確かめる手順は 1〜8 と速さの目安）

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: すぐに始められる
- **Foundational (Phase 2)**: Setup のあと。すべてのストーリーの前提
- **User Stories (Phase 3〜9)**: Foundational のあと
- **Polish (Phase 10)**: 入れたいストーリーが終わったあと

### User Story Dependencies

| ストーリー | 依存 | 理由 |
|---|---|---|
| US1（P1） | Foundational | — |
| Phase 3b | US1 | MVP の確認の反映。US2 以降は、Phase 3b の流れ（解析を先に選ぶ。ADR-016）の上に作る |
| US2（P2） | Foundational、US1 の計算と ViewModel（T052〜T058）、Phase 3b | 多列から選んだ列で 3 つの解析を動かす。T071 は US1 の結果と比べる |
| US3（P2） | US1 | 解析の ViewModel に比べる機能を足す |
| US4（P3） | US1 | 解析のグラフの目盛を操作する。比べるときの共有（US3）があれば両方に反映されるが、US3 がなくても確かめられる |
| US5（P3） | US1 | 保存するのは解析の状態。US2〜US4 があれば、それらの状態（列の役割、比べる組み合わせ、目盛）も保存の対象になる。T098 の作業全体の例は US3 を使う |
| US6（P3） | US1 | 解析の結果を書き出す |
| US7（P3） | Foundational | 文字列は各ストーリーで 2 つの resx に足していく。US7 は言語の設定、起動時の切り替え、訳し漏れの確認 |

### Within Each User Story

- テストを先に書き、失敗することを確かめる
- 計算（Analysis）→ ViewModel → 画面（App）→ 文字列 → 人の確認
- ストーリーの Checkpoint で止めて、独立して確かめられる

### Parallel Opportunities

- Setup: T002〜T007、T009〜T011
- Foundational: T013〜T019、T022〜T023、T025〜T026、T034
- US1: テスト T041〜T051 はすべて並べられる。計算 T052〜T054、ViewModel T056〜T058、画面 T061〜T064 はそれぞれ並べられる
- US1 のあと、US2・US3・US4・US6・US7 は別の人が並べて進められる（ViewModel のファイルが重なるところ〔各解析の ViewModel〕は順番を決める）

---

## Parallel Example: User Story 1

```text
# テストを一度に書く:
Task: "T042 ServoResponseParityTests in tests/TpcVisualLogging.UnitTests/Parity/ServoResponseParityTests.cs"
Task: "T043 CircularityParityTests in tests/TpcVisualLogging.UnitTests/Parity/CircularityParityTests.cs"
Task: "T044 LinearityParityTests in tests/TpcVisualLogging.UnitTests/Parity/LinearityParityTests.cs"

# 3 つの計算を並べて作る:
Task: "T052 ServoResponseCalculator in src/TpcVisualLogging.Analysis/ServoResponse/"
Task: "T053 CircularityCalculator in src/TpcVisualLogging.Analysis/Circularity/"
Task: "T054 LinearityCalculator in src/TpcVisualLogging.Analysis/Linearity/"
```

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Phase 1: Setup
2. Phase 2: Foundational（すべてのストーリーの前提）
3. Phase 3: User Story 1
4. **止めて確かめる**: V11 の正解値との一致（SC-001）と、人が画面で確かめる（quickstart の 1）
5. 許容する誤差の測った値を記録する（T066）

### Incremental Delivery

1. Setup + Foundational → 骨組み
2. US1 → TPC-Excel と同じ解析（MVP）
3. US2 → 多列の CSV
4. US3 → 比べる
5. US4 → 目盛のマウス操作（ADR-019）と、1 つのグラフを広く出す切り替え（ADR-020）
6. US5 → 状態の保存と閉じるときの確認
7. US6 → 結果の CSV
8. US7 → 言語の設定と訳し漏れの確認
9. Polish → 速さの目安、許容する誤差の確定（ADR）、文書

---

## Notes

- [P] のタスクは、別のファイルで、終わっていないタスクに依存しない
- [Story] はユーザーストーリーとの対応
- テストは先に書き、失敗することを確かめる
- タスクか、まとまりごとにコミットする
- 「人が確かめる」タスクは、AI エージェントが exe を起動しない（原則 I）
