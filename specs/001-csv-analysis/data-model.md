# Data Model: spec 001

spec の Key Entities を、実装で持つ形にしたもの。型の名前は案（`/speckit-tasks` 以降で変えてよい）。置き場所の部品は [plan.md](plan.md)「Project Structure」。

## 1. データ（`Data` の部品）

### Dataset（データ）

1 つの CSV（または状態のファイルの中の 1 つのデータ）。読み込んだあとは中身を変えない（列の役割だけは利用者が直せる）。

| 項目 | 型 | 説明 |
|---|---|---|
| Id | Guid | データを見分ける番号。状態のファイルの中でも使う |
| DisplayName | string | 画面に出す名前（ファイル名）。データは解析のタブのものなので、ほかのデータと名前が重なっても番号は添えない（ADR-016） |
| SourceFileName | string | 元のファイル名（パスを除く）。グラフのタイトルと比べるときの見出しに使う（FR-016、FR-034） |
| SourceFormat | enum | `TwoColumn`（TPC-Excel 形式）、`Ch64`（64ch 形式）、`Ch2`（2ch 形式）、`NoHeaderMultiColumn`（説明行のない 3 列以上） |
| HeaderLines | string[] | 取り除いた説明行（そのまま。訳さない。FR-046） |
| Columns | Column[] | 列。並びは CSV の並びのまま |
| PointCount | int | 点の数（すべての列で同じ） |

**検査（読み込みのとき。FR-009）**: 説明行より後のすべての行で、列の数が同じで、どの値も空でなく、型どおりに読めること。1 つでも違えば Dataset を作らず、`ImportError` の一覧（行の番号、列の番号、理由）を返す。ファイルの最後の空の行は数えない。

### Column（列）

| 項目 | 型 | 説明 |
|---|---|---|
| Index | int | 0 始まりの列の番号 |
| HeaderText | string? | この列の説明行の文字（なければ null） |
| ValueKind | enum | `Decimal`（DEC）、`Hex`（HEX）、`Time`（TIM） |
| Role | ColumnRole | 列の役割。利用者が直せる（FR-006） |
| RoleEditedByUser | bool | 利用者が役割を直したか |
| Values | 下記 | `Decimal` は `double[]`、`Hex` は `uint[]`、`Time` は `DateTime[]` |

### ColumnRole（列の役割）

| 項目 | 型 | 説明 |
|---|---|---|
| Item | enum | `CommandPosition`（指令位置）、`MachinePosition`（機械位置）、`VirtualCommandPosition`（仮想指令位置）、`AxisStatus`（軸ステータス）、`Clock`（時計）、`Unknown`（不明な項目） |
| Task | int? | タスクの番号（`TASKn` の n） |
| Axis | int? | 論理軸の番号（`AXm` の m） |
| UnknownItemName | string? | `Unknown` のときの元の項目名 |

- 位置の項目（指令位置、機械位置、仮想指令位置）だけが、解析に使える。
- 項目名と Item の対応表は [contracts/data-csv.md](contracts/data-csv.md)。

### IDatasetSource（データを作る入口）

データを作る部品の共通のインターフェイス。spec 001 の実装は `CsvImporter`（CSV の読み込み）だけ。spec 002 の取得も、同じ入口から加える（原則 III「部品どうしはインターフェイスを通してだけやり取りする」）。ViewModel はこのインターフェイスだけを使う。

| メンバー | 説明 |
|---|---|
| `LoadAsync(IProgress<double>, CancellationToken)` | `ImportResult`（`Dataset` か、`ImportError` の一覧）を返す。進み具合と取り消し |

### ImportError（読み込めなかった理由）

| 項目 | 型 | 説明 |
|---|---|---|
| LineNumber | int | ファイルの中の行の番号（1 始まり。説明行も数える） |
| ColumnNumber | int? | 列の番号（1 始まり） |
| Kind | enum | `MissingValue`、`EmptyLine`、`ColumnCountMismatch`、`NotNumber`、`InvalidHex`、`InvalidTime`、`EmptyFile`、`NoDataRows`、`UnreadableEncoding` |

## 2. 解析（`Analysis` の部品。画面に依存しない純粋な計算。原則 III）

### AnalysisKind

`ServoResponse`（サーボ応答精度）、`Circularity`（真円精度）、`Linearity`（直線精度）。足すときは [contracts/analysis-module.md](contracts/analysis-module.md) の手順で、新しい値を持つモジュールを加える（enum ではなく文字列の Id で見分ける。既存の部品を書き換えないため）。

### 解析の設定（計算に使う値）

| 解析 | 項目 | 型 | 検査 |
|---|---|---|---|
| サーボ応答精度 | ControlCycleMs | double | > 0（FR-017。小数を許す）。計算はいつも ms の値で行う |
| サーボ応答精度 | ControlCycleUnit | enum（`Ms`、`Us`） | 入力欄の単位（ADR-017）。初めは `Ms`。`Us` のときは入力欄の値 ÷ 1000 を ControlCycleMs にする。グラフに出す設定はこの単位で書く。計算の結果には影響しない |
| 真円精度 | Radius | double | > 0 |
| 真円精度 | CenterX, CenterY | double | 数値 |
| 直線精度 | StartX, StartY, EndX, EndY | double | 始点と終点が同じでない |
| 直線精度 | RangeStart, RangeEnd | int | 1 ≤ RangeStart ≤ RangeEnd ≤ 点の数 |

- 真円精度の偏差スケールは、解析の設定ではなく目盛（下の ScaleState）。

### 解析に使う列（ColumnSelection）

| 解析 | 列 | 自動で選ぶ規則（FR-015） |
|---|---|---|
| サーボ応答精度 | Series1, Series2 | 同じ軸の指令位置と機械位置（軸の番号が小さいほうの軸）。説明行がなければ 1 列目と 2 列目 |
| 真円精度・直線精度 | X, Y | X 軸と Y 軸の機械位置（軸の番号が小さい 2 つの軸）。説明行がなければ 1 列目と 2 列目 |

選べる列がなければ、利用者に選ばせる（解析は「列を選んでください」の状態で始まる）。

### 解析の結果（AnalysisResult）

計算は、解析の設定と列の値だけから決まる（同じ入力なら同じ結果）。

| 解析 | 結果 | 結果の CSV（FR-042）に書くもの |
|---|---|---|
| サーボ応答精度 | 各点（2 点目から）の時間 [ms]、2 つの列の速度 [pps]、量子化誤差 [pps] | 時間、速度 1、速度 2 |
| 真円精度 | 各点の中心からの位置 (x', y')、θ、r、拡大した位置、開始 30° の範囲に入るか、TPC-Excel の角度と違う点（癖 B）の番号 | x'、y'、拡大した X・Y、開始 30° の範囲 |
| 直線精度 | 全点の Ex、Ey、L、範囲の点の番号と位置 | 全点の Ex・Ey・L、範囲の点の番号・X・Y・Ex・Ey・L |

- 拡大した位置は偏差スケールで変わるので、真円精度では r と θ を持っておき、スケールを変えたときは拡大した位置だけを求め直す（R11）。
- TPC-Excel との違い（`ParityNotes`）: 32,000 点を超える、整数でない制御周期、癖 B の点がある、の 3 つを結果に添える（FR-044）。

## 3. 作業（`ViewModels` の部品）

### Workspace（作業全体）

| 項目 | 型 | 説明 |
|---|---|---|
| Analyses | AnalysisInstance[] | 開いている解析のタブ（並び順を持つ）。データはタブが持つ（ADR-016。左のデータの一覧はない） |
| SelectedAnalysisId | Guid? | 選んでいるタブ |
| IsWorkspaceDirty | bool | 作業全体の変更があるか（解析のタブを開く・閉じる、タブにデータを読み込む・置き換える、列の役割の手直し）。作業全体を保存したときだけ false に戻る（FR-039a、ADR-014） |
| HasUnsavedChanges | bool（求める値） | `IsWorkspaceDirty` か、どれかの `AnalysisInstance.IsDirty` が true。閉じるとき・作業全体のファイルを開くときの確認に使う |
| FilePath | string? | 最後に保存・読み込みした作業全体のファイル。上書き保存の先。名前を窓のタイトルに出す（MVP の確認 #36） |

### AnalysisInstance（開いている解析）

| 項目 | 型 | 説明 |
|---|---|---|
| Id | Guid | |
| Kind | string | 解析の Id（`ServoResponse` など）。タブを作るときに決まり、変えない（ADR-016） |
| Primary | AnalysisTarget? | 主のデータ。タブを作った直後（まだ CSV を読み込んでいない）は null |
| Comparison | ComparisonState? | このタブが主の、比べる組（比べていなければ null。相手のタブの側は null で、`ComparedBy` で主を指す） |
| ComparedBy | Guid? | このタブがほかのタブの比べる相手になっているときの、主のタブの Id（1 つのタブは 1 つの組にだけ入れる。[ADR-018](../../docs/02_design/decisions/ADR-018_compare-across-tabs.md)） |
| Scale | ScaleState | 目盛（比べるときも 1 つだけ。FR-033）。相手のタブは、比べている間は主のタブの Scale を使い、比べるのをやめたら自分の Scale に戻る（ADR-018） |
| IsDirty | bool | 解析の中の変更があるか（入力欄、計算に使った設定、目盛、比べる組み合わせ、解析に使う列）。この解析を解析ごとのファイルに保存するか、作業全体を保存すると false に戻る（FR-039a） |
| LastSavedSnapshot | 内部の値 | 最後に保存した（または開いた）ときの状態。今の状態と同じなら `IsDirty` を false にしてよい。比べにくいときは true のまま（安全側） |
| FilePath | string? | この解析の上書き保存の先。解析ごとのファイルから開いてできたタブ（比べる組なら主のタブだけ）か、解析ごとのファイルに保存したタブが持つ。作業全体のファイルから開いたタブ、新しく開いたタブ、比べる相手として一緒に入っていたタブは null（上書き保存で保存先を選ぶ）。状態のファイルには書かない（MVP の確認 #36） |

**閉じるときの確認（FR-039a）**:

```
閉じる操作 → HasUnsavedChanges が false → 閉じる
          → true → 確認の画面（保存していない解析の名前とデータのファイル名を並べる）
               「保存して閉じる」→ 作業全体を保存（名前がなければ保存先を選ぶ）→ 成功なら閉じる／取り消し・失敗なら閉じない
               「保存しないで閉じる」→ 閉じる
               「キャンセル」→ 閉じない
作業全体のファイルを開く操作も同じ流れ（「閉じる」を「開く」に読み替える）
```

### AnalysisTarget（1 つのデータに対する解析）

| 項目 | 型 | 説明 |
|---|---|---|
| DatasetId | Guid | |
| Columns | ColumnSelection | |
| InputSettings | 解析の設定 | 入力欄の値 |
| AppliedSettings | 解析の設定? | 今のグラフの計算に使った値（まだ計算していなければ null） |
| LastAnalyzedAt | DateTime? | 最後に計算した日時（タイトルに出す。FR-016） |
| Result | AnalysisResult? | 保存しない（開くときに計算し直す） |

**状態の移り変わり（FR-013）**:

```
[未計算] --「解析」--> [計算済み・入力欄と同じ]
[計算済み・入力欄と同じ] --入力欄を変える--> [計算済み・入力欄が違う]（入力欄に印、「解析」ボタンを目立たせる。グラフは前のまま）
[計算済み・入力欄が違う] --「解析」--> [計算済み・入力欄と同じ]
[計算済み・入力欄が違う] --入力欄を元の値に戻す--> [計算済み・入力欄と同じ]
入力欄の値が検査を通らないとき: 「解析」を押すと、計算せずに誤りを知らせる
```

### ComparisonState（比べる組み合わせ）

| 項目 | 型 | 説明 |
|---|---|---|
| SecondaryAnalysisId | Guid | 比べる相手のタブ（同じ解析で、データを読み込んだほかのタブ。ADR-018）。相手の解析の設定は相手のタブのもの（帯の「右」で直しても、相手のタブで直しても同じものが変わる。FR-034） |
| Mode | enum | `SideBySide`（並べる）、`Overlay`（重ねる）。比べ始めたときは、重ねられるなら `Overlay`、重ねられなければ `SideBySide`（FR-032） |
| PrimaryOffset, SecondaryOffset | double | 横軸のずらし量（FR-034a）。サーボ応答精度は ms、直線精度の L・Ex・Ey は点の数。初めは 0。表示だけを変え、計算の結果は変えない |
| BandSide | enum | 帯にどちらのデータと解析の設定を出しているか（`Left`、`Right`。FR-034）。保存しない |

**規則**:
- 真円精度で、主と相手の `AppliedSettings.Radius` が違うときは `Overlay` を選べない。重ねている途中で半径が違うようになったら（「解析」を押したとき）、`SideBySide` に切り替えて知らせる（spec の User Story 3）。
- 比べるのをやめると `Comparison` を null にする（主の解析の画面に戻る）。相手のタブの `ComparedBy` も null にし、相手のタブは自分の Scale に戻る。
- 相手の候補は、同じ解析で、データを読み込んでいて、どの組にも入っていない（`Comparison` も `ComparedBy` も null の）ほかのタブ（ADR-018）。
- 相手のタブを閉じる、相手のタブのデータを置き換える、主のタブを閉じると、比べるのをやめる。相手のタブを閉じた・置き換えたときは知らせる。
- 比べているタブの見出しに、相手のファイル名を添える（例: 「サーボ応答精度 - a.csv ⇔ b.csv」）。

### ScaleState（目盛）

| 項目 | 型 | 説明 |
|---|---|---|
| Axes | 軸の名前 → (Min, Max) または「自動」 | 解析ごとの軸（下の表） |
| DeviationScale | double? | 真円精度だけ。帯の「解析の設定」の並びで入れる（FR-022）が、変えたらすぐ描き直す値なので目盛に持つ（FR-027）。マウスでは 1・2・5 の刻み（FR-035） |
| DeviationScaleSetByUser | bool | 真円精度だけ。利用者が偏差スケールを自分で入れたか（入れていなければ、半径を入れたときに半径 ÷ 1000 を入れる。FR-022、[ADR-019](../../docs/02_design/decisions/ADR-019_scale-by-mouse-and-deviation-scale.md)）。状態のファイルから開いた目盛は、利用者が入れたものとして扱う |
| IndexAxis | enum? | 直線精度だけ。L・Ex・Ey の横軸を `PointNumber`（点の番号。初め）か `RangeIndex`（範囲の中の番号。範囲の始まりを 1）にする（FR-034b、ADR-018）。表示の選び方なので目盛に持ち、比べるときは両方に効く |

| 解析 | 軸 |
|---|---|
| サーボ応答精度 | `Time`（横）、`Speed`（縦） |
| 真円精度 | `X`、`Y`（縦横同じ縮尺。初めは中心から ±7R/6。FR-026） |
| 直線精度 | 軌跡の `LocusX`、`LocusY`、軸別の `Index`（横。3 段で共通）、`L`、`Ex`、`Ey`（縦。グラフごと。FR-036） |

- 軸の範囲はマウス（ホイール、ドラッグ、ダブルクリック）と、帯の「表示範囲を元に戻す」だけで変える。数値で入れる欄は置かない（FR-035、FR-036）。
- 名前を付けて保存する目盛（SavedScale）は持たない（FR-037 を取り下げた。[ADR-019](../../docs/02_design/decisions/ADR-019_scale-by-mouse-and-deviation-scale.md)）。今の目盛はタブの状態として状態のファイルに入る。

## 4. グラフのモデル（`ViewModels` の部品。R14）

グラフの部品に依存しない描画の指示。段 2 のテストで比べる対象。

| 項目 | 説明 |
|---|---|
| Title | 解析の名前、最後に計算した日時、ファイル名（FR-016） |
| AppliedSettingsText | グラフに出す解析の設定（FR-016a） |
| ScaleText | 今の目盛の値（FR-038） |
| Series[] | 名前（凡例）、点（X、Y の配列）、描き方（線、点、破線、点の大きさ、色の番号）、等間隔か |
| Axes | 軸の名前、範囲、縦横同じ縮尺か、目盛の数値を出すか（真円精度は出さない） |
| Notes[] | 注記（量子化誤差、TPC-Excel との違い） |

**描き方の決まり**（どの解析にも共通。新しい解析を足すときも従う。2026-12-02 Shunsuke。[検討メモ](../../docs/02_design/discussions/2026-12-01_spec001-mvp-review.md) #19、#20）:

| 線・点の種類 | 描き方 | 例 |
|---|---|---|
| 補助線（読み取りの目安の線） | 破線 | 真円精度の理想円 ± スケール |
| 理想の軌跡 | 実線 | 真円精度の理想円、直線精度の理想直線 |
| 実データ（X-Y の軌跡） | 点 | 真円精度のずれを拡大したデータ・開始 30° の範囲、直線精度のサンプリングデータ、X-Y の軌跡の下見 |
| 実データ（時間や点の番号に沿った変化を見るもの） | 実線 | サーボ応答精度の速度、直線精度の L・Ex・Ey |

- 重ねるときの 2 つのデータは、描き方を変えず（破線にしない）、**色と線の太さ**で見分ける。下に描く 1 つ目を太く、上に描く 2 つ目を細くし、重なっても両方が見えるようにする。理想の軌跡の色は、実データの色と重ならないものにする。

## 5. 状態のファイル（`Persistence` の部品）

ファイルの作りは [contracts/state-file.md](contracts/state-file.md)。Workspace と AnalysisInstance を、次の規則で書く・読む。

- 作業全体のファイル: すべての Dataset（1 回ずつ）と、すべての AnalysisInstance。
- 解析ごとのファイル: 1 つの AnalysisInstance と、それが使う Dataset（1 つか 2 つ）。
- 書かないもの: `Result`（開いたときに `AppliedSettings` で計算し直す）、`IsWorkspaceDirty`、`IsDirty`、`LastSavedSnapshot`、`FilePath`。
- 保存したあと: 作業全体のファイルなら `IsWorkspaceDirty` とすべての `IsDirty` を false に、解析ごとのファイルならその解析の `IsDirty` だけを false にする。
- 開いたとき: 作業全体のファイルは Workspace を置き換える。解析ごとのファイルは、Dataset と AnalysisInstance を今の Workspace に加える（Id が重なれば新しい Id を振り直す）。
