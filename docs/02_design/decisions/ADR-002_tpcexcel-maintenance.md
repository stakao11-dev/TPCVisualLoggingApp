# ADR-002: TPC-Excel の Office 2024 対応は別のリポジトリで行う

- **ステータス**: 決定（決定 / 置き換え済み）
- **決定日**: 2026-11-19
- **関係者**: Shunsuke
- **検討メモ**: なし（チャットで検討した。要点は「背景」と「却下した案と理由」に書いた）
- **反映先の仕様**: なし（TPCVisualLoggingApp の仕様ではないため）
- **置き換えた ADR / 置き換えられた ADR**: なし

## 背景

- TPC-Excel は保守が滞っており、新しい Excel（開発機の Office 2024）では正常に動かない。
- TPCVisualLoggingApp の開発と並行して、TPC-Excel を Office 2024 で動くように直す必要がある。
- TPC-Excel は、アプリとは別に顧客へ渡す成果物で、作り方（Excel と VBA）も版の管理もアプリと違う。このリポジトリの constitution は C# のアプリ向けで、TPC-Excel の作業には合わない。
- 一方で、TPC-Excel はアプリの計算の正しさを確かめる基準でもある（constitution 原則 II）。

## 決定

- TPC-Excel の Office 2024 対応は、**別のリポジトリ** で行う。このリポジトリの constitution、Spec Kit（`specs/`）、`develop` の流れの対象にしない。
- 完成したら、完成版をこのリポジトリの `docs/03_reference/tpcexcel/` に参考資料として追加する。
  - Excel ファイルは `source/` に、版ごとのフォルダ（今の `Tpc-Excel_V16A/`、`Tpc-Excel2010_V003/` と同じ形）を作って置く。今ある原本は書き換えず、残す。
  - `source/` は権限設定で Claude の書き込みを拒否しているので、ファイルを置くのは人が行う。
  - VBA ソースは [extract_vba.py](../../../scripts/extract_vba.py) で `converted/` に取り出し、[converted/README.md](../../03_reference/tpcexcel/converted/README.md) の表に版を足す。
- 修正は、Office 2024 で動かない部分（グラフ、印刷、フォームなど）に限り、**解析の計算は変えない**。計算のモジュール（converted/README.md「解析の計算がある場所」）が変わっていないことを、取り出した VBA ソースの差分で確かめる。

## 却下した案と理由

| 案 | 却下した理由 |
|---|---|
| このリポジトリの別フォルダで直す | 成果物も作り方も版の管理もアプリと違う。constitution（C#、VS2019 など）と食い違い、Spec Kit の番号にも混ざる |
| このリポジトリの Spec Kit の機能（`specs/`）として直す | 同上 |
| 直さず、アプリができるまで待つ | TPC-Excel を使っているユーザーが、それまで新しい Excel で解析できない |

## 影響

- 企画書 10 章の「TPC-Excel の今後の扱い（並行して提供するか、置き換えるか）」は、**当面は保守して並行して提供する** ことになる。アプリが TPC-Excel を置き換えるかどうかは、引き続き未決。
- 完成版が Office 2024 で動けば、サンプルデータの解析結果をこの端末で出せる。それを spec 001 の自動テストの正解値に使える（原則 II）。そのときは、どの版で出した値かを記録する。
- 完成版で計算が変わっていないことを確かめるまでは、原則 II の基準は今ある原本の VBA ソース（`converted/`）のままとする。
- 別のリポジトリの場所は、作ったらこの ADR に追記する。

## 追記（2026-11-30）: 完成版 V10

- 完成版 `TPC-Excel2024_V10.xltm` を `source/Tpc-Excel2024_V10/` に置いた。V003 を元に不具合を直し、開発機（Office 2024）で動くことを確かめた版（Shunsuke）。
- VBA ソースを `converted/Tpc-Excel2024_V10/vba/` に取り出し、V003 と比べた。解析の計算のモジュールはバイト単位で同じで、ワークシートにセルの数式はない。変わったのは、ActiveX のボタンをフォームコントロールのボタンに置き換えた部分だけ（詳細は [converted/README.md](../../03_reference/tpcexcel/converted/README.md)「V003 から V10 で変わったところ」）。
- これで「影響」の、計算が変わっていないことの確認が済んだ。**今後の作業の基準は V10 とする**（Shunsuke）。原則 II の計算式の基準は `converted/Tpc-Excel2024_V10/vba/` とし、spec 001 の自動テストの正解値は V10 で出し、そのことを記録する。
