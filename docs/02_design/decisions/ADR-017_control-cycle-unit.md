# ADR-017: 制御周期は ms と μs のどちらでも入れられるようにする

- **ステータス**: 決定（決定 / 置き換え済み）
- **決定日**: 2026-12-01
- **関係者**: Shunsuke
- **検討メモ**: [2026-12-01_control-cycle-unit.md](../discussions/2026-12-01_control-cycle-unit.md)（MVP の確認 [2026-12-01_spec001-mvp-review.md](../discussions/2026-12-01_spec001-mvp-review.md) の #8）
- **反映先の仕様**: [specs/001-csv-analysis/spec.md](../../../specs/001-csv-analysis/spec.md) の FR-016a、017、020、021、User Story 1（受け入れ条件 2、11）、Edge Cases、Key Entities、Assumptions（2026-12-01。Approved の spec の変更）
- **置き換えた ADR / 置き換えられた ADR**: なし（[ADR-011](ADR-011_spec001-tpcexcel-parity.md) の計算の癖 A（制御周期に小数を入れられるようにする）を、入力の単位に広げる）

## 背景

- spec 001 では、サーボ応答精度の制御周期を ms で入れ、小数も入れられる（FR-017。ADR-011 の癖 A を直したもの）。
- MVP を画面で確かめたときに、次の指摘があった（2026-12-01 Shunsuke）。RTMC64-EC の最高のスペックでは 625 μs の制御に成功していて、31.25 μs もそう遠い将来ではない。ms だけだと後で困るかもしれない。
- 0.625 ms や 0.03125 ms も今の作りで入れられ、計算で値は失われないが、ms の小数に直して打つのは間違えやすい。
- ini の `RTCTime` は μs（[sdk.md](../../03_reference/rtmc64/sdk.md)）。将来、ini から制御周期を自動で入れる（backlog B-008）なら、μs で入れられるほうが合う。

## 決定

- 制御周期の入力欄の横に**単位の選択（ms、μs）**を置く。
- **中では ms の倍精度で持つ。** 計算、量子化誤差（1000 ÷ 制御周期 [ms] pps）、グラフの横軸（時間 [ms]）、結果の CSV（時間[ms]）、状態のファイルの値（`controlCycleMs`）は、今までどおり ms。
- グラフに出す計算に使った設定（FR-016a）は、**選んだ単位で**出す（例: 「制御周期 625 μs」）。
- 単位の選択は、解析のタブごとに持ち、状態のファイルに残す。**初めの単位は ms**（TPC-Excel と同じ）。
- 整数の ms のときに TPC-Excel と同じ結果になること（FR-021、原則 II）は変わらない。「整数でない制御周期」の注記は、ms に直した値で判定する（625 μs = 0.625 ms は「整数でない」）。

### spec を直すときに確かめること（Claude の案）

- グラフの横軸と結果の CSV の時間は ms のままでよいか。→ 案: ms のまま。μs で見たいという声が出たら、そのとき横軸の単位を選べるようにする。
- 短い周期（31.25 μs）で、画面に出す時間の小数の桁を決めるか。→ 案: 決めない（グラフの部品の目盛の書き方に任せる。CSV は値を失わない書き方 G17）。

## 却下した案と理由

| 案 | 却下した理由 |
|---|---|
| ms のまま（案 A） | 短い周期で打ち間違えやすい |
| すべて μs にする（案 C） | TPC-Excel（ms）と単位が違い、移る利用者が戸惑う。結果の CSV の時間が TPC-Excel の「測定結果」シートと 1000 倍違う |
| 入力欄に単位を書いてもらう（「625us」。案 D） | 書き方を知らないと使えない。打ち間違いを見つけにくい |

## 影響

- **spec 001**（Approved）を直す。FR-017（「制御周期 [ms]」→ 単位を選べる）、FR-016a（計算に使った設定は選んだ単位で出す）、User Story 1 の受け入れ条件 2。
- **設計の成果物**: data-model（サーボ応答精度の設定に単位の選択を足す。計算には ms の値を渡す）、contracts/state-file.md（`controlCycleMs` に加えて単位の選択）、contracts/ui-automation.md（単位の選択の AutomationId）。
- **作ったもの**: ServoResponseViewModel（入力と単位、ラベル）、ServoResponseView（単位の選択）、文字列、テスト。計算の部品（ServoResponseCalculator）は変わらない。
- **spec 002 と B-008**: ini の `RTCTime` や `DAT_CYCLETIME` から自動で入れるときは、単位を μs にして値を入れられる。
