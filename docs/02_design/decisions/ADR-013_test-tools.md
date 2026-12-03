# ADR-013: 自動テストを 3 段に分け、NUnit、FlaUI、自前の画像の比較を使う

- **ステータス**: 決定（決定 / 置き換え済み）
- **決定日**: 2026-11-30（ADR に書いたのは 2026-12-01）
- **関係者**: Shunsuke
- **検討メモ**: [2026-11-30_test-strategy.md](../discussions/2026-11-30_test-strategy.md)「案 A」「E2E のツール」「単体テストのフレームワーク」「画像の比較」
- **反映先の仕様**: spec 001 の plan（[research.md](../../../specs/001-csv-analysis/research.md) R12、R14、R16）と tasks（2026-12-01）
- **置き換えた ADR / 置き換えられた ADR**: なし

## 背景

- 自動テストの組み立てと道具は、2026-11-30 に検討メモで決めたが、ADR にしていなかった。`/speckit-plan` の前提になるので、ここに記録する。
- 検討メモは、初めは WinForms を前提にしていた。そのあと、画面を WPF、.NET Framework 4.8（x64）で作ることに決め（[ADR-009](ADR-009_wpf-netfx48.md)）、constitution 2.2.0 で、画面の動きを ViewModel に書いて画面を出さずにテストすることにした。この ADR は、WPF に合わせて読み替えた形で書く。
- 関係する決定:
  - 実機テストは普段のテストと分け、人の確認のもとで行う（[ADR-004](ADR-004_hardware-test.md)、constitution 原則 I）。
  - E2E は、通信ライブラリを呼ぶ部品を含まないモック専用の exe に限り、人の確認なしに起動してよい（[ADR-005](ADR-005_e2e-mock-exe.md)）。
  - 開発は VS2026 Community（[ADR-007](ADR-007_vs2026-community.md)）。
  - 解析は TPC-Excel と同じ結果を出し、許容する誤差を spec に書く（原則 II）。

## 決定

### テストの段

| 段 | 何を確かめるか | 道具 | exe の起動 |
|---|---|---|---|
| 1. 単体テスト | 解析の計算（TPC-Excel V11 の正解値との比較を含む）、CSV の読み込み、状態のファイルの保存と読み込み | NUnit | しない |
| 2. ViewModel のテスト | 画面の動き（表示する値、操作に応じた状態の変化、比べるときに目盛がそろう、など）と、グラフに渡すデータ。少数のグラフの画像 | NUnit と自前の画像の比較 | しない（画面を出さない） |
| 3. E2E | データを開き、解析を選び、グラフが出るまでの主な流れなど、段 2 で確かめられないことに絞る | NUnit と FlaUI | する（モック専用の exe だけ。ADR-005） |

- 大部分を、速く、画面の環境に左右されない段 1・2 で確かめる。E2E は少数にする（ADR-009、constitution「技術的な制約」）。
- 実機テストは、これらとは別の分類にする（下の「NUnit」）。

### 単体テストのフレームワーク: NUnit

- 段 1〜3 のすべてを NUnit で書く。アダプターは NUnit3TestAdapter。
- 実機テストには `[Explicit]`（名前を指定したときだけ動く）と `[Category]` を付ける。指定し忘れても動かない作りにする（ADR-004、原則 I）。
- 許容誤差つきの比較（`Is.EqualTo(x).Within(誤差)`）と、サンプルごとに同じテストを回す書き方（`[TestCaseSource]`）で、TPC-Excel の正解値と比べる（原則 II）。
- 開発機で確かめた組み合わせ: NUnit 5.0.0、NUnit3TestAdapter 6.3.1、Microsoft.NET.Test.Sdk 18.12.0。VS2026 の `vstest.console` から、.NET Framework 4.8（x64）で、計算のテストと ViewModel のテストが通り、`[Explicit]` のテストは普段の実行で飛ばされた（ADR-007、ADR-009 の「開発機での確認」）。使う版は、ソリューションを作るときの最新の組み合わせで確かめ直す。

### E2E のツール: FlaUI

- FlaUI（UI Automation を C# から使うライブラリ。MIT）を使う。WPF なので UIA3 を使う。
- 画面の部品は、表示の文字ではなく、言語によらない識別子（AutomationId）で探す（画面は日本語と英語の 2 つ。[ADR-012](ADR-012_ui-language.md)）。
- ADR-005 の起動前の確認（exe のフォルダに通信ライブラリの DLL も本物の取得部品もないこと、モック専用の構成でビルドされたこと）は、E2E のテストのコードに書く。
- FlaUI 5.0.0 は .NET Framework 4.8 以上が前提なので、E2E のテストのプロジェクトも 4.8（x64）にする。

### 画像の比較: 少数に絞り、当面は自前の比較

- グラフは、大部分を**グラフに渡すデータ**（系列の点の値、軸の範囲、ラベル、グラフに出す解析の設定など）で比べる。画面の環境（フォント、拡大率、Windows の更新、グラフの部品の版）に左右されない。
- 画像の比較は、グラフの見た目を確かめる数枚に絞る。描く条件（大きさ、拡大率 100% など）をそろえ、許容差を持たせる。
- 比べ方は自前で書く。正解の画像（PNG）をリポジトリに置き、テストで描いた画像と画素で比べる。許容差と、食い違ったときの差分画像の保存も自前で書く。手間がかかるようになったら Magick.NET（Apache-2.0）を足す。

## 却下した案と理由

| 案 | 却下した理由 |
|---|---|
| E2E: Appium + WinCore ドライバー | 2026-03 にできた公式の Windows 用ドライバーで仕組みはよいが、Node.js の Appium サーバーが別に要り、まだ実績が少ない。下の「見直す条件」で比べ直す |
| E2E: WinAppDriver | 最後のリリースが 2021 年で、Appium も legacy 扱いにしている |
| E2E: Robot Framework、pywinauto | Python の環境が増え、C# のテストとそろわない |
| E2E: TestComplete、Ranorex（有償） | 費用に見合う規模ではない |
| E2E: 画面を見て操作する AI | 毎回同じ結果になるとは限らず、繰り返し回すテストに向かない |
| フレームワーク: MSTest | 次点。実機テストを「指定したときだけ動かす」には、実行時のフィルターに頼ることになり、指定し忘れると動いてしまう |
| フレームワーク: xUnit v3、TUnit | .NET Framework と Visual Studio での正式な対応が弱い（xUnit v3 は VS2022 以降、TUnit は .NET 8 以降向け） |
| 画像の比較: Verify + Verify.ImageMagick | 検討したときは VS2019 の環境で使えない見込みだった（.NET SDK 9.0.301 以上が前提）。VS2026 に移したので使える見込みになった。下の「見直す条件」で検討し直す |
| 画像の比較: Verify.ImageSharp.Compare | 最新版は .NET 8 だけ。ImageSharp は年商によって有償になる可能性がある |
| 画像の比較を中心にする | 計算が正しくても、画面の環境の違いでテストが落ちることが増える |

## 影響

- **constitution との関係**: 「技術的な制約」の、ViewModel を画面を出さずにテストし、E2E を絞る、という決まりを、この ADR の段 2・3 で具体にした。
- **テストのプロジェクト**: すべて .NET Framework 4.8（x64）にする。計算の部品と ViewModel（.NET Standard 2.0）も、このプロジェクトからテストする。
- **テストの実行**: `.claude/settings.json` でテストの実行は ask になっている。AI エージェントがテストを回すときは人が確認する。
- **`/speckit-plan` で決めること**:
  - 正解の画像を更新する手順（どの画像を、誰が見て正しいと判断して置き換えるか）。
  - 実機テストの進め方の細部（分類の付け方、実行の指定のしかた、実行の記録の残し方。ADR-004）。
  - グラフの部品（ScottPlot 5 を第一候補として試す）。この ADR では決めない。
- **まだ決めていないこと**（検討メモの未決事項）:
  - CI の実行場所。UI Automation は、ログインした画面のある環境でないと動かない。社内 GitLab に移るとき（自前の Windows ランナー）に決める。
- **見直す条件**:
  - Verify: ソリューションを作るときに、VS2026 と .NET Framework 4.8 で Verify + Verify.NUnit + Verify.ImageMagick が動くかを試す。動いて、自前の比較より手間が少なければ切り替える（この ADR に追記する）。
  - FlaUI: Appium の WinCore ドライバーの実績が増え、FlaUI の開発が止まったら、比べ直す。
- **まだ確かめていないこと**: FlaUI で WPF の画面を操作すること。ソリューションを作るときに確かめる。

## 追記（2026-12-03）: 段 1・2 のテストは確認なしで実行できるようにした

- 「影響」の「`.claude/settings.json` でテストの実行は ask になっている」は変えた。段 1・2 は `scripts/test.ps1`（実行する DLL を固定し、実機テスト `TestCategory=Hardware` を常に除く。ADR-004）だけを allow にした（spec 001 の T132。[.claude/README.md](../../../.claude/README.md)）。
- 段 3（E2E）と、`vstest.console`・`dotnet test` の直接の実行は ask のまま。
- 「まだ確かめていないこと」の FlaUI での WPF の操作は、spec 001 の E2E（`tests/TpcVisualLogging.E2ETests/`）で確かめた。
