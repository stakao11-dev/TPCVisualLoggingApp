# Contract: PC に持つ設定

FR-047、[research.md](../research.md) R9。名前を付けて保存する目盛（`scales.json`）は持たない（FR-037 を取り下げた。[ADR-019](../../../docs/02_design/decisions/ADR-019_scale-by-mouse-and-deviation-scale.md)）。

## 置き場所

`%LOCALAPPDATA%\TPCVisualLoggingApp\`

| ファイル | 中身 |
|---|---|
| `settings.json` | 画面の言語 |

テストでは、環境変数 `TPCVL_SETTINGS_DIR` に別のフォルダを入れると、そこを置き場所に使う（E2E のテストが、利用者の設定を書き換えないため）。

文字コードは UTF-8（BOM なし）。`settings.json` は `formatVersion` を持ち、状態のファイルと同じく、知らない項目は読み飛ばし、足りない項目は既定の値で補う。

## settings.json

```json
{ "formatVersion": 1, "uiLanguage": "ja" }
```

| 項目 | 値 | 既定 |
|---|---|---|
| `uiLanguage` | `ja`、`en`、または項目なし | 項目なし（Windows の表示言語に合わせる。`ja` で始まれば日本語、ほかは英語） |

設定で言語を変えると、このファイルに書き、次に起動したときから使う（FR-047）。

## 読めないとき

ファイルが壊れていて読めないときは、名前を `<元の名前>.bak` に変えて残し、既定の値で始め、そのことを知らせる。
