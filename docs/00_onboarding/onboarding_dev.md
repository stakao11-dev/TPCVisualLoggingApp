# TPCVisualLoggingApp オンボーディング

- 最終更新日: 2026-12-03
- この資料は Claude Code の `/onboarding-dev` skill（[SKILL.md](../../.claude/skills/onboarding-dev/SKILL.md)）で生成・更新しています。手で書き足した部分は、次に更新するときも残ります。
- 「未整備」と書いた章は、リポジトリにまだ情報がない部分です。分かる方は追記してください。

新しく参加した方は、まずこの資料を上から読んでください。詳しい内容は、それぞれの資料へのリンクから読めます。

---

## 1. このプロジェクトについて

TPCVisualLoggingApp は、C# で作る Windows アプリケーションです。
株式会社テクノ製の **PC ベースファインモーションコントローラ RTMC64**（以下 RTMC64）と、**通信ライブラリ（DLL）** 経由でやり取りします。

テクノ製のコントローラには、軸の位置や入出力の状態を制御周期に同期して記録する **TPC ロギング** という機能があります。
このアプリは、TPC ロギングのデータを取得・表示・解析します。これまで使ってきた Excel のツール **TPC-Excel** を拡張した進化版で、Excel に頼らないテクノ独自のアプリにします。
最初は TPC-Excel の 3 つの解析（サーボ応答精度、真円精度、直線精度）を引き継ぎ、その後、社内のアイデア出しやユーザーへのヒアリングで見つけたユースケースを追加していく計画です。
目的・背景・進め方は [企画書](../01_project/proposal.md)（ドラフト）を読んでください。

第 1 段階（最初のリリース）の範囲は決まっています（[ADR-001](../02_design/decisions/ADR-001_phase1-scope.md)）。要点は次のとおりです。

- 対象の機種は **RTMC64-EC だけ** です。開発機も RTMC64-EC です。
- TPC-Excel の 3 つの解析に加えて、コントローラから直接データを取ること、解析の進化点（数値の指標、中心や基準直線の自動推定など）、長い時間の記録を入れます。
- 動作を段階的に確かめられるよう、仕様を 3 つ（spec 001〜003）に分けて作ります。

| spec | 内容 | 状態（2026-12-03） |
|---|---|---|
| 001 | CSV を読み込んで、TPC-Excel と同じ 3 つの解析を行う（多列の CSV、2 つのデータの比較、目盛のマウス操作、状態の保存、結果の CSV、日本語と英語の画面） | 仕様は確定（Approved）。実装中（[4 章](#spec-001-の進み具合)） |
| 002 | コントローラからの取得（2 軸 × 3 種類の位置 = 6ch）、読み続けての長時間記録、CSV への保存 | まだ仕様がありません |
| 003 | 解析の進化点（3 種類の位置の比較、数値の指標、中心・基準直線の自動推定など） | まだ仕様がありません |

ロギング中のリアルタイム表示、グラフの印刷・画像保存は、第 1 段階には入れません（[バックログ](../02_design/backlog.md)、[ADR-011](../02_design/decisions/ADR-011_spec001-tpcexcel-parity.md)）。

| 用語 | 意味 |
|---|---|
| RTMC64 | 64 軸を制御できるモーションコントローラです。PC の中で動きます。次の 2 機種があります |
| RTMC64-M3 | MECHATROLINK-Ⅲ（サーボアンプとつなぐ通信方式）を使う機種です。マニュアルでは [M3] と書かれます |
| RTMC64-EC | EtherCAT（同上）を使う機種です。マニュアルでは [EC] と書かれます |
| 通信ライブラリ | Windows のアプリと RTMC64 の間で、共有メモリを使ってデータをやり取りする DLL です。型式は RT64M3COM-NT（M3 用）と RT64ECCOM-NT（EC 用）です |
| INtime | RTMC64 が動いているリアルタイム OS です。Windows と同じ PC で動きます |
| TPC ロギング | TPC はツールパスチェッカーの略です。コントローラの中のデータ（位置、入出力、ステータスなど）を、制御周期に同期して記録する機能です |
| TPC-Excel | TPC ロギングのデータを解析する、テクノの Excel ツールです（マクロ付きのテンプレート）。このアプリの前身にあたります。計算の基準は V11 です |
| セッティング PC | テクノ標準の運転・設定用ソフトです。TPC ロギングをして CSV に保存できます。TPC-Excel を使うときは、このソフトで取った CSV を読み込みます |
| 仮想指令位置・指令位置・機械位置 | それぞれ、理想の軌跡、フィルターをかけてサーボに払い出す指令、エンコーダで測った実際の位置です（ADR-001） |

今後は、同じくテクノ製の次の製品にも対応する予定です。マニュアルはすでに集めてあります（[8 章](#8-資料の読み方)）。

| 製品 | 概要（各マニュアルの表紙から） |
|---|---|
| PLMC-M3EX | 横河電機の PLC「FA-M3R」専用のオープンモーションコントローラです。MECHATROLINK-Ⅲ を使います |
| SLM8000 | 標準ワンボードモーションコントローラです。AS710 コントローラボードを使い、PC とはイーサネットか RS-232C でつなぎます |

このうち **SLM8000 は設計のときに常に 2 番目に置く機種、PLMC-M3EX は 3 番目に置く機種** です（[バックログ B-003、B-004](../02_design/backlog.md)）。第 1 段階で作るのは RTMC64-EC 用だけですが、インターフェース・構造体・クラスなどを決めるときは、あとでこの 2 機種にも対応できるかを確かめてください。

機種ごとの違いは [slm8000/sdk.md](../03_reference/slm8000/sdk.md) と [plmcm3ex/sdk.md](../03_reference/plmcm3ex/sdk.md) の比較表にまとめています。とくに、PLMC-M3EX には 64ch ロギングがなく、記録できる位置は 2 つ（指令位置か機械位置）だけです。機種によって記録できるものが違う前提で作ってください。

関係者（体制）は **未整備** です（企画書でも TBD です）。

## 2. 最初に知っておくべき注意（必読）

> **開発機は実機のコントローラ（RTMC64）に、DLL 経由でつながっています。**
> 通信する exe やテストを実行すると、実機に指令が届き、モータや装置が動くおそれがあります。

- ビルドするだけなら安全です。[scripts/build.ps1](../../scripts/build.ps1) はビルドだけを行い、exe は実行しません。
- 通常の exe（`src/TpcVisualLogging.App/bin/` の中の `TPCVisualLoggingApp.exe`）や `dotnet run` を実行する前に、装置の状態と周りの安全を確認してください。今の spec 001 のアプリは通信の部品を含みません（FR-049）が、spec 002 で通信が入るので、通常の exe は人が確かめてから起動する決まりにしています。
- プロジェクトの原則（[constitution](../../.specify/memory/constitution.md) 原則 I）で、次のことを決めています。
  - 第 1 段階のアプリは、軸を動かす指令や、入出力・パラメータを変えるコマンドを送りません。送るのは TPC ロギングのコマンドだけです。
  - 普段回す自動テストでは通信ライブラリの DLL を読み込まず、モックに差し替えます。
  - 実機をつないだテスト（実機テスト）は普段のテストとは別の分類（`[Category("Hardware")]` と `[Explicit]`）にし、人が安全を確かめて許可したときだけ行います。実機テストが送るのはロギングのコマンドだけで、軸の動作は人が別のツールで行います（[ADR-004](../02_design/decisions/ADR-004_hardware-test.md)）。
  - 例外として、本物の取得部品を含まず、通常とは別のフォルダ（`artifacts/e2e/`）に出力したモック専用の exe は、E2E テストのために人の確認なしに起動できます。起動の前に、E2E テストが DLL と本物の取得部品がないこと、モック専用の構成でビルドされたことを確かめます。この exe は画面に「モックで動いています」を常に出します（constitution 原則 I、[ADR-005](../02_design/decisions/ADR-005_e2e-mock-exe.md)）。
- Claude Code は、通常の exe の実行や E2E テストの実行の前に、毎回確認を求めます（[7 章](#7-claude-code-を使うとき)）。E2E は、個人の設定で `scripts/e2e.ps1` を allow にすれば確認なしで実行できます。
- RTMC64 のソフトウェアパッケージに入っているセッティング PC、設定ソフト、サンプルなどのプログラムも、ビルド・実行しないでください（[sdk.md](../03_reference/rtmc64/sdk.md)「注意」）。

## 3. 開発環境のセットアップ

### 必要なツール

| ツール | 用途 | 根拠 |
|---|---|---|
| Visual Studio 2026 Community | C# のビルド。MSBuild（18.x）と vstest.console を使います。「.NET デスクトップ開発」のワークロードと .NET Framework 4.8 の開発ツールを入れます | [build.ps1](../../scripts/build.ps1) と [test.ps1](../../scripts/test.ps1) が VS2026 を探します。Community を使う条件（会社の規模、5 人まで）は [ADR-007](../02_design/decisions/ADR-007_vs2026-community.md) にあります |
| Git | バージョン管理 | — |
| VS Code + C# Dev Kit（任意） | VS Code で開くときに使います。読み込むソリューションは `src/TPCVisualLoggingApp.slnx` に決めてあります | [.vscode/settings.json](../../.vscode/settings.json) |
| Python 3.12 | PDF マニュアルを Markdown に変換するツールと、TPC-Excel から VBA を取り出すツール用です。アプリの開発だけなら不要です | 開発者の手元にある `.venv` が Python 3.12 です |
| RTMC64 のソフトウェアパッケージ | spec 002（通信）の設計で、構造体や定数を確かめるために使います。spec 001 のビルドとテストには要りません | [sdk.md](../03_reference/rtmc64/sdk.md) |

アプリは **WPF** で、**.NET Framework 4.8**（x64）の上で作ります。画面以外の部品は .NET Standard 2.0 で作ります（[ADR-009](../02_design/decisions/ADR-009_wpf-netfx48.md)、constitution 2.2.0）。使っている主な部品は、ScottPlot 5（グラフ）、WPF UI（窓とテーマ）、CommunityToolkit.Mvvm、System.Text.Json、NUnit、FlaUI です（[plan.md](../../specs/001-csv-analysis/plan.md)「Technical Context」）。

通信するときは、アプリをパッケージのフォルダに置き、パッケージの `devlp/Lib-Com/Rt64eccomnt64.dll` を完全なパスで動的に読み込む方針です（[ADR-015](../02_design/decisions/ADR-015_comm-library-deployment.md)。作るのは spec 002）。DLL をアプリに同梱したり、ビルドでコピーしたりはしません。

### クローン後にやること

1. リポジトリをクローンし、`develop` ブランチに切り替えます。
   ```powershell
   git clone <リポジトリの URL>
   cd TPCVisualLoggingApp
   git switch develop
   ```
2. ビルドして、単体テストを回します（[5 章](#5-ビルドとテスト)）。
3. （Python のツールを使う場合だけ）Python の仮想環境を作ります。
   ```powershell
   py -3.12 -m venv .venv
   .\.venv\Scripts\pip install docling pypdfium2 PyYAML olefile
   ```
   `requirements.txt` はまだありません。上のパッケージは [convert_pdf.py](../../scripts/convert_pdf.py) と [extract_vba.py](../../scripts/extract_vba.py) の import から調べたものです。
4. （通信の設計をする場合だけ）RTMC64 のソフトウェアパッケージ（通信ライブラリの本体、宣言など）を、`docs/03_reference/rtmc64/sdk/` の下に置きます。購入した人だけが入手できるものなので、Git には入っていません。置き方は [sdk.md](../03_reference/rtmc64/sdk.md) を読んでください。
   アプリが対応するのは、パッケージ V310A（通信ライブラリの DLL 1.9.0.0）以降です（[ADR-003](../02_design/decisions/ADR-003_supported-versions.md)）。
   SLM8000 と PLMC-M3EX のパッケージも同じように、`docs/03_reference/slm8000/sdk/`、`docs/03_reference/plmcm3ex/sdk/` の下に置きます（[slm8000/sdk.md](../03_reference/slm8000/sdk.md)、[plmcm3ex/sdk.md](../03_reference/plmcm3ex/sdk.md)）。

## 4. リポジトリの構成

| パス | 役割 |
|---|---|
| [AGENTS.md](../../AGENTS.md) / [CLAUDE.md](../../CLAUDE.md) | AI エージェント（Claude Code など）向けの作業ルールです。CLAUDE.md は AGENTS.md を読み込むだけです |
| [.claude/settings.json](../../.claude/settings.json) | Claude Code の権限設定です（チームで共有します） |
| [.claude/README.md](../../.claude/README.md) | 権限設定の意味と理由の説明です |
| [.claude/skills/](../../.claude/skills/) | Claude Code の skill です（この資料を作る `/onboarding-dev`、営業向け資料を作る `/onboarding-sales`、PDF マニュアルを変換する `/convert-manual`、Spec Kit の `/speckit-*`） |
| [src/](../../src/) | アプリのソースコードです（下の表） |
| [tests/](../../tests/) | 自動テストです（下の表） |
| [scripts/build.ps1](../../scripts/build.ps1) | VS2026 の MSBuild でビルドするスクリプトです |
| [scripts/test.ps1](../../scripts/test.ps1) | 単体テストと ViewModel のテストを VS2026 の vstest.console で実行するスクリプトです |
| [scripts/e2e.ps1](../../scripts/e2e.ps1) | E2E テスト（モック専用の exe を起動して画面を操作する）を VS2026 の vstest.console で実行し、後片付けまでするスクリプトです |
| [scripts/manual-check.ps1](../../scripts/manual-check.ps1) | 人が画面を確かめるときに、サンプルを `%TEMP%\TpcVisualLoggingE2E\manual\` にコピーし、そこを開く・保存する画面の初期フォルダにしてモック専用の exe を起動するスクリプトです |
| [scripts/convert_pdf.py](../../scripts/convert_pdf.py) | PDF マニュアルを Markdown に変換するスクリプトです |
| [scripts/extract_vba.py](../../scripts/extract_vba.py) | Excel ファイル（TPC-Excel など）から VBA のソースコードを取り出すスクリプトです |
| [scripts/export_tpcexcel_result.ps1](../../scripts/export_tpcexcel_result.ps1) | 開いている TPC-Excel V11 の「測定結果」シートを、正解値の CSV に書き出すスクリプトです。手順は [v11-expected-values.md](../03_reference/tpcexcel/v11-expected-values.md) にあります |
| [docs/](../) | ドキュメントです（[8 章](#8-資料の読み方)） |
| [specs/](../../specs/) | 確定した仕様です（Spec Kit で機能ごとに作ります） |
| [.specify/](../../.specify/) | Spec Kit の設定・テンプレートと、プロジェクトの原則（[constitution.md](../../.specify/memory/constitution.md)）です |
| [.gitignore](../../.gitignore) / [.gitattributes](../../.gitattributes) | Git の除外設定と改行コードの設定です。`artifacts/`、`bin/`、`obj/`、`TestResults/`、製品のパッケージ（`docs/03_reference/*/sdk/`）は Git に入れません |

### ソースコードの構成

ソリューションは [src/TPCVisualLoggingApp.slnx](../../src/TPCVisualLoggingApp.slnx) の 1 つだけです。取得・保持・表示・解析を別々の部品に分けています（constitution 原則 III）。詳しくは [plan.md](../../specs/001-csv-analysis/plan.md)「Project Structure」を読んでください。

| プロジェクト | 対象 | 役割 |
|---|---|---|
| `TpcVisualLogging.Data` | .NET Standard 2.0 | データの保持と CSV の読み込み。データを作る入口は `IDatasetSource`（spec 002 の取得も同じ入口から加えます） |
| `TpcVisualLogging.Analysis` | .NET Standard 2.0 | 3 つの解析の計算。画面に依存しない純粋な計算で、TPC-Excel V11 の VBA と同じ式です |
| `TpcVisualLogging.Persistence` | .NET Standard 2.0 | 状態のファイル、結果の CSV、PC の設定（US5〜7 で作ります。今は空です） |
| `TpcVisualLogging.Localization` | .NET Standard 2.0 | 画面の文字列（`Strings.resx` が英語、`Strings.ja.resx` が日本語） |
| `TpcVisualLogging.ViewModels` | .NET Standard 2.0 | 画面の動き（MVVM）。解析を足すときは `IAnalysisModule` を実装します（[contracts/analysis-module.md](../../specs/001-csv-analysis/contracts/analysis-module.md)） |
| `TpcVisualLogging.Plotting` | .NET Standard 2.0 | グラフのモデルを ScottPlot で描きます。画面を出さずに PNG にも描けます |
| `TpcVisualLogging.App` | .NET Framework 4.8、x64、WPF | exe（`TPCVisualLoggingApp.exe`）。画面だけを受け持ちます |

| テストのプロジェクト | 段 | 中身 |
|---|---|---|
| `tests/TpcVisualLogging.UnitTests` | 段 1・2 | 計算（TPC-Excel V11 の正解値との比較を含む）、CSV の読み込み、ViewModel、グラフの画像。画面を出しません |
| `tests/TpcVisualLogging.E2ETests` | 段 3 | FlaUI でモック専用の exe を起動して画面を操作します |

テストの段と道具は [ADR-013](../02_design/decisions/ADR-013_test-tools.md) で決めています。テストは、原本の資料（TPC-Excel のサンプルと正解値、セッティング PC の CSV の見本）を `docs/03_reference/` からコピーせずに直接読みます。

### spec 001 の進み具合

作業の一覧は [tasks.md](../../specs/001-csv-analysis/tasks.md) にあります（2026-12-03 時点）。

| 段階 | 状態 |
|---|---|
| Phase 1〜2（土台）、User Story 1〜4（3 つの解析、多列の CSV、比べる、目盛） | 済み。画面で確かめて気づいた点は [検討メモ](../02_design/discussions/2026-12-01_spec001-mvp-review.md) に記録し、仕様に関わるものは ADR-016〜020 で決めました |
| User Story 5（状態の保存、閉じるときの確認） | まだ |
| User Story 6（結果の CSV） | まだ |
| User Story 7（言語の設定） | まだ（文字列は各ストーリーで 2 つの resx に足しています） |
| Phase 10（速さの目安、許容する誤差の確定など） | まだ |

### 改行コードと文字コード

- `.cs`、`.csproj`、`.sln`、`.props`、`.resx`、`.xaml`、`.ps1`、`.bas`（VBA）などの Windows 系ファイルは、**CRLF** に固定しています（[.gitattributes](../../.gitattributes)）。
- `docs/03_reference/*/source/` の CSV（製品が書き出した原本）は、改行を変換せずにそのまま残します。
- Excel ファイル（`.xls`、`.xlt`、`.xlsx`、`.xlsm`、`.xltm`）は、バイナリとして扱います。
- `build.ps1`、`test.ps1`、`export_tpcexcel_result.ps1` は **BOM 付き UTF-8** で保存しています。Windows PowerShell 5.1 で日本語が文字化けしないようにするためです。編集するときもこの形式を保ってください。

## 5. ビルドとテスト

### ビルド

```powershell
powershell -ExecutionPolicy Bypass -File scripts/build.ps1 -Platform x64                      # Debug（通常の exe）
powershell -ExecutionPolicy Bypass -File scripts/build.ps1 -Configuration Release -Platform x64
powershell -ExecutionPolicy Bypass -File scripts/build.ps1 -Configuration E2E -Platform x64   # モック専用の exe（artifacts/e2e/）
```

- MSBuild は PATH に入っていません。スクリプトがまず vswhere で探し、見つからなければ VS2026 の既定のインストール先を探します。
- `.sln` と `.slnx` が、合わせて 0 個または複数あるときは、エラーになります。そのときは `-Solution` で指定してください。
- 警告はエラーとして扱います（`TreatWarningsAsErrors`）。
- 詳しくは [.claude/README.md の「ビルドスクリプト」](../../.claude/README.md#ビルドスクリプトscriptsbuildps1) を読んでください。

### テスト

```powershell
# 段 1・2（単体テストと ViewModel のテスト）。画面を出さず、exe も起動しません
powershell -ExecutionPolicy Bypass -File scripts/test.ps1
powershell -ExecutionPolicy Bypass -File scripts/test.ps1 -Build                                # 先に Debug|x64 をビルドする
powershell -ExecutionPolicy Bypass -File scripts/test.ps1 -Filter "FullyQualifiedName~Linearity"  # 絞り込む
```

- `test.ps1` は、実機テスト（`TestCategory=Hardware`）を常に除きます。`-Filter` に `Hardware` を入れると、実行せずに止まります。
- **実機テストを足すときは、`[Category("Hardware")]` と `[Explicit]` の両方を付けてください。** 分類を付け忘れると、普段のテストで実行されてしまいます。
- 段 3（E2E）は、`artifacts/e2e/` のモック専用の exe を起動し、実行中に窓を開いてマウスやフォーカスを取ります。人が作業していないときに、[e2e.ps1](../../scripts/e2e.ps1) で実行します。終わったら、残ったモック専用の exe と一時フォルダを片付けます。E2E で開くサンプルの CSV は、原本から一時フォルダにコピーして使うので、原本のフォルダは汚れません。
  ```powershell
  powershell -ExecutionPolicy Bypass -File scripts/e2e.ps1 -Build                                  # E2E 構成をビルドしてから実行する
  powershell -ExecutionPolicy Bypass -File scripts/e2e.ps1 -Filter "FullyQualifiedName~UserStory5"  # 絞り込む
  ```
  Claude Code に確認なしで最後まで任せたいときは、自分の `.claude/settings.local.json` で e2e.ps1 を allow にします（[.claude/README.md](../../.claude/README.md)「個人用の設定」）。
- TPC-Excel と計算をそろえるテスト（原則 II）は、V11 の 7 つのサンプルを [v11-expected-values.md](../03_reference/tpcexcel/v11-expected-values.md) の入力値で解析し、正解値と比べます。
- グラフの画像の比較では、正解の画像を `tests/TpcVisualLogging.UnitTests/Baselines/` に置きます。食い違うと、テストが実際の画像と差分の画像を `TestResults/` に書きます。**正解の画像を置き換えるのは、人が差分を見て正しい変化だと判断したときだけ**です。コミットメッセージに理由を書きます（[research.md](../../specs/001-csv-analysis/research.md) R16）。今は正解の画像をまだ置いていないので、このテストは「判定なし」で終わります。
- どのテストで spec のどの項目を確かめるかは、[quickstart.md](../../specs/001-csv-analysis/quickstart.md)「自動テスト」にあります。

### 実行

通常の exe は `src\TpcVisualLogging.App\bin\Debug\net48\TPCVisualLoggingApp.exe` にできます。実行する前に、必ず [2 章](#2-最初に知っておくべき注意必読) を読んでください。

画面で確かめる手順（サンプルのデータと、確かめる点）は、[quickstart.md](../../specs/001-csv-analysis/quickstart.md)「人が画面で確かめる」にあります。

### PDF マニュアルの変換

```powershell
.\.venv\Scripts\python scripts\convert_pdf.py docs\03_reference\rtmc64\source\TB00-1044.pdf
.\.venv\Scripts\python scripts\convert_pdf.py <pdf> --reconvert   # キャッシュを使わず解析し直す
```

結果は、PDF と同じ製品フォルダの `converted/` に出力されます（例: `docs/03_reference/rtmc64/converted/`）。図の書き起こし（`figures.yaml`）と崩れた表の手修正（`tables.yaml`）は、スクリプトでは作れません。

Claude Code で `/convert-manual <pdf>` を実行すると、変換から `figures.yaml` と `tables.yaml` の作成、変換し直しての確認までを Claude が行います（[SKILL.md](../../.claude/skills/convert-manual/SKILL.md)）。書き起こした内容は、最後に人が確認してください。

### TPC-Excel の VBA の取り出し

TPC-Excel のマクロにはパスワードがかかっていますが、ソースコードはファイルの中にあり、取り出せます。取り出したものは [tpcexcel/converted/](../03_reference/tpcexcel/converted/) に置いてあります。原本が更新されたときだけ、取り出し直してください。

```powershell
.\.venv\Scripts\python scripts\extract_vba.py <Excel ファイル> <出力フォルダ>
```

具体的なコマンドは [tpcexcel/converted/README.md](../03_reference/tpcexcel/converted/README.md) にあります。

## 6. ブランチとコミットの運用

| ブランチ | 使い方 |
|---|---|
| `develop` | 日々の開発に使うブランチです。プルリクエストはここに向けます。仕様（`spec.md`）は、`Status` を `Approved` にして `develop` にマージした時点で確定します（[02_design/README.md](../02_design/README.md)） |
| `NNN-機能名`（例: `001-csv-analysis`） | Spec Kit の機能ごとのブランチです。spec、plan、tasks と実装をここで進め、まとまりごとにプルリクエストで `develop` にマージします |
| `docs/...`、`chore/...` | 検討資料や ADR、設定の変更などのブランチです |
| `master` | GitHub の既定のブランチです。**対外的にリリースするときだけ**、`develop` からマージします（2026-12-03 Shunsuke）。まだリリースしていないので、今は Spec Kit を入れた時点で止まっています |

- コミットメッセージは **日本語で 1 行**、「何を、どうしたか」を書きます（例: 「spec 001 の Phase 6c として、直線精度でグラフの隅のボタンから 1 つのグラフだけを広く出し、すべてに戻せるようにした」）。
- リポジトリは今、個人の非公開 GitHub にあります。将来は社内 GitLab へ移す予定です。
- レビューの手順と、リリースの細かい流れ（リリースの前に確かめること、版の番号の付け方、タグの付け方など）は **未整備** です。

### 仕様を変えるとき

確定した仕様を変えるときは、先に `docs/02_design/` で検討し、ADR を書いてから `spec.md` を直します（[AGENTS.md](../../AGENTS.md)）。spec 001 でも、画面で確かめて気づいた点のうち仕様に関わるものは、ADR-014、016〜020 を書いてから直しました。

## 7. Claude Code を使うとき

権限設定の要点だけ書きます。全体は [.claude/README.md](../../.claude/README.md) を読んでください。

| 区分 | 主な操作 |
|---|---|
| 確認なしで実行 | 読むだけの git コマンド（status、diff、log など）、`build.ps1`、`test.ps1`（段 1・2 のテスト）、`convert_pdf.py` |
| 毎回確認 | git commit、push、merge、checkout など。通常の exe の実行と、vstest.console・`dotnet test` の直接の実行。E2E（`e2e.ps1`。個人の設定で確認なしにできる）。パッケージの追加。ファイルの削除。`build.ps1`・`test.ps1`・`e2e.ps1` の書き換え |
| 常に拒否 | `git push --force`、`git reset --hard`、`git clean`、`rm -rf`。原本の資料（`docs/03_reference/*/source/` の PDF や TPC-Excel）と、製品のソフトウェアパッケージ（`docs/03_reference/*/sdk/`）の書き換え。`.env` や署名鍵の読み取り |

[AGENTS.md](../../AGENTS.md) には、AI エージェントに守らせるルールを書いています。人が作業するときにも同じ考え方で進めてください。

- 実装の根拠にするのは、確定した仕様（`specs/`）と [constitution](../../.specify/memory/constitution.md) だけです。`docs/02_design/` は検討中の資料なので、実装には使いません。
- `spec.md` を `Approved` にするのは、ユーザー（プロジェクトの担当者）が確定を指示したときだけです。
- 確定した `spec.md` を変える依頼を受けたら、先に ADR があるかを確かめ、なければ書くことを提案します。
- `specs/` の機能フォルダを移したり名前を変えたりしません（Spec Kit が `.specify/feature.json` で場所を覚えているため）。
- 製品のソフトウェアは要求に応じて随時進化していて、マニュアルの更新が追いついていないことがあります。マニュアルとソフトウェアパッケージ（ヘッダー、ラッパー、サンプルなど）が食い違っていたら、どちらが正しいかを自分で決めず、担当者に確認します。確認した結果は、確認した日と人を添えて資料（[sdk.md](../03_reference/rtmc64/sdk.md) など）に書きます。

- 自分だけで使う許可は `.claude/settings.local.json` に書きます（Git では共有しません）。
- `.claude/settings.json` のルールを変えたときは、[.claude/README.md](../../.claude/README.md) の表も同じ作業の中で直します（[AGENTS.md](../../AGENTS.md) のルール）。
- settings.json にはコメントや独自のキーを書けません。

## 8. 資料の読み方

`docs/` は次のように分けています。上から順に読むことをおすすめします。

| フォルダ | 中身 | 状態 |
|---|---|---|
| `00_onboarding/` | この資料と、営業向けの資料（[onboarding_sales.md](onboarding_sales.md)） | — |
| [01_project/](../01_project/) | プロジェクトの背景・会議資料 | 企画書（ドラフト）あり。会議資料はまだありません |
| [specs/](../../specs/)（`docs/` の外） | 確定した仕様 | spec 001 が Approved |
| [02_design/](../02_design/) | 仕様の検討中の資料（検討メモと ADR）。**確定した仕様ではありません** | 検討メモ 9 件、ADR 20 件、バックログ 10 件 |
| [03_reference/](../03_reference/) | 製品ごとのマニュアル | 3 製品の原本の PDF と、TPC-Excel 一式あり。3 製品のマニュアルは全冊 Markdown 版あり（RTMC64 15 冊、SLM8000 19 冊、PLMC-M3EX 16 冊）。TPC-Excel 説明書も Markdown 版あり |
| `04_dev/` | コーディング規約などの開発ガイド | **未整備**（作る予定） |

### 01_project: プロジェクトの背景

| 文書 | 内容 |
|---|---|
| ★ [企画書](../01_project/proposal.md) | アプリの目的と背景（TPC ロギング、TPC-Excel の仕組みと制約）、ユースケース（TPC-Excel の 3 つの解析と進化点、新しい候補）、ユースケースを見つけて増やす進め方、開発の範囲（第 1 段階は RTMC64-EC）、リスク。体制・スケジュールは TBD です |

### specs: 確定した仕様とプロジェクトの原則

確定した仕様は、Spec Kit で機能ごとに `specs/NNN-機能名/` に作ります。置き方と確定の扱いは [specs/README.md](../../specs/README.md) にあります。

| 文書 | 内容 | 状態 |
|---|---|---|
| ★ [constitution.md](../../.specify/memory/constitution.md) | プロジェクト全体の原則です。I 実機の安全を最優先する、II TPC-Excel と計算結果をそろえる、III 取得・表示・解析を分け、追加しやすく作る、IV 記録したデータを欠けさせず、欠けたら隠さない、V 確定した仕様と確かめたユースケースだけを作る。技術的な制約（VS2026、.NET Framework 4.8 x64、WPF + MVVM など）もここにあります | v2.2.0（2026-11-19 制定、2026-11-30 改定） |
| ★ [spec 001: CSV を読み込んで TPC-Excel と同じ 3 つの解析を行う](../../specs/001-csv-analysis/spec.md) | 何を作るか（ユーザーストーリー 7 つ、要件、成功の基準） | **Approved**。Approved のあとの変更は ADR-014、016〜020 |
| [spec 001 の plan](../../specs/001-csv-analysis/plan.md) と [research](../../specs/001-csv-analysis/research.md)、[data-model](../../specs/001-csv-analysis/data-model.md)、[contracts/](../../specs/001-csv-analysis/contracts/)、[quickstart](../../specs/001-csv-analysis/quickstart.md) | どう作るか（部品の分け方、TPC-Excel と計算をそろえる細部、ファイルの形、画面の識別子、確かめ方） | — |
| [spec 001 の tasks](../../specs/001-csv-analysis/tasks.md) | 作業の一覧と進み具合 | User Story 4 まで済み |

Draft の仕様はありません。

### 02_design: 検討中の資料

**ここにあるのは確定した仕様ではありません。** 背景を知るために読み、実装の根拠には `specs/` を使ってください。書き方は [02_design/README.md](../02_design/README.md) にあります。

検討メモ（`discussions/`）:

| 文書 | 内容 |
|---|---|
| ★ [第 1 段階の範囲](../02_design/discussions/2026-11-19_phase1-scope.md) | 第 1 段階の範囲を決めた経緯と、spec 002 などで決める残りの論点 |
| [CSV の読み込み](../02_design/discussions/2026-11-30_csv-import.md) | 多列の CSV（セッティング PC の 64ch 形式）を読み込むか |
| [テストの進め方](../02_design/discussions/2026-11-30_test-strategy.md) | テストの段、道具、実機テストの扱い、グラフの部品 |
| [TPC-Excel の機能](../02_design/discussions/2026-11-30_tpcexcel-features.md) | TPC-Excel の機能の一覧と、計算の癖の扱い |
| [画面の並べ方](../02_design/discussions/2026-11-30_ui-layout.md) | 画面の案の比較、UI の技術と .NET の版 |
| [解析を先に選ぶ流れ](../02_design/discussions/2026-12-01_analysis-first-flow.md) | データと解析のどちらを先に選ぶか |
| [ビルドと配置](../02_design/discussions/2026-12-01_build-and-deployment.md) | 通信するときのアプリと通信ライブラリの置き方 |
| [制御周期の単位](../02_design/discussions/2026-12-01_control-cycle-unit.md) | 制御周期を μs でも入れるか |
| ★ [spec 001 を画面で確かめて気づいた点](../02_design/discussions/2026-12-01_spec001-mvp-review.md) | 人が画面で確かめた 34 の指摘と、その直し方。spec 003 に回した点もここにあります |

決定の記録（`decisions/` の ADR）:

| 文書 | 内容 |
|---|---|
| ★ [ADR-001](../02_design/decisions/ADR-001_phase1-scope.md) | 第 1 段階の機能範囲（RTMC64-EC だけ、spec を 001〜003 に分ける、リアルタイム表示は入れない） |
| [ADR-002](../02_design/decisions/ADR-002_tpcexcel-maintenance.md) | TPC-Excel の保守（Office 2024 で動かす修正）は別のリポジトリで行い、計算は変えない。基準は V11 |
| [ADR-003](../02_design/decisions/ADR-003_supported-versions.md) | 対応する製品ソフトウェアの版（開発時の最新版以降。RTMC64-EC は V310A、DLL 1.9.0.0 以降） |
| [ADR-004](../02_design/decisions/ADR-004_hardware-test.md) | 実機をつないだテストは、人が安全を確かめて許可したときだけ行う。軸の動作は人が別のツールで行い、テストからは送らない |
| [ADR-005](../02_design/decisions/ADR-005_e2e-mock-exe.md) | 通信ライブラリを呼ぶ部品を含まないモック専用の exe に限り、E2E テストで人の確認なしに起動してよい（constitution 2.0.0 の原則 I） |
| [ADR-006](../02_design/decisions/ADR-006_no-point-limit.md) | データの点数に上限を設けない（TPC-Excel の 32,000 点の制限を引き継がない） |
| [ADR-007](../02_design/decisions/ADR-007_vs2026-community.md) | 開発環境を Visual Studio 2026 Community に移す（constitution 2.1.0）。Community を使える条件を毎年確かめる |
| [ADR-008](../02_design/decisions/ADR-008_screen-layout.md) | 画面の並べ方は「1 つの解析 + 比べる」（案 E）。比べるときは目盛をそろえる。直線精度は軌跡と軸別直線精度を同時に見る（データの一覧、目盛の数値の入力と保存は、のちの ADR で置き換えた） |
| [ADR-009](../02_design/decisions/ADR-009_wpf-netfx48.md) | 画面は WPF（MVVM で、画面の動きは ViewModel に書いてテストする）、.NET Framework 4.8（x64）で作る。画面以外は .NET Standard 2.0（constitution 2.2.0） |
| [ADR-010](../02_design/decisions/ADR-010_multicolumn-csv-import.md) | CSV の読み込みを、仮想指令位置などを含む多列の CSV にも広げ、spec 001 に入れる。列は説明行から見分ける |
| [ADR-011](../02_design/decisions/ADR-011_spec001-tpcexcel-parity.md) | spec 001 で TPC-Excel から引き継ぐ範囲。印刷・画像保存は入れない。計算の癖のうち 2 つは直す。状態を 1 つのファイル（ZIP の中に JSON と CSV）に保存し、結果を CSV に書き出す |
| [ADR-012](../02_design/decisions/ADR-012_ui-language.md) | 画面の言語を日本語と英語の 2 つにし、spec 001 から入れる |
| [ADR-013](../02_design/decisions/ADR-013_test-tools.md) | 自動テストを 3 段（単体、ViewModel、E2E）に分ける。NUnit、FlaUI、画像の比較は少数に絞って自前で比べる |
| [ADR-014](../02_design/decisions/ADR-014_confirm-unsaved-on-exit.md) | 保存していない変更があるときは、アプリを閉じる前に確かめる。変更は解析ごとと作業全体に分けて数える |
| [ADR-015](../02_design/decisions/ADR-015_comm-library-deployment.md) | 通信するときは、アプリをパッケージのフォルダに置き、`rt64ecdrv.ini` を読み、64 ビット版の DLL を完全なパスで動的に読み込む。送信はロギングのコマンドの許可リストのクラス 1 つに集める（原則 I） |
| [ADR-016](../02_design/decisions/ADR-016_analysis-first-flow.md) | 解析を先に選んで空のタブを作り、そのタブにデータを読み込む（TPC-Excel と同じ順）。左のデータの一覧はなくす |
| [ADR-017](../02_design/decisions/ADR-017_control-cycle-unit.md) | 制御周期は ms と μs のどちらでも入れられる。中の値と出力は ms のまま |
| [ADR-018](../02_design/decisions/ADR-018_compare-across-tabs.md) | 比べる相手は同じ解析のほかのタブから選ぶ。横軸のずらし量と、直線精度の「範囲の中の番号」で起点を合わせる（表示だけ） |
| [ADR-019](../02_design/decisions/ADR-019_scale-by-mouse-and-deviation-scale.md) | 目盛はマウスで動かす（数値の入力と保存した目盛はなくす）。偏差スケールは解析の設定の並びに置き、初期値は半径 ÷ 1000、「データに合わせる」で収まる最小の値 |
| [ADR-020](../02_design/decisions/ADR-020_maximize-chart-and-band-layout.md) | 複数のグラフを出す解析で、グラフの隅のボタンで 1 つだけを広く出す。帯の項目が増えたときの整理の方針（作るのは spec 003） |

| 文書 | 内容 |
|---|---|
| [backlog.md](../02_design/backlog.md) | 今は入れないが、将来入れたい機能の候補（B-001〜B-010。リアルタイム表示、RTMC64-M3・SLM8000・PLMC-M3EX への対応、条件の自動の記録、AI と連携したレポート、ini の情報を使う機能、グラフの上で線をずらす操作、帯の整理など） |

### 03_reference: 製品ごとのマニュアル

マニュアルは製品ごとのフォルダに分けています。どの製品も、原本を `source/` に、変換したものを `converted/` に置きます。

| フォルダ | 製品 | 状態 |
|---|---|---|
| [rtmc64/](../03_reference/rtmc64/) | RTMC64-M3 / RTMC64-EC | 原本 PDF と Markdown 版（全 15 冊）、ソフトウェアパッケージの説明（[sdk.md](../03_reference/rtmc64/sdk.md)）、セッティング PC で取った TPC ロギングの CSV の見本 5 つ（[source/tpc-logging/](../03_reference/rtmc64/source/tpc-logging/)） |
| [plmcm3ex/](../03_reference/plmcm3ex/) | PLMC-M3EX | 原本 PDF と Markdown 版（全 16 冊）、ソフトウェアパッケージの説明（[sdk.md](../03_reference/plmcm3ex/sdk.md)） |
| [slm8000/](../03_reference/slm8000/) | SLM8000 | 原本 PDF と Markdown 版（全 19 冊）、ソフトウェアパッケージの説明（[sdk.md](../03_reference/slm8000/sdk.md)） |
| [tpcexcel/](../03_reference/tpcexcel/) | TPC-Excel（解析ツール） | 原本（説明書 PDF、Excel 本体、サンプル CSV、V11 の正解値）と、取り出した VBA ソース |

3 製品とも、マニュアルの種類がそろっています。「ユーザーズマニュアル」「セッティング PC」「ROMSW 設定ソフト」「通信ライブラリ」「送受信データ」「テクノコード変換ライブラリ」「G コード変換ライブラリ」は、どの製品にもあります。製品ごとの違いを調べるときは、同じ種類のマニュアルどうしを見比べてください。

#### rtmc64: RTMC64 のマニュアル

原本の PDF は [source/](../03_reference/rtmc64/source/) にあります。Markdown に変換したものは [converted/](../03_reference/rtmc64/converted/) にあります。★ はアプリを作るために最初に読むものです。

| 番号 | 名前 | 内容 | Markdown 版 |
|---|---|---|---|
| ★ TB00-1043 | 通信ライブラリ リファレンスマニュアル | アプリから RTMC64 と通信する DLL の関数仕様です（InitCommProc、SendData、ReceiveData など） | [あり](../03_reference/rtmc64/converted/TB00-1043.md) |
| ★ TB00-1044 | 送受信データ マニュアル | 通信でやり取りするデータ（パラメータ、ステータス、入出力状態、TPC ロギングのコマンドなど）の形式です | [あり](../03_reference/rtmc64/converted/TB00-1044.md) |
| ★ TB00-1041 | セッティング PC マニュアル | 設定用 PC ソフトの使い方です。TPC ロギングの画面（5-2-8-2）があります | [あり](../03_reference/rtmc64/converted/TB00-1041.md) |
| TB00-1040 | ユーザーズマニュアル | RTMC64 全体の説明です。下の表のように、編や章ごとに PDF が分かれています | あり（下の表） |
| TB00-1042 | ROMSW 設定ソフト マニュアル | ユーザー設定パラメータ（ROMSW）を設定するソフトです。RTMC64-EC では、EtherCAT の通信周期は ROMSW ではなく EtherCAT のマスタースタックの設定で変えます（6-1-1-5） | [あり](../03_reference/rtmc64/converted/TB00-1042.md) |
| TB00-1045 | テクノコード変換ライブラリ リファレンスマニュアル | 運転プログラム（テクノコード）を変換するライブラリです。第 1 段階では使いません | [あり](../03_reference/rtmc64/converted/TB00-1045.md) |
| TB00-1046 | G コード変換ライブラリ リファレンスマニュアル | G コードの運転プログラムを変換するライブラリです。第 1 段階では使いません | [あり](../03_reference/rtmc64/converted/TB00-1046.md) |

ユーザーズマニュアル（TB00-1040）の内訳です。原本は [source/TB00-1040-V13/](../03_reference/rtmc64/source/TB00-1040-V13/) にあります（Ver.1.3）。

| ファイル | 内容 | Markdown 版 |
|---|---|---|
| TB00-1040 | 表紙と全体の目次 | [あり](../03_reference/rtmc64/converted/TB00-1040.md) |
| TB00-1040A | Ⅰ 導入編。インストールから、モータ単体での運転・調整までの手順です。初めての方はここで全体像をつかめます | [あり](../03_reference/rtmc64/converted/TB00-1040A.md) |
| TB00-1040D | Ⅱ 機能編 1～3 章（機能概要、入出力機能、動作モード） | [あり](../03_reference/rtmc64/converted/TB00-1040D.md) |
| TB00-1040E | Ⅱ 機能編 4～5 章（INtime ユーザ制御ソフトとのインターフェース、サーボ制御）。5-17-5 にモーションアナライザでの真円精度解析の例があります | [あり](../03_reference/rtmc64/converted/TB00-1040E.md) |
| TB00-1040F | Ⅱ 機能編 6～7 章（運転プログラムの処理と各種運転方法、運転プログラム詳細。ステータスのビットの割り当てもここにあります） | [あり](../03_reference/rtmc64/converted/TB00-1040F.md) |
| TB00-1040H | Ⅲ 試運転・調整編 | [あり](../03_reference/rtmc64/converted/TB00-1040H.md) |
| ★ TB00-1040I | Ⅲ 試運転・調整編 7-11～7-14（サーボ系の調整、**TPC による精度チェック**、現地でのサーボ立ち上げ手順例） | [あり](../03_reference/rtmc64/converted/TB00-1040I.md) |
| TB00-1040J | メンテナンス編 | [あり](../03_reference/rtmc64/converted/TB00-1040J.md) |
| TB00-1040K | 改版履歴 | [あり](../03_reference/rtmc64/converted/TB00-1040K.md) |

ソフトウェアパッケージ（通信ライブラリの本体、C# の宣言、サンプル）を調べて分かったこと（TPC ロギングのコマンドの値、データの大きさ、読み出しの流れ、DLL の置き方、通信設定ファイル `rt64ecdrv.ini`、版の番号の付け方、セッティング PC の CSV の形など）は、★ [sdk.md](../03_reference/rtmc64/sdk.md) にまとめています。パッケージの中身そのものは Git に入っていません（[3 章](#3-開発環境のセットアップ)）。

#### plmcm3ex: PLMC-M3EX のマニュアル

原本の PDF は [source/](../03_reference/plmcm3ex/source/) にあります。すべて Markdown に変換して [converted/](../03_reference/plmcm3ex/converted/) に置いています。★ は、RTMC64-EC との違いを確かめるために最初に読むものです。

ソフトウェアパッケージ（V2.4.0A）を調べて分かったことは、★ [sdk.md](../03_reference/plmcm3ex/sdk.md) にまとめています。TPC ロギングで記録できるもの（64ch がなく 2ch だけ）、制御周期の取得（`plm3exdrv.ini`）、FA-M3R のパソコンリンク経由のつなぎ方、RTMC64-EC・SLM8000 との違いの表などです。

| 番号 | 名前 | 内容 | Markdown 版 |
|---|---|---|---|
| ★ TB00-0983 | 通信ライブラリ リファレンスマニュアル（PLM3EX-COMNT） | アプリから PLMC-M3EX と通信する DLL の関数仕様です。FA-M3R のパソコンリンク経由の接続の設定と、バイトの並びの変換（`DatEndianChange`）もここにあります | [あり](../03_reference/plmcm3ex/converted/TB00-0983.md) |
| ★ TB00-0984 | 送受信データ説明書 | 通信でやり取りするデータの形式です。TPC ロギングのコマンドは 4-1-15、4-1-16、4-1-23 と 4-2-41、4-2-51、4-2-55 にあります | [あり](../03_reference/plmcm3ex/converted/TB00-0984.md) |
| TB00-0981 | セッティング PC マニュアル | 設定用 PC ソフトの使い方です。TPC ロギング画面（5-2-8-2）と制御周期モニタ（5-2-8-8）があります | [あり](../03_reference/plmcm3ex/converted/TB00-0981.md) |
| TB00-0982 | ROMSW 設定ソフト ユーザーズマニュアル | ユーザー設定パラメータ（ROMSW）を設定するソフトです。サーボ制御周期の設定（4-1-1）があります | [あり](../03_reference/plmcm3ex/converted/TB00-0982.md) |
| TB00-0980 | ユーザーズマニュアル（導入編・ハードウェア編・機能編・試運転・調整編・メンテナンス編など） | PLMC-M3EX 全体の説明です。下の表のように、編や章ごとに PDF が分かれています | あり（下の表） |
| TB00-0985 | テクノコード仕様テキストプログラム変換ライブラリ（PLM3EX-TCNV） | テクノコードの運転プログラムを変換するライブラリです | [あり](../03_reference/plmcm3ex/converted/TB00-0985.md) |
| TB00-0986 | G コード仕様テキストプログラム変換ライブラリ（PLM3EX-GCNV） | G コードの運転プログラムを変換するライブラリです | [あり](../03_reference/plmcm3ex/converted/TB00-0986.md) |

ユーザーズマニュアル（TB00-0980）の内訳です。原本は [source/TB00-0980/](../03_reference/plmcm3ex/source/TB00-0980/) にあります。

| ファイル | 内容 | Markdown 版 |
|---|---|---|
| TB00-0980 | 表紙と全体の目次、用語の説明 | [あり](../03_reference/plmcm3ex/converted/TB00-0980.md) |
| TB00-0980A | Ⅰ 導入編。インストールから、モータ単体での運転までの手順です。初めての方はここで全体像をつかめます | [あり](../03_reference/plmcm3ex/converted/TB00-0980A.md) |
| TB00-0980B | Ⅱ ハードウェア編 | [あり](../03_reference/plmcm3ex/converted/TB00-0980B.md) |
| TB00-0980D | Ⅲ 機能編 1～3 章（機能概要など） | [あり](../03_reference/plmcm3ex/converted/TB00-0980D.md) |
| TB00-0980E | Ⅲ 機能編 4～5 章（FA-M3 とのインターフェース、サーボ制御）。4-1 に FA-M3 の特殊モジュールレジスタの割り当てがあります | [あり](../03_reference/plmcm3ex/converted/TB00-0980E.md) |
| TB00-0980F | Ⅲ 機能編 6～7 章（運転プログラムの処理と各種運転方法、運転プログラム詳細。ステータスのビットの割り当ても 7-3 にあります） | [あり](../03_reference/plmcm3ex/converted/TB00-0980F.md) |
| TB00-0980H | Ⅳ 試運転・調整編 | [あり](../03_reference/plmcm3ex/converted/TB00-0980H.md) |
| ★ TB00-0980I | Ⅳ 試運転・調整編 7-12～7-15（サーボ系の調整、**TPC による精度チェック**） | [あり](../03_reference/plmcm3ex/converted/TB00-0980I.md) |
| TB00-0980J | Ⅴ メンテナンス編 | [あり](../03_reference/plmcm3ex/converted/TB00-0980J.md) |
| TB00-0980K | 改版履歴 | [あり](../03_reference/plmcm3ex/converted/TB00-0980K.md) |

#### slm8000: SLM8000 のマニュアル

原本の PDF は [source/](../03_reference/slm8000/source/) にあります。すべて Markdown に変換して [converted/](../03_reference/slm8000/converted/) に置いています。★ は、RTMC64-EC との違いを確かめるために最初に読むものです。

| 番号 | 名前 | 内容 | Markdown 版 |
|---|---|---|---|
| ★ TB00-1133 | 通信ライブラリ リファレンスマニュアル | アプリから SLM8000 と通信する DLL の関数仕様です。接続の設定（イーサネット／RS-232C）もここにあります | [あり](../03_reference/slm8000/converted/TB00-1133.md) |
| ★ TB00-1134 | 送受信データ マニュアル | 通信でやり取りするデータの形式です。TPC ロギングのコマンドは 4-1-24～4-1-27 と 4-2-58～4-2-60 にあります | [あり](../03_reference/slm8000/converted/TB00-1134.md) |
| TB00-1131 | セッティング PC マニュアル | 設定用 PC ソフトの使い方です。TPC ロギング画面（4-2-8-2）と制御周期モニタ（4-2-8-8）があります | [あり](../03_reference/slm8000/converted/TB00-1131.md) |
| TB00-1132 | ROMSW 設定ソフト マニュアル | ユーザー設定パラメータ（ROMSW）を設定するソフトです。サーボ制御周期の設定（6-1-1）があります | [あり](../03_reference/slm8000/converted/TB00-1132.md) |
| TB00-1130 | ユーザーズマニュアル（導入編・ハードウェア編・機能編・実機試運転・調整編・メンテナンス編など） | SLM8000 全体の説明です。下の表のように、編や章ごとに PDF が分かれています | あり（下の表） |
| TB00-1135 | テクノコード変換ライブラリ リファレンスマニュアル | テクノコードの運転プログラムを変換するライブラリです | [あり](../03_reference/slm8000/converted/TB00-1135.md) |
| TB00-1136 | G コード変換ライブラリ リファレンスマニュアル | G コードの運転プログラムを変換するライブラリです | [あり](../03_reference/slm8000/converted/TB00-1136.md) |
| TB00-1189 | テキストコマンド通信仕様 | テキストのコマンドで SLM8000 と通信する方法です（SLM8000 だけにあります） | [あり](../03_reference/slm8000/converted/TB00-1189.md) |
| TB00-1216 | イーサネット通信仕様 | イーサネットで SLM8000 と通信する方法です（SLM8000 だけにあります） | [あり](../03_reference/slm8000/converted/TB00-1216.md) |

ユーザーズマニュアル（TB00-1130）の内訳です。原本は [source/TB00-1130/](../03_reference/slm8000/source/TB00-1130/) にあります。

| ファイル | 内容 | Markdown 版 |
|---|---|---|
| TB00-1130 | 表紙と全体の目次 | [あり](../03_reference/slm8000/converted/TB00-1130.md) |
| TB00-1130A | Ⅰ 導入編。インストールから、モータ単体での運転までの手順です。初めての方はここで全体像をつかめます | [あり](../03_reference/slm8000/converted/TB00-1130A.md) |
| TB00-1130B | Ⅱ ハードウェア編 1～2 章（電源仕様、寸法、設置上の注意など） | [あり](../03_reference/slm8000/converted/TB00-1130B.md) |
| TB00-1130C | Ⅱ ハードウェア編 3 章以降（AS710 コントローラボードのコネクタ、入出力の電気的仕様、接続図、起動・停止のシーケンス） | [あり](../03_reference/slm8000/converted/TB00-1130C.md) |
| TB00-1130D | Ⅲ 機能編 1～3 章（機能概要など） | [あり](../03_reference/slm8000/converted/TB00-1130D.md) |
| TB00-1130E | Ⅲ 機能編 4 章（サーボ制御） | [あり](../03_reference/slm8000/converted/TB00-1130E.md) |
| TB00-1130F | Ⅲ 機能編 5～6 章（運転プログラムの処理と各種運転方法、運転プログラム詳細。マクロ変数でのステータスのビットの割り当てもあります） | [あり](../03_reference/slm8000/converted/TB00-1130F.md) |
| TB00-1130G | Ⅲ 機能編 7～8 章（機械操作パネル、サーボパラメータ、原点復帰） | [あり](../03_reference/slm8000/converted/TB00-1130G.md) |
| ★ TB00-1130H | Ⅳ 実機試運転・調整編（**TPC による精度チェック**を含む） | [あり](../03_reference/slm8000/converted/TB00-1130H.md) |
| TB00-1130J | Ⅴ メンテナンス編（エラーコードの一覧を含む） | [あり](../03_reference/slm8000/converted/TB00-1130J.md) |
| TB00-1130K | 改版履歴 | [あり](../03_reference/slm8000/converted/TB00-1130K.md) |

ソフトウェアパッケージ（V2.8.0A）を調べて分かったことは、★ [sdk.md](../03_reference/slm8000/sdk.md) にまとめています。TPC ロギングの値、制御周期の読み方（設定値は `slm8000drv.ini`、`DAT_CYCLETIME` は実際の周期）、RTMC64-EC との違いの表などです。

#### tpcexcel: TPC-Excel（このアプリの前身）

原本は [source/](../03_reference/tpcexcel/source/) に、取り出した VBA ソースと説明書の Markdown 版は [converted/](../03_reference/tpcexcel/converted/) にあります。解析の計算を作り直すときは、TPC-Excel と結果が一致するよう、VBA の計算式とサンプルデータで確かめてください（constitution 原則 II）。計算の根拠は、説明書ではなく VBA のソースです。

TPC-Excel を新しい Excel（Office 2024）で動かすための修正は、別のリポジトリで行います（[ADR-002](../02_design/decisions/ADR-002_tpcexcel-maintenance.md)）。修正が終わった版 V10 と、そのボタンの不具合などを直した V11 を、このフォルダに追加しました。**今後の作業の基準は V11 です**。解析の計算は V003 と同じことを確かめてあります（[converted/README.md](../03_reference/tpcexcel/converted/README.md)「V003 から V10 で変わったところ」「V10 から V11 で変わったところ」）。V11 は、1 行目に説明行が付く新しい CSV も読めます。アプリも同じ形の CSV を読めます（spec 001）。

| ファイル | 内容 |
|---|---|
| ★ TB04-1478-V11.pdf（[Markdown 版](../03_reference/tpcexcel/converted/TB04-1478-V11.md)） | TPC-Excel 説明書 Ver1.1（2011 年）。TPC ロギングの原理、CSV の形式、3 つの解析の内容と操作方法です。Markdown 版は本文の語順が崩れている箇所があるので、画面の吹き出しの文は図の書き起こし（「図の内容」）を読んでください |
| Tpc-Excel_V16A/TPC-Excel.xlt | TPC-Excel 本体（Excel 2000/2003 向け） |
| Tpc-Excel2010_V003/TPC-Excel2010_V003.xltm | TPC-Excel 本体（Excel 2010 向け）。解析の計算は V16A と同じです |
| Tpc-Excel2024_V10/TPC-Excel2024_V10.xltm | TPC-Excel 本体（Office 2024 向け）。V003 を Office 2024 で動くように直した版です。解析の計算は V003 と同じです |
| ★ Tpc-Excel2024_V11/TPC-Excel2024_V11.xltm | TPC-Excel 本体（Office 2024 向け）。V10 のボタンの不具合を直し、説明行付きの CSV を読めるようにした版で、今後の作業の基準です。解析の計算は V10 と同じです |
| Tpc-Excel_V16A/sampl-data/ | サンプルデータです。サーボ応答精度用 3 つ（servosmpl1〜3.csv）、真円精度用 2 つ（cirsmpl1〜2.csv） |
| ★ Tpc-Excel2024_V11/sampl-data/ | V16A の 5 つに、直線精度用 2 つ（linsmpl1〜2.csv。1 行目に説明行が付く新しい形式）を加えたサンプルデータです |
| ★ Tpc-Excel2024_V11/expected/ | V11 で 7 つのサンプルを解析した「測定結果」シートの値です。spec 001 の自動テストの正解値に使っています。入力値と出し方は [v11-expected-values.md](../03_reference/tpcexcel/v11-expected-values.md) にあります |
| ★ [converted/README.md](../03_reference/tpcexcel/converted/README.md) | 取り出した VBA ソースの説明です。どの解析の計算がどのモジュールにあるかの一覧があります |

## 9. 困ったときは

問い合わせ先（プロジェクトの担当者、装置の担当者、メーカーの窓口）は **未整備** です。

<!-- ここより下は手で書き足してかまいません -->
