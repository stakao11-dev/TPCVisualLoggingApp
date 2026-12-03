# Contract: 状態のファイル（`.tpcvw`、`.tpcva`）

FR-039〜041、ADR-011（追記を含む）、[research.md](../research.md) R6。

## 種類

| 拡張子 | 種類（`manifest.json` の `kind`） | 中身 | 開いたとき |
|---|---|---|---|
| `.tpcvw` | `workspace` | すべてのデータと、開いているすべての解析 | 今の作業を置き換える（保存していない変更があれば先に確かめる） |
| `.tpcva` | `analysis` | 1 つの解析と、それが使うデータ（1 つか 2 つ） | 今の作業に加える |

どちらも中身は ZIP（Deflate）。拡張子を `.zip` に変えれば、一般的な道具で中身を取り出せる（FR-041）。

## ZIP の中

```
manifest.json
session.json
data/
  <Dataset.Id>.csv     データ 1 つにつき 1 つ
```

- ファイル名の区切りは `/`。文字コードは、JSON が UTF-8（BOM なし）、CSV が UTF-8（BOM 付き。[data-csv.md](data-csv.md)）。
- `data/` の CSV は [data-csv.md](data-csv.md) の「アプリが書く CSV」の形。アプリの読み込みでそのまま読める。

## manifest.json

```json
{
  "formatVersion": 1,
  "kind": "workspace",
  "createdBy": { "app": "TPCVisualLoggingApp", "version": "1.0.0" },
  "savedAt": "2026-12-01T10:15:30+09:00",
  "uiLanguage": "ja",
  "files": ["session.json", "data/3f2b....csv"]
}
```

| 項目 | 必須 | 説明 |
|---|---|---|
| `formatVersion` | ○ | 形式の版（整数）。この spec では 1 |
| `kind` | ○ | `workspace` か `analysis` |
| `createdBy` | | 保存したアプリと版 |
| `savedAt` | | 保存した日時（ISO 8601） |
| `uiLanguage` | | 保存したときの画面の言語（情報だけ。読むときには使わない） |
| `files` | ○ | 入っているファイルの一覧。ここにあるのに ZIP にないファイルがあれば、壊れたファイルとして扱う |

## session.json

```json
{
  "datasets": [
    {
      "id": "3f2b...",
      "displayName": "cirsmpl2.csv",
      "sourceFileName": "cirsmpl2.csv",
      "sourceFormat": "TwoColumn",
      "headerLines": [],
      "dataFile": "data/3f2b....csv",
      "columns": [
        { "index": 0, "headerText": null, "valueKind": "Decimal",
          "role": { "item": "MachinePosition", "task": null, "axis": 1 }, "roleEditedByUser": false }
      ]
    }
  ],
  "analyses": [
    {
      "id": "9a10...",
      "kind": "Circularity",
      "primary": {
        "datasetId": "3f2b...",
        "columns": { "X": 0, "Y": 1 },
        "inputSettings":   { "radius": 50000, "centerX": 750000, "centerY": 800000 },
        "appliedSettings": { "radius": 50000, "centerX": 750000, "centerY": 800000 },
        "lastAnalyzedAt": "2026-12-01T10:10:00+09:00"
      },
      "comparison": null,
      "scale": { "axes": { "X": "auto", "Y": "auto" }, "deviationScale": 50 }
    }
  ],
  "selectedAnalysisId": "9a10..."
}
```

- 解析の設定（`inputSettings`、`appliedSettings`）の中の項目は、解析ごとに決める（[analysis-module.md](analysis-module.md)）。サーボ応答精度は `controlCycleMs`（いつも ms の値）と `controlCycleUnit`（入力欄の単位。`"ms"` か `"us"`。ないときは `"ms"`。ADR-017）。
- `datasets` は、どれかの解析のタブの `primary` が使うデータだけを持つ。データはタブのもの（ADR-016）。まだデータを読み込んでいないタブは、`primary` を `null` にする。数値は JSON の数値で、`G17` で書く（R10）。
- `comparison` は、そのタブが主の比べる組があるときに `{ "secondaryAnalysisId": "…相手のタブの id…", "mode": "SideBySide" | "Overlay", "offsets": { "primary": 0, "secondary": 12.5 } }`（[ADR-018](../../../docs/02_design/decisions/ADR-018_compare-across-tabs.md)）。相手のタブも `analyses` に 1 つの解析として入る（相手のタブの `comparison` は `null`）。`secondaryAnalysisId` が `analyses` にないとき、相手が同じ解析でないとき、相手がほかの組にも入っているときは、比べる組を戻さずに知らせる。
- 比べている主のタブを解析ごとのファイル（`.tpcva`）に保存するときは、`analyses` に主と相手の 2 つの解析、`datasets` に 2 つのデータを入れる。開くと 2 つのタブができ、比べる組が戻る。
- 直線精度の `scale` には、L・Ex・Ey の横軸の選び方 `"indexAxis": "PointNumber" | "RangeIndex"` を入れる（ないときは `"PointNumber"`。FR-034b）。
- サーボ応答精度の第 1 列・第 2 列の表示・非表示（FR-019）は入れない。開くと、両方とも表示した状態に戻る。表示・非表示を変えても、保存していない変更（FR-039a）には数えない（2026-12-03 Shunsuke）。
- 軸の範囲は `{ "min": -60000, "max": 60000 }` か `"auto"`。`axes` にない軸は `"auto"` とみなす（アプリは、範囲を決めたことのある軸だけを書く）。
- `primary` には、計算に使った列が今選んでいる列（`columns`）と違うときだけ、`"appliedColumns": { "X": 0, "Y": 1 }` を加える。開くと、計算し直すときにこの列を使う。ないときは `columns` を使う（Phase 7 の実装で追加。2026-12-03）。
- 列の役割の `item` は [data-csv.md](data-csv.md) の項目の名前。`Unknown` のときは `unknownItemName` を加える。
- 解析の結果は書かない。開いたときに `appliedSettings` で計算し直す。

## 版の扱い（FR-040）

| 場面 | 動き |
|---|---|
| 知らない項目がある | 読み飛ばす。`formatVersion` がアプリの知っている版より大きければ、「新しい版のアプリで保存されたため、一部の情報が使われていません」と知らせる |
| 足りない項目がある | 既定の値で補う（目盛は「自動」、比べる組み合わせは「なし」、`roleEditedByUser` は false、など）。必須の項目（上の表の ○、データの本体）が足りなければ、壊れたファイルとして扱う |
| `formatVersion` が前の版 | 開ける。版ごとの読み替えは、版を上げるときにこの文書に書き足す |
| `kind` と拡張子が合わない | `kind` に従って開き、そのことを知らせる |

## 壊れたファイル

ZIP として開けない、`manifest.json` か `session.json` が読めない、`files` にあるファイルがない、データの CSV が読み込めない（[data-csv.md](data-csv.md) の検査に通らない）、のどれかなら、開かずに理由を知らせる。開ける部分だけを、知らせずに開くことはしない（spec の Edge Cases）。

## 確かめること（SC-004）

- 保存して開き直すと、データのすべての値、列の役割、解析の設定（入力欄の値と計算に使った値の両方）、目盛、比べる組み合わせが同じになる（作業全体、解析ごとの両方）。
- `formatVersion` を 1 より大きくし、知らない項目を足したファイルを開ける。
- 必須でない項目を消したファイルを開ける。
- 英語の画面で保存したファイルを、日本語の画面で開ける（逆も）。
