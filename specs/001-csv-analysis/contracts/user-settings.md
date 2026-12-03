# Contract: PC に持つ設定と保存した目盛

FR-037、FR-047、[research.md](../research.md) R9。

## 置き場所

`%LOCALAPPDATA%\TPCVisualLoggingApp\`

| ファイル | 中身 |
|---|---|
| `settings.json` | 画面の言語 |
| `scales.json` | 保存した目盛 |

テストでは、環境変数 `TPCVL_SETTINGS_DIR` に別のフォルダを入れると、そこを置き場所に使う（E2E のテストが、利用者の設定を書き換えないため）。

文字コードは UTF-8（BOM なし）。どちらも `formatVersion` を持ち、状態のファイルと同じく、知らない項目は読み飛ばし、足りない項目は既定の値で補う。

## settings.json

```json
{ "formatVersion": 1, "uiLanguage": "ja" }
```

| 項目 | 値 | 既定 |
|---|---|---|
| `uiLanguage` | `ja`、`en`、または項目なし | 項目なし（Windows の表示言語に合わせる。`ja` で始まれば日本語、ほかは英語） |

設定で言語を変えると、このファイルに書き、次に起動したときから使う（FR-047）。

## scales.json

```json
{
  "formatVersion": 1,
  "scales": [
    { "name": "真円 ±60000、スケール 20", "analysisKind": "Circularity",
      "scale": { "axes": { "X": { "min": -60000, "max": 60000 }, "Y": { "min": -60000, "max": 60000 } },
                 "deviationScale": 20 } }
  ]
}
```

- `name` は、同じ `analysisKind` の中で重ならない。同じ名前で保存するときは、上書きするかを確かめる。
- `scale` の形は [state-file.md](state-file.md) の `scale` と同じ。

## 読めないとき

ファイルが壊れていて読めないときは、名前を `<元の名前>.bak` に変えて残し、既定の値で始め、そのことを知らせる。
