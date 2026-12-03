# Contract: 解析を足すときのインターフェイス

constitution 原則 III（新しい解析は、既存の解析や取得・表示の部品を書き換えずに追加できる）、[research.md](../research.md) R13、R14。

インターフェイスの名前と形は案。`/speckit-tasks` 以降で変えてよいが、「足すときに既存のクラスを書き換えない」ことは守る。

## 3 つの層

| 層 | 部品 | 中身 | 依存してよいもの |
|---|---|---|---|
| 計算 | `TpcVisualLogging.Analysis` | 解析の設定と列の値から結果を求める純粋な計算 | `Data` だけ |
| ViewModel | `TpcVisualLogging.ViewModels` | 解析の設定の入力欄、「解析」、結果からグラフのモデルを作る | `Data`、`Analysis`、`Persistence`、`Localization` |
| 画面 | `TpcVisualLogging.App` | 解析の画面（XAML）。グラフのモデルを `Plotting` で描く | すべて |

## 計算の層

```csharp
public interface IAnalysisCalculator<TSettings, TResult>
{
    // 設定を検査する。誤りがあれば理由の一覧（空なら通る）
    IReadOnlyList<SettingsError> Validate(TSettings settings, AnalysisInput input);
    // 計算する。同じ入力なら同じ結果。取り消せる
    TResult Calculate(TSettings settings, AnalysisInput input, CancellationToken ct);
}
```

- `AnalysisInput` は、選んだ列の値（`double[]`）と点の数。Dataset そのものは渡さない（取得の部品や製品を意識しない。原則 III）。
- 結果には `ParityNotes`（TPC-Excel との違い。FR-044）を含める。

## ViewModel の層

```csharp
public interface IAnalysisModule
{
    string Id { get; }                       // "ServoResponse" など。状態のファイルの kind
    string DisplayNameKey { get; }           // Localization のキー
    int Order { get; }                       // メニューに並べる順
    ColumnRequirement Columns { get; }       // 必要な列（名前と、自動で選ぶ規則）
    AnalysisViewModelBase CreateViewModel(AnalysisContext context);
    // 状態のファイルとの読み書き（session.json の inputSettings / appliedSettings / scale）
    JsonElement SaveSettings(AnalysisViewModelBase vm);
    void LoadSettings(AnalysisViewModelBase vm, JsonElement settings);
}
```

- `AnalysisViewModelBase` は、どの解析にも共通の動き（入力欄と計算に使った値の 2 つの設定、「解析」の実行と取り消し、入力欄が違うことの印、グラフのモデル、目盛、比べるときの主と相手）を持つ。解析ごとの ViewModel はこれを継ぐ。
- 「並べる」は、親（`AnalysisHostViewModel`）が同じモジュールの ViewModel を 2 つ作り、`ScaleState` を共有させる。解析ごとに作らない（ADR-008）。
- 「重ねる」は、解析ごとの ViewModel が 2 つのデータのグラフのモデルを作る。重ねられない条件（真円精度の半径が違う）は、`CanOverlay(primary, secondary, out reason)` で親に伝える。

## 画面の層

```csharp
[AnalysisView(typeof(CircularityViewModel), AnalysisViewPart.Charts)]
public partial class CircularityChartsView : UserControl { }

[AnalysisView(typeof(CircularityViewModel), AnalysisViewPart.Settings)]
public partial class CircularitySettingsView : UserControl { }

[AnalysisView(typeof(LinearityViewModel), AnalysisViewPart.Display)]
public partial class LinearityDisplayView : UserControl { }
```

- 解析の画面は、4 つの部品に分ける（US3 で決めた。比べるときに組み立て直すため。「表示」は ADR-019 で足した）。
  - **グラフ**（`Charts`）: 「並べる」ときは左右に 2 つ置く。「重ねる」ときは、重ねたグラフのモデル（`OverlayChartsViewModel`）で 1 つ置く。そのため、グラフの部品は `Charts`、`HasData`、`HasApplied`、`Preview` だけに結び付ける。
  - **解析の設定**（`Settings`）: 入力欄だけ。比べるときは左右の分を並べる。
  - **表示**（`Display`）: 表示だけを変える設定（サーボ応答精度の第 1 列・第 2 列の表示・非表示、直線精度の L・Ex・Ey の横軸の選び方など。計算し直さない）。帯の「解析」ボタンのすぐ下に置く（[ADR-019](../../../docs/02_design/decisions/ADR-019_scale-by-mouse-and-deviation-scale.md)）。比べるときも 1 つだけ置く。見出しは部品の中に置く。表示の設定のない解析（真円精度）は作らなくてよい。
  - **目盛**（`Scale`）: 解析ごとの目盛の部品。帯の「目盛」の「表示範囲を元に戻す」（どの解析にも共通）の下に置く。比べるときも 1 つだけ置く。今はどの解析も持たない（偏差スケールは解析の設定へ移した。ADR-019）。目盛の部品のない解析は作らなくてよい。
  - 解析がその部品を持たないときは、その場所に何も出さない（`AnalysisPartSelector` が空の形を返す。MVP の確認 #30）。
- 「CSV を開く」、データ（ファイル名、解析に使う列、列の役割）、「解析」ボタン、TPC-Excel との違いの注記、比べる操作、「表示範囲を元に戻す」は、どの解析にも共通の部品で、タブの中身（`AnalysisHostView`）が置く。
- 起動時に、`IAnalysisModule` の実装と `[AnalysisView]` の付いた部品を、アセンブリの中から探して登録する（ViewModel の型と部品の種類から部品を選ぶ `DataTemplate` を、コードで作る。`AnalysisPartSelector`）。

## 解析を足す手順（既存のクラスは書き換えない）

1. `Analysis` に、設定、結果、`IAnalysisCalculator` の実装を足す。
2. `ViewModels` に、`AnalysisViewModelBase` を継いだ ViewModel と `IAnalysisModule` の実装を足す。
3. `Localization` の 2 つの resx に、文字列を足す（resx はファイルへの追記）。
4. `App` に、`[AnalysisView]` を付けた画面の部品（グラフ、解析の設定、必要なら表示と目盛）を足す。
5. テストを足す。

## 確かめること

- 既存の 3 つの解析も、この手順のとおりに作られている（親や共通の部品に、解析の名前で分岐する処理がない）。
- 単体テストで、試しの解析（テストの中だけのもの）を足し、メニューに出て開けること。
