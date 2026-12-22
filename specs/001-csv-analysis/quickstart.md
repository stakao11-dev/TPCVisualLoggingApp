# Quickstart: spec 001 の動作の確かめ方

実装したあとで、spec 001 ができていることを確かめる手順。作りの詳細は [plan.md](plan.md)、[data-model.md](data-model.md)、[contracts/](contracts/) を見る。

## 前提

- Windows 10 / 11（x64）、Visual Studio 2026（Community など）と「.NET デスクトップ開発」のワークロード（ADR-007）。
- .NET Framework 4.8 の開発者パック。
- Excel は要らない（constitution「技術的な制約」）。
- コントローラはつながなくてよい（spec 001 は通信しない。FR-049）。

## ビルド

```powershell
powershell -ExecutionPolicy Bypass -File scripts/build.ps1 -Platform x64
powershell -ExecutionPolicy Bypass -File scripts/build.ps1 -Configuration E2E -Platform x64   # モック専用の exe（artifacts/e2e/）
```

期待する結果: 警告もエラーもなく終わる。`artifacts/e2e/` に、通信ライブラリの DLL がない（R12）。

## 自動テスト

段 1・2 は `scripts/test.ps1` で実行する。`.claude/settings.json` で allow（確認なし）にしている。実行する DLL を固定し、実機テスト（`TestCategory=Hardware`）を常に除く（ADR-004）。段 3（E2E）は `scripts/e2e.ps1` で実行する。実行する DLL を固定し、実機テストを除き、終わったら残ったモック専用の exe と一時フォルダを片付ける。settings.json では allow にせず、確認なしにするかは個人の設定（`.claude/settings.local.json`）で決める（実行中にマウスとフォーカスを取るため）。E2E で開くサンプルの CSV は、原本からテストごとの一時フォルダにコピーして使う。

```powershell
# 段 1・2（単体テストと ViewModel のテスト）。画面を出さない
powershell -ExecutionPolicy Bypass -File scripts/test.ps1
# 中身は次と同じ（実機テストを除く絞り込みが付く）
& "<VS2026>\Common7\IDE\Extensions\TestPlatform\vstest.console.exe" tests\TpcVisualLogging.UnitTests\bin\Debug\net48\TpcVisualLogging.UnitTests.dll /Platform:x64 "/TestCaseFilter:TestCategory!=Hardware"

# 段 3（E2E）。モック専用の exe を起動する。起動の前に ADR-005 の確認をテストが行う
powershell -ExecutionPolicy Bypass -File scripts/e2e.ps1          # -Build で先に E2E 構成をビルド、-Filter で絞り込み
# 中身は次と同じ（実機テストを除く絞り込みと、後片付けが付く）
& "<VS2026>\...\vstest.console.exe" tests\TpcVisualLogging.E2ETests\bin\E2E\net48\TpcVisualLogging.E2ETests.dll /Platform:x64 "/TestCaseFilter:TestCategory!=Hardware"
```

期待する結果: すべて通る。主なテストと、確かめる spec の項目:

| テスト | 確かめること |
|---|---|
| V11 との一致（7 つのサンプル） | SC-001、SC-008。入力値は [v11-expected-values.md](../../docs/03_reference/tpcexcel/v11-expected-values.md) |
| セッティング PC の 5 つの見本 | SC-002 |
| 作ったデータ（きれいな円・直線・一定の速度、32,000 点超、軸の上の点） | SC-003、FR-024 |
| 欠けのある CSV、壊れた状態のファイル | FR-009、spec の Edge Cases |
| 状態のファイルの保存と読み込み（2 つの単位、版、知らない項目、言語） | SC-004、FR-039〜041 |
| 保存していない変更の数え方と、閉じるときの確認の 3 つの選択（ViewModel） | FR-039a |
| 100 万点の読み込みと計算の時間（`[Category("Performance")]`） | SC-005（目安。R11） |
| 2 つの resx のキーと空の値 | SC-007 |
| 比べる（目盛の共有、真円の半径が違うと重ねられない） | FR-032〜034 |
| 試しの解析を足してメニューに出る | 原則 III（[analysis-module.md](contracts/analysis-module.md)） |

## 人が画面で確かめる（exe の起動は人が行う。原則 I）

通常の exe（`src\TpcVisualLogging.App\bin\Debug\net48\TPCVisualLoggingApp.exe`）を、人が起動して確かめる。データは `docs/03_reference/tpcexcel/source/Tpc-Excel2024_V11/sampl-data/` と `docs/03_reference/rtmc64/source/tpc-logging/`。

1. **TPC-Excel と同じ解析（User Story 1）**
   - 起動した直後の画面に、3 つの解析のボタンが出る。
   - 直線精度を選ぶ → 空のタブができる。タブの中で `linsmpl1.csv` を開く → 1,743 点、グラフの場所に X-Y の軌跡が出る。始点・終点・範囲に初期値が入り、目安である印が出る。基準直線を (0, 0)→(300000, 400000) にして「解析」→ 軌跡と L・Ex・Ey の 3 段が 1 画面に出る。グラフに計算に使った設定が出る。
   - 入力欄を変える → グラフは変わらず、入力欄に印が付く。「解析」→ グラフと設定の表示が変わり、印が消える。
   - サーボ応答精度を選び、タブの中で `servosmpl1.csv` を開く → X-Y の軌跡は出ない。制御周期 4（ms）→ 「量子化誤差 250 pps」。制御周期 0.5（ms）→ TPC-Excel との違いの注記が出る。単位を μs にして 625 → 0.625 ms と同じ結果で、グラフの設定は「制御周期 625 μs」。
   - 真円精度を選び、タブの中で `cirsmpl2.csv` を開く → X-Y の軌跡が出る。半径 50000、中心 (750000, 800000)、スケール 50 → 理想円、破線の円、開始 30° の範囲、スタート点。
2. **多列の CSV（User Story 2）**: 真円精度のタブで `tpc_9ch_sample(en).csv` を開く → 列の役割が説明行どおりで、X・Y の機械位置が選ばれている。
3. **比べる（User Story 3。ADR-018）**: 同じ解析のタブを 2 つ開き、それぞれに CSV を読み込む → 一方のタブの「比べる」で、もう一方のタブを選ぶ（1 回の操作。SC-006）→ 重ねられるなら重ねた状態で始まる。タブの見出しに相手のファイル名が添えられる。並べる・重ねるを切り替える。帯の「左／右」で、それぞれのデータと解析の設定を出し分ける。片方で目盛を変えると両方が変わる。真円精度で半径を違えると、重ねられない理由が出る。サーボ応答精度で 2 つのデータを重ね、ずらし量で動き始めを合わせる。直線精度で横軸を「範囲の中の番号」にすると、範囲の始まりがそろう。相手のタブを閉じると、比べるのをやめたことが知らされる。
4. **目盛（User Story 4。ADR-019）**: ホイールで縦横を拡大・縮小、軸の数字の上のホイールでその軸だけ、左ドラッグで移動、ダブルクリックと「表示範囲を元に戻す」で初めの表示範囲に戻る。目盛を変えても計算し直さない。目盛の値がグラフの隅に出る。真円精度で半径を入れると偏差スケールに半径 ÷ 1000 が入り、「解析」のあと「データに合わせる」で全点が破線の内側に入る。Ctrl + ホイールで偏差スケールが 1・2・5 の刻みで変わる。サーボ応答精度の第 1 列・第 2 列は「解析」ボタンのすぐ下で切り替えられる。直線精度でグラフの隅の「最大化」を押すとそのグラフだけが広く出て、もう一度押すと前の並びに戻る（並べているときは左右の同じグラフが一緒に。ADR-020）。
5. **状態の保存（User Story 5）**: 作業全体を `.tpcvw` に、1 つの解析を `.tpcva` に保存 → 元の CSV を別の場所に移してから開く → 同じ状態になる。`.tpcvw` を `.zip` に変えて中の CSV を取り出し、アプリで開ける。
   - 解析の設定を変えたまま閉じる → 確認の画面に、その解析とデータが並ぶ。「キャンセル」で閉じない。「保存して閉じる」で保存先を選ぶ画面を取り消すと、閉じない。その解析だけを `.tpcva` に保存してから閉じると、タブを開いた・データを読み込んだ変更が残っていれば確認が出る。作業全体を保存した直後は、確認せずに閉じる。
   - 保存の操作（MVP の確認 #35〜#37）: 「ファイル」メニューとタブの中の保存のボタンにアイコンがあり、「開く」と「保存」を見分けられる。 解析ごとの保存はタブの中の「保存」「名前を付けて保存…」と、タブの見出しの右クリックにあり、「ファイル」メニューにはない。保存していないタブの見出しは「*」で終わる。一度保存したタブで設定を変えて「保存」を押すと、保存先を聞かずに同じファイルに上書きされる。作業全体は Ctrl+S（上書き）と Ctrl+Shift+S（名前を付けて）で保存でき、窓のタイトルに作業全体のファイルの名前が出る。
6. **結果の CSV（User Story 6）**: 書き出して Excel で開く → 項目名が文字化けせず、数値が丸められていない。
7. **言語（User Story 7）**: 設定で英語にする → 次に起動したときから切り替わるという知らせ → 起動し直すと英語。グラフのタイトルや注記も英語。ファイル名と CSV の説明行はそのまま。
8. **TPC-Excel との違いの一覧**: 「ヘルプ」→「TPC-Excel との違い」。

## 速さの目安（SC-005）

100 万点の作ったデータ（自動テストが `TestResults/` に書く）を開き、読み込みが 10 秒以内、目盛を変えたときの描き直しが 1 秒以内かを見る。大きく離れたら、目標を考え直す（spec の SC-005）。
