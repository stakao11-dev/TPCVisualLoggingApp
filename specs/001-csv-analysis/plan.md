# Implementation Plan: CSV を読み込んで TPC-Excel と同じ 3 つの解析を行う

**Branch**: `001-csv-analysis` | **Date**: 2026-12-01 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/001-csv-analysis/spec.md`

**Note**: This template is filled in by the `/speckit-plan` command; its definition describes the execution workflow.

## Summary

TPC ロギングの CSV（TPC-Excel 形式の 2 列と、セッティング PC の多列）を読み込み、TPC-Excel から引き継ぐ 3 つの解析（サーボ応答精度、真円精度、直線精度）を、TPC-Excel V11 と同じ計算で行う WPF のアプリを作る。2 つのデータを同じ目盛で並べる・重ねる比べ方、目盛のマウス操作（ADR-019）、1 つのグラフを広く出す切り替え（ADR-020）、状態のファイル（作業全体と解析ごと）、結果の CSV、日本語と英語の画面を持つ。コントローラとは通信しない。

作りの方針:

- 計算、データ、保存、ViewModel、グラフの描画の指示を .NET Standard 2.0 の部品に分け、WPF の exe は画面だけにする（constitution「技術的な制約」、原則 III）。
- 計算は V11 の VBA の式の形、丸め方、範囲の決め方まで写し、V11 の正解値と自動テストで比べる（原則 II。[research.md](research.md) R1）。
- グラフは ScottPlot 5。ViewModel はグラフの部品に依存しない「グラフのモデル」を作り、テストはそれを比べる（R2、R14、ADR-013）。

## Technical Context

**Language/Version**: C#（`LangVersion` は latest）。アプリは .NET Framework 4.8、x64。画面以外の部品は .NET Standard 2.0（constitution、ADR-009）

**Primary Dependencies**: ScottPlot 5（`ScottPlot`、`ScottPlot.WPF`。5.1.59 を確かめた）、WPF UI 4.3.0、CommunityToolkit.Mvvm 8.4.2、System.Text.Json、System.Text.Encoding.CodePages。ZIP は標準の `System.IO.Compression`（[research.md](research.md) R2〜R7）

**Storage**: ファイルだけ。状態のファイル（`.tpcvw`、`.tpcva`。中身は ZIP + JSON + CSV）、結果の CSV、PC の設定（`%LOCALAPPDATA%\TPCVisualLoggingApp\`）（[contracts/](contracts/)）

**Testing**: NUnit（5.0.0、NUnit3TestAdapter 6.3.1、Microsoft.NET.Test.Sdk 18.12.0 を確かめた）、FlaUI（UIA3）、自前の画像の比較。テストのプロジェクトは .NET Framework 4.8、x64（ADR-013）

**Target Platform**: Windows 10 / 11（x64）、.NET Framework 4.8。インターネットにつながらなくても動く

**Project Type**: デスクトップアプリ（WPF、MVVM）

**Performance Goals**: 1 系列 100 万点で、読み込み 10 秒以内、目盛を変えたときの描き直し 1 秒以内（SC-005。目安の基準で、テストで大きく離れたら目標を見直す）

**Constraints**: 警告はエラーとして扱い（`TreatWarningsAsErrors`）、null 許容の参照型を有効にする（`Nullable`。.NET Standard 2.0 で足りない属性は内部に定義する）。点数の上限なし（ADR-006）。読み込みと計算は画面とは別のスレッドで、進み具合を出し、取り消せる。ファイルに書く数値は地域の設定によらない（FR-048）。コントローラと通信しない（FR-049）

**Scale/Scope**: 解析 3 つ、画面は主の窓 1 つ（中央に解析のタブ、右に設定と目盛の帯。ADR-008。解析を先に選び、タブにデータを読み込む。ADR-016）と、いくつかのダイアログ。機能の要求 53 項目（FR-001〜049 に FR-016a、031a、034a、034b、039a を加え、取り下げた FR-037 を除く）

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| 原則・制約 | この plan での扱い | 判定 |
|---|---|---|
| **I. 実機の安全** | spec 001 は通信しない（FR-049）。通信ライブラリも取得の部品も参照しない。E2E で起動するのは、ADR-005 の条件を満たすモック専用の exe（`E2E` の構成、`artifacts/e2e/`、`AssemblyMetadata` の印、起動前の確認、画面の常時表示）だけ（R12）。通常の exe の起動は人が行う（[quickstart.md](quickstart.md)） | 合格 |
| **II. TPC-Excel と計算をそろえる** | V11 の VBA と同じ式の形・丸め・範囲の決め方（R1）。7 つのサンプルを V11 の正解値と自動テストで比べる。許容する誤差は spec の SC-001（仮の値）で始め、測ってから解析ごとに確定する（spec の変更なので ADR が先）。2 列の CSV を読める（FR-001）。直した癖 A・B と点数の上限は、spec と画面の両方に示す（FR-044、R19） | 合格 |
| **III. 取得・表示・解析を分ける** | データ（`Data`）、保存（`Persistence`）、解析（`Analysis`）、ViewModel、描画（`Plotting`）、画面（`App`）を別の部品にする。データを作る入口は `IDatasetSource` で、ViewModel は CSV の読み込みの型を直接使わない（spec 002 の取得も同じ入口から加える）。解析は画面に依存しない純粋な計算で、単体テストで確かめる。新しい解析は `IAnalysisModule` と `[AnalysisView]` で、既存のクラスを書き換えずに足せる（[contracts/analysis-module.md](contracts/analysis-module.md)）。取得の部品は spec 002 で、解析は `AnalysisInput`（列の値）だけを受け取るので製品を意識しない | 合格 |
| **IV. 欠けを隠さない** | 値が欠けた CSV は読み込まず、行と列を知らせる（FR-009）。補ったり捨てたりしない。ロギングのバッファの監視は spec 002 | 合格 |
| **V. 確定した仕様だけを作る** | spec 001（Approved）と constitution だけを根拠にする。spec になかったもの（アプリを閉じるときの保存の確認）は、ADR-014 を書いて spec を直した（FR-039a）うえで入れる（R18） | 合格 |
| 技術的な制約 | VS2026 と `scripts/build.ps1`、.NET Framework 4.8 x64、WPF + MVVM、画面以外は .NET Standard 2.0、部品は .NET Framework 4.8 か .NET Standard 2.0 に対応、Excel 不要。原本の資料は書き換えない（テストはその場所から読む。R15） | 合格 |
| 開発の進め方 | 解析の計算とデータの欠けの扱いに自動テストを付ける。日本語 1 行のコミットメッセージ | 合格 |

**Phase 1 の設計の後の確認**: data-model と contracts を書いたあとも、上の判定は変わらない。.NET Standard 2.0 にできない部品は `App`（WPF）と、テストの 2 つ（.NET Framework 4.8 で動かすため）だけ。`Plotting` は ScottPlot の本体（.NET Standard 2.0）だけを参照し、WPF に依存しない。

## Project Structure

### Documentation (this feature)

```text
specs/001-csv-analysis/
├── plan.md              # This file (/speckit-plan command output)
├── research.md          # Phase 0 output (/speckit-plan command)
├── data-model.md        # Phase 1 output (/speckit-plan command)
├── quickstart.md        # Phase 1 output (/speckit-plan command)
├── contracts/           # Phase 1 output (/speckit-plan command)
│   ├── state-file.md        # 状態のファイル（.tpcvw / .tpcva）
│   ├── data-csv.md          # 読み込む CSV と、アプリが書くデータの CSV
│   ├── result-csv.md        # 解析の結果の CSV
│   ├── analysis-module.md   # 解析を足すときのインターフェイス
│   ├── user-settings.md     # PC に持つ設定（画面の言語）
│   └── ui-automation.md     # E2E のための AutomationId
├── checklists/
│   └── requirements.md
└── tasks.md             # Phase 2 output (/speckit-tasks command - NOT created by /speckit-plan)
```

### Source Code (repository root)

```text
src/
├── TPCVisualLoggingApp.slnx                 # ソリューション（scripts/build.ps1 が探す。1 つだけ置く）
├── TpcVisualLogging.Data/                   # .NET Standard 2.0。データの保持と CSV の読み込み
│   ├── IDatasetSource.cs                    # データを作る入口（spec 002 の取得も同じ入口から加える。原則 III）
│   ├── Dataset.cs, Column.cs, ColumnRole.cs
│   ├── ItemNameTable.cs                     # 項目名の日本語・英語の対応表（contracts/data-csv.md）
│   └── Csv/                                 # CsvImporter（説明行の判定、形式の見分け、検査）、DataCsvWriter
├── TpcVisualLogging.Analysis/               # .NET Standard 2.0。純粋な計算（原則 III）
│   ├── Common/                              # IAnalysisCalculator、AnalysisInput、ParityNotes、VbaMath（Mod の丸め）
│   ├── ServoResponse/
│   ├── Circularity/
│   └── Linearity/
├── TpcVisualLogging.Persistence/            # .NET Standard 2.0。状態のファイル、結果の CSV、PC の設定
│   ├── StateFile/                           # manifest、session、ZIP の読み書き、版の扱い
│   ├── ResultCsv/
│   └── UserSettings/
├── TpcVisualLogging.Localization/           # .NET Standard 2.0。Strings.resx（英語）、Strings.ja.resx
├── TpcVisualLogging.ViewModels/             # .NET Standard 2.0。CommunityToolkit.Mvvm
│   ├── Shell/                               # MainViewModel、最初の画面、メニュー、言語の設定（データの一覧は ADR-016 でなくした）
│   ├── Hosting/                             # AnalysisHostViewModel（タブ、比べる、目盛の共有）、IAnalysisModule、AnalysisViewModelBase
│   ├── Charts/                              # グラフのモデル（R14）
│   ├── Scales/                              # ScaleState
│   └── Analyses/                            # ServoResponse/、Circularity/、Linearity/ の ViewModel とモジュール
├── TpcVisualLogging.Plotting/               # .NET Standard 2.0。グラフのモデル → ScottPlot の Plot（画面を出さずに PNG にも描ける）
└── TpcVisualLogging.App/                    # .NET Framework 4.8、x64、WPF。exe の名前は TPCVisualLoggingApp.exe
    ├── App.xaml, MainWindow.xaml            # WPF UI の FluentWindow
    ├── Composition/                         # 起動時の組み立て（モジュールと [AnalysisView] の登録、言語の設定）
    ├── Views/                               # 最初の画面、帯、ダイアログ
    └── Analyses/                            # 解析ごとの画面（[AnalysisView]）

tests/
├── TpcVisualLogging.UnitTests/              # .NET Framework 4.8、x64、NUnit。段 1・2
│   ├── Data/, Analysis/, Persistence/, ViewModels/, Plotting/, Localization/
│   ├── Parity/                              # V11 の正解値との比較（docs/03_reference から直接読む。R15）
│   ├── TestData/                            # 作ったデータ（欠けのある CSV、軸の上の点など）
│   └── Baselines/                           # 正解の画像（R16）
└── TpcVisualLogging.E2ETests/               # .NET Framework 4.8、x64、NUnit + FlaUI。段 3。モック専用の exe だけを起動（R12）

artifacts/e2e/                               # E2E の構成の出力先（.gitignore に入れる）
```

**Structure Decision**: デスクトップアプリ 1 つを、画面以外の .NET Standard 2.0 の部品 6 つと、WPF の exe 1 つに分ける。分け方は constitution 原則 III（取得・保持・表示・解析を分ける）と「技術的な制約」（画面以外は .NET Standard 2.0）に合わせた。取得の部品（spec 002）は、のちに `TpcVisualLogging.Acquisition.*` として加える。テストは、画面を出さない段 1・2 を 1 つのプロジェクトに、exe を起動する段 3 を別のプロジェクトにまとめる（ADR-013）。

## Complexity Tracking

> **Fill ONLY if Constitution Check has violations that must be justified**

Constitution Check に違反はない。部品の数（画面以外に 6 つ）は原則 III と「技術的な制約」から来るもので、違反ではないが、理由を残しておく。

| 判断 | 理由 | より簡単な案を採らなかった理由 |
|---|---|---|
| `Localization` を独立した部品にする | ViewModel と画面（XAML）の両方から同じ文字列を使う | ViewModels に置くと、画面が ViewModels の内部の resx に依存し、言語のテスト（SC-007）も分けにくい |
| `Plotting` を独立した部品にする | 画面を出さずに PNG に描いて画像を比べる（ADR-013）。グラフの部品への依存を 1 か所に閉じ込める | App に置くと、画像の比較のテストが WPF の画面を必要とする |

## 未決事項（ユーザーに確かめること）

- ~~**アプリを閉じるときの保存の確認**（R18）~~ → 入れる（[ADR-014](../../docs/02_design/decisions/ADR-014_confirm-unsaved-on-exit.md)）。spec の FR-039a、data-model（保存していない変更の印を解析ごとと作業全体に分けた）、contracts/ui-automation.md（確認の画面）に反映した。
- **許容する誤差の確定**: 実装して測ったあとで、解析ごとの値を spec に書く（spec の変更なので ADR が先）。
