# 検討: 自動テストの組み立てと、画面のテストのツール

- **ステータス**: 検討中（検討中 / 決定済み / 見送り）
- **作成日**: 2026-11-30
- **関係者**: Shunsuke
- **決定の記録**: 実機テストの扱いは [ADR-004](../decisions/ADR-004_hardware-test.md)、E2E と原則 I の関係は [ADR-005](../decisions/ADR-005_e2e-mock-exe.md) で決定。E2E のツールは FlaUI、単体テストのフレームワークは NUnit、画像の比較は当面は自前の比較に決定（2026-11-30 Shunsuke。このメモの「E2E のツール」「単体テストのフレームワーク」「画像の比較」に記録。2026-12-01 に [ADR-013](../decisions/ADR-013_test-tools.md) に書いた。WPF に合わせて読み替えてある）。データの点数の上限をなくすことは [ADR-006](../decisions/ADR-006_no-point-limit.md) で決定。グラフの部品は ScottPlot 5 を第一候補にし、試してから決める。ほかは未決

## 何を決めたいか

- C# の Windows アプリ（WinForms を想定）を、どの段に分けて自動テストするか。
- 画面を操作するテスト（E2E）に何のツールを使うか。
- 実機をつないだテストをどう扱うか（→ ADR-004 で決定）。

## 背景

- 画面は WinForms（.NET Framework）の MDI で、解析ごとに子ウインドウを作る案があった（[2026-11-19_phase1-scope.md](2026-11-19_phase1-scope.md)「画面の構成」）。2026-11-30 に MDI はやめ、画面の並べ方と UI の技術（WinForms、WPF、WinUI 3）を検討し直すことにした（[2026-11-30_ui-layout.md](2026-11-30_ui-layout.md)）。→ 画面の並べ方は案 E（[ADR-008](../decisions/ADR-008_screen-layout.md)）、UI の技術は WPF（[ADR-009](../decisions/ADR-009_wpf-netfx48.md)）に決めた。このメモの道具（NUnit、FlaUI、ScottPlot）は、どの技術でも使える。
- 開発は Visual Studio 2026 Community（2026-11-30 に VS2019 から移すことに決めた。[ADR-007](../decisions/ADR-007_vs2026-community.md)）。対象の .NET Framework の版は ~~未定（constitution「技術的な制約」）~~ → .NET Framework 4.8（[ADR-009](../decisions/ADR-009_wpf-netfx48.md)、constitution 2.2.0）。下の候補の比較で「VS2019」とある列は、移す前に調べた状況。
- constitution 原則 I: 普段の自動テストは実機なしで実行できること。exe の実行と実機テストは、人が安全を確かめてから行う。ただし、条件を満たすモック専用の exe は、E2E テストのために人の確認なしに起動してよい（constitution 2.0.0、[ADR-005](../decisions/ADR-005_e2e-mock-exe.md)）。
- constitution 原則 III: 解析は UI に依存しない純粋な計算として作り、単体テストで確かめる。
- リポジトリは将来、社内 GitLab へ移る予定。CI の実行場所が変わる。

## 案

### 案 A: 3 段に分け、画面の操作テストは薄くする（有力）

| 段 | 何を確かめるか | ツール（案） | exe の起動 |
|---|---|---|---|
| 1. 単体テスト | 解析の計算、CSV の読み込み、欠けの扱い | NUnit（下の「単体テストのフレームワーク」） | しない |
| 2. 画面のロジックと描画（WPF に決めたので、ViewModel のテストになった。[ADR-013](../decisions/ADR-013_test-tools.md)） | Presenter（MVP など）の振る舞い。グラフに渡すデータ。少数のグラフ~~や印刷~~の画像が前と同じか（印刷は入れない。[ADR-011](../decisions/ADR-011_spec001-tpcexcel-parity.md)） | NUnit と自前の画像の比較（下の「画像の比較」） | しない（テストの中でフォームを作り、Bitmap に描く） |
| 3. E2E | メニューから解析を開き、CSV を読み、グラフが出るまでの主な流れ | FlaUI（UI Automation） | する（DLL はモックに固定） |

- 良い点: 大部分を速く壊れにくい段 1・2 で確かめられる。段 2 を効かせるため画面のロジックをフォームから分けることが、原則 III とも合う。
- 気になる点: 段 3 は exe を起動するので、原則 I との関係を決める必要がある（→ ADR-005 で決定）。

### E2E のツール: FlaUI に決定（2026-11-30 Shunsuke）

- **使うもの**: FlaUI（UI Automation を C# から使うライブラリ。オープンソース、MIT）。WinForms では UIA2 のほうが安定することがあるので、UIA2 と UIA3 のどちらを使うかは、実際の画面で試して決める。→ 画面を WPF にしたので UIA3 を使う（[ADR-013](../decisions/ADR-013_test-tools.md)）。
- **理由**
  - C# のテストのプロジェクトに NuGet で入れるだけで済み、同じソリューションで、NUnit や MSTest と組み合わせて書ける。動かす部品が一番少ない。
  - ADR-005 の起動前の確認（DLL と本物の取得部品がないこと）も、同じテストのコードに書ける。
  - リリースの間隔は長い（v4 が 2022 年、v5 が 2025 年）が、開発は続いている（リポジトリの更新は 2026-08 まで）。
- **前提になること**: FlaUI 5.0.0 は .NET Framework 4.8 以上が前提（v4 で 4.8 未満の対応をやめた）。アプリのテストのプロジェクトも 4.8 以上にする必要がある（未決事項「.NET Framework の版との相性」）。
- **見直す条件**: WinCore ドライバー（下の表）の実績が増え、FlaUI の開発が止まった場合は、比べ直す。

候補の比較（2026-11-30 に調べた状況）:

| 候補 | 種類 | 書く言語 | 状況 | 評価 |
|---|---|---|---|---|
| **FlaUI** | ライブラリ（UI Automation を直接使う） | C# | 最新は v5.0.0（2025-02）。.NET Framework 4.8 と新しい .NET を対象にしている | **採用** |
| Appium + WinCore ドライバー | Appium（WebDriver の仕組み）のドライバー | C# など | 2026-03 にできた、Appium 4 以降の公式の Windows 用ドライバー。WinAppDriver は不要。UWP、WinForms、WPF、Win32 に対応 | 様子見。仕組みはよいが、Node.js の Appium サーバーが別に要り、まだ実績が少ない |
| Appium + NovaWindows ドライバー | 同上（コミュニティ製） | C# など | コミュニティが保守。WinAppDriver は不要 | 公式が WinCore に移ったので、選ぶ理由が薄い |
| WinAppDriver（旧来の Appium ドライバー） | Microsoft のサーバー | C# など | 最後のリリースは v1.2.99（2021-07）。Appium も保守されていないと明記し、legacy 扱い | 使わない |
| Robot Framework + robotframework-flaui | キーワードで書く枠組み（中身は FlaUI） | Python とキーワード | — | Python の環境が増え、C# とそろわない |
| pywinauto | ライブラリ | Python | — | C# とそろわない |
| TestComplete、Ranorex | 有償の製品 | 記録と再生、スクリプト | 更新は続いている（画像認識、OCR など）。Ranorex は年 $2,500／人からという掲載がある | 非エンジニアも書けるが、費用に見合う規模ではない |
| Coded UI Test | Visual Studio の機能 | C# | VS2019 が最後で、廃止済み | 使えない |

画面を見て操作する AI（computer use など）は、毎回同じ結果になるとは限らず、繰り返し回すテストに向かないので、候補にしていない。

調べた資料: [FlaUI のリリース](https://github.com/FlaUI/FlaUI/releases)、[NuGet: FlaUI.UIA3](https://www.nuget.org/packages/FlaUI.UIA3)、[Appium Drivers](https://appium.io/docs/en/latest/ecosystem/drivers/)、[appium-wincore-driver](https://github.com/appium/appium-wincore-driver)、[WinAppDriver のリリース](https://github.com/microsoft/WinAppDriver/releases)。

### 単体テストのフレームワーク: NUnit に決定（2026-11-30 Shunsuke）

- **使うもの**: NUnit 4（アダプターは NUnit3TestAdapter）。段 1〜3 のすべてのテストを NUnit で書く（段 3 は NUnit と FlaUI）。
- **理由**
  - `[Explicit]`（名前を指定したときだけ動く）がある。実機テストに付ければ、指定し忘れても動かない作りにでき、ADR-004 と原則 I の安全側の考え方に合う。分類には `[Category]` も使える。
  - 許容誤差つきの比較（`Is.EqualTo(x).Within(誤差)`）と、サンプルの CSV ごとに同じテストを回す書き方（`[TestCaseSource]`）がしやすい（原則 II）。
  - `[Apartment(ApartmentState.STA)]` で、WinForms のフォームをテストの中で作れる（段 2）。
  - FlaUI の例は NUnit と組み合わせたものが多い。
- **確かめること（ソリューションを作るとき）**: VS2026 で、.NET Framework 4.8（x64）のテストのプロジェクトに最新の NUnit とアダプターを入れ、テストエクスプローラーと `vstest.console` で動くかを試す。VS2019 のときに心配した「最新版が動くか」は、VS2026 に移すことで小さくなった（ADR-007）。→ 2026-11-30 に確かめた: NUnit 4.6.0、NUnit3TestAdapter 6.3.1、Microsoft.NET.Test.Sdk 18.12.0 で、VS2026 の `vstest.console` から動いた。`[Explicit]` は普段の実行で飛ばされ、名前を指定したときだけ動いた（ADR-007「開発機での確認」）。
  - 動かなければ、アダプターと `Microsoft.NET.Test.Sdk` を少し古い版（5.x と 17.x など）に下げる。
  - それでも駄目なら MSTest を検討し直す。
  - テストの実行は `.claude/settings.json` で ask になっているので、試すときは人が確認する。

候補の比較（2026-11-30 に調べた状況）:

| 候補 | 状況 | .NET Framework | VS2019 | 評価 |
|---|---|---|---|---|
| **NUnit 4** | 4.6.0（2026-05）。アダプター 6.x は新しいテストの仕組み（MTP）に寄っている | 4.6.2 以上 | 公式の記述なし | **採用** |
| MSTest 3 / 4 | Microsoft 製。v4 は既定で MTP を使い、従来の VSTest で動かすには `Microsoft.NET.Test.Sdk` を自分で足す | 4.6.2 以上 | 公式の記述なし | 次点。Visual Studio との相性はよいが、実機テストを「指定したときだけ動かす」には実行時のフィルターに頼ることになる |
| xUnit v3 | 公式の Visual Studio 用ランナーは「VS2022 以降」と明記 | 4.7.2 以上 | 公式には対応していない | 使わない |
| xUnit v2（2.9 系） | 保守の段階で、新しい機能は v3 に移った | 対応 | 記述なし | これから始めるのに選ぶ理由がない |
| TUnit | README は「.NET 8 以降向け」 | 正式な対応は不明 | — | 使わない |

調べた資料: [NUnit のリリースノート](https://docs.nunit.org/articles/nunit/release-notes/framework.html)、[NUnit VS Test Adapter](https://docs.nunit.org/articles/vs-test-adapter/Index.html)、[MSTest v3 から v4 への移行](https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-mstest-migration-v3-v4)、[NuGet: Microsoft.NET.Test.Sdk](https://www.nuget.org/packages/Microsoft.NET.Test.Sdk)、[xUnit v3 への移行](https://xunit.net/docs/getting-started/v3/migration)、[NuGet: xunit.runner.visualstudio](https://www.nuget.org/packages/xunit.runner.visualstudio)、[TUnit](https://github.com/thomhurst/TUnit)。

### 画像の比較: 当面は自前の比較に決定（2026-11-30 Shunsuke）

**考え方: 画素で比べるのは壊れやすいので、2 段に分ける**

グラフの画像は、フォント、画面の拡大率、Windows の更新、グラフの部品の版で、1 画素単位で変わる。画素の比較ばかりにすると、計算は正しいのにテストが落ちることが増える。

1. **大部分は、グラフに渡すデータを比べる**。系列の点の値、軸の範囲、ラベル、判定の結果など（段 2 の Presenter の出力）。NUnit の比較だけで書け、画面の環境に左右されない。
2. **画像の比較は少数に絞る**。グラフの見た目~~、印刷、画像の保存~~の確認に、数枚だけ使う（印刷と画像の保存は入れない。[ADR-011](../decisions/ADR-011_spec001-tpcexcel-parity.md)）。描く条件（画面の拡大率 100% など）をそろえ、許容差を持たせる。

**使うもの（2 の画像の比較）**

- 自前の比較を書く。正解の画像（PNG）をリポジトリに置き、テストで描いた画像と System.Drawing で画素を比べる。許容差と、食い違ったときの差分画像の保存も自前で書く（数十〜百行程度の見込み）。
- 差分の数値や差分画像の作りに手間がかかるようになったら、Magick.NET（Apache-2.0）を足す。.NET Framework の対応版は足すときに確かめる。
- 正解の画像を更新する手順（どの画像を、誰が見て正しいと判断して置き換えるか）は `/speckit-plan` で決める。

**理由**

- 第一候補だった Verify は、最新版が .NET SDK 9.0.301 以上を前提にしている（README の「Supported SDK」）。VS2019（MSBuild 16）の環境では、そのままでは使えない見込み。
- 自前の比較は外部への依存がなく、VS2019 でも確実に動く。

**見直す条件**: VS2022 以降に移したら（未決事項「VS2019 を使い続けるか」）、Verify + Verify.NUnit + Verify.ImageMagick に切り替えることを検討する。差分の道具との連携や、正解の更新の手順まで揃っている。→ 2026-11-30 に VS2026 に移すことに決めたので（ADR-007）、この条件を満たした。Verify を使うかは、ソリューションを作るときに検討し直す（未決事項）。

候補の比較（2026-11-30 に調べた状況）:

| 候補 | 中身 | .NET Framework | VS2019 | ライセンス | 評価 |
|---|---|---|---|---|---|
| Verify + Verify.NUnit + Verify.ImageMagick | スナップショットテストの定番。画像は ImageMagick で許容差つきで比べる | 4.6.2 以上（Verify.ImageMagick は 4.8 を対象） | 最新版は .NET SDK 9.0.301 以上が前提 | MIT（ImageMagick 側は Apache-2.0） | VS2022 以降に移したら第一候補 |
| Verify + Verify.ImageSharp.Compare | 画像の比較に ImageSharp を使う | 最新版は .NET 8 のみ | 使えない | ImageSharp は Six Labors Split License（年商 100 万ドル以上の会社は有償の可能性） | 使わない |
| Verify + Verify.Phash | 見た目が似ているかで比べる（知覚ハッシュ） | .NET Standard 2.0 経由 | 使えない（Verify と同じ） | — | 細かな違いを見逃しやすい |
| ApprovalTests.Net（WinFormsApprovals） | Verify の前身。フォームを画像にして比べる | 対応 | 動く見込み | Apache-2.0 | 更新は 2025-10 まで。WinForms 用は 2018 年から更新がなく、後継として Verify を勧めている |
| **自前の比較**（System.Drawing）＋必要なら Magick.NET | 正解の PNG と画素で比べる | 対応 | 動く | 自前のコード。Magick.NET は Apache-2.0 | **採用（当面）** |

調べた資料: [Verify](https://github.com/VerifyTests/Verify)、[NuGet: Verify.ImageMagick](https://nuget.org/packages/Verify.ImageMagick)、[NuGet: Verify.ImageSharp.Compare](https://nuget.org/packages/Verify.ImageSharp.Compare)、[NuGet: ApprovalTests.WinForms](https://packages.nuget.org/packages/ApprovalTests.WinForms)、[ImageSharp のライセンス](https://packages.nuget.org/packages/SixLabors.ImageSharp/3.1.3/License)、[Magick.NET](https://github.com/dlemstra/Magick.NET)。

### グラフの部品: ScottPlot 5 を第一候補にする（2026-11-30。試してから決める）

テストの検討から出た論点だが、表示の部品そのものの選択なので、決定は `/speckit-plan` で行う。ここでは候補の整理と、試すことを書く。

**前提になる要求**

- データの点数に上限を設けない（[ADR-006](../decisions/ADR-006_no-point-limit.md)）。spec 001 の時点で数十万〜数百万点を描く前提になる。制御周期 250 μs で 10 分読み続けると、1 系列あたり約 240 万点。
- ~~グラフを印刷・画像保存できる（ADR-001、spec 001）。~~ → 2026-11-30 に、印刷と画像保存は spec 001 から外した（[ADR-011](../decisions/ADR-011_spec001-tpcexcel-parity.md)）。部品を選ぶときに、印刷の機能を重く見なくてよい。
- 画像の比較のテストのため、画面なしで Bitmap や PNG に描ける（上の「画像の比較」）。
- 原則 III に沿って、グラフはインターフェイスの裏に隠す。部品を替えても、影響は表示の部品の中で済むようにする。

**候補の比較（2026-11-30 に調べた状況）**

| 候補 | 中身 | .NET Framework | 状況 | ライセンス |
|---|---|---|---|---|
| 標準の Chart（System.Windows.Forms.DataVisualization） | .NET Framework に付いている | 4.0 以降に標準で入っている | 機能の追加はもうない。新しい .NET（5 以降）には入っておらず、移るならコミュニティ版に頼る | .NET Framework の一部 |
| **ScottPlot 5**（ScottPlot.WinForms） | 科学技術向け。描画は SkiaSharp | 4.6.2 向けのビルドがある（最新 5.1.59） | 更新は活発。古い版で .NET Framework のデザイナーの不具合の報告があり、デザイン時の表示を止めている | MIT |
| OxyPlot | グラフのライブラリ | 4.6.2 以上 | 最新の正式版は 2.2.0（2024-09）で、それ以降出ていない | MIT |
| LiveCharts2 | SkiaSharp を使う、動きのあるグラフ向け | 確かめていない | — | MIT |
| 有償の部品（DevExpress、Telerik、Syncfusion、SciChart など） | 機能が多く、サポートがある | 対応 | Syncfusion の無償版は、年商 100 万ドル未満、開発者 5 人以下、従業員 10 人以下が条件 | 有償 |

| 観点 | 標準の Chart | ScottPlot 5 |
|---|---|---|
| 追加の依存 | なし | ScottPlot と SkiaSharp（ネイティブの DLL を同梱。アプリは x64 なので 64 ビット用） |
| VS2019 と .NET Framework | 確実に動く。デザイナーも使える | 動く見込み。デザイナーでは表示されない |
| 数百万点 | 重い。間引きを自前で作る必要がある | 得意（Signal などの高速な描き方がある） |
| ~~印刷~~ | ~~印刷とプレビューの機能が付いている~~ | ~~画像にして、自前で PrintDocument から印刷する~~（印刷は入れないので、比べなくてよい。[ADR-011](../decisions/ADR-011_spec001-tpcexcel-parity.md)） |
| 画面なしで画像に描く | `SaveImage` でできる | PNG や Bitmap にできる |
| 高 DPI | .NET Framework 版は崩れることがある | 拡大率への対応がある |
| 新しい .NET に移るとき | コミュニティ版に頼るか、作り直す | そのまま使える |

**第一候補を ScottPlot 5 にする理由**: 点数の上限をなくす（ADR-006）ので、大量の点を描けることが spec 001 から必要になる。標準の Chart では、spec 001 から間引きを自前で作ることになる。新しい .NET に移るときも、そのまま使える。

**試すこと（ソリューションを作るとき）**: VS2026 と .NET Framework 4.8（x64）で、次を確かめる。問題が出たら、標準の Chart と間引きの組み合わせを検討し直す。

1. ビルドして、解析の画面（並べ方は ~~[2026-11-30_ui-layout.md](2026-11-30_ui-layout.md) で検討中~~ → 案 E に決定。[ADR-008](../decisions/ADR-008_screen-layout.md)）に表示できる。
2. 数百万点を描ける（表示、拡大・縮小の速さ）。
3. ~~PrintDocument から印刷できる。~~ → 印刷は入れないので、確かめなくてよい（[ADR-011](../decisions/ADR-011_spec001-tpcexcel-parity.md)）。
4. 画面なしで PNG に描ける。

→ 2026-11-30 に VS2026 で、4 を確かめた（ScottPlot 5.1.59 で 200 万点を約 0.3 秒）。ScottPlot.WinForms を使う exe のビルドも通った。1〜3 は、画面に出して人が見る必要があるので、まだ確かめていない（ADR-007「開発機での確認」）。

調べた資料: [NuGet: ScottPlot.WinForms](https://www.nuget.org/packages/ScottPlot.WinForms)、[ScottPlot の変更履歴](https://scottplot.net/changelog/)、[ScottPlot issue #3526](https://github.com/ScottPlot/ScottPlot/issues/3526)、[NuGet: WinForms.DataVisualization](https://feed.nuget.org/packages/WinForms.DataVisualization)、[NuGet: OxyPlot.WindowsForms](https://www.nuget.org/packages/oxyplot.windowsforms)、[Syncfusion Community License](https://www.syncfusion.com/products/communitylicense)。

### 実機テスト（ADR-004 で決定）

- 人が安全を確かめて許可したときだけ行う。普段のテストとは別の分類にする。
- 軸の動作は人が別のツールで行い、テストのコードはロギングのコマンドだけを使う。
- モックでは再現しきれない、読み出しの遅れ、短い制御周期でのバッファの埋まり方、実際のサーボの応答を確かめる。

## 未決事項

- [x] **E2E と原則 I の関係** → 通信ライブラリを呼ぶ部品を含まないモック専用の exe に限り、人の確認なしに起動してよい（[ADR-005](../decisions/ADR-005_e2e-mock-exe.md)、2026-11-30 Shunsuke）。constitution 原則 I を 2.0.0 に改定した（PR #1 で `develop` にマージ済み）。
- [x] **E2E のツール** → FlaUI（2026-11-30 Shunsuke。上の「E2E のツール」）。
- [x] **単体テストのフレームワーク** → NUnit（2026-11-30 Shunsuke。上の「単体テストのフレームワーク」）。VS2026 で動くかは、ソリューションを作るときに試す。
- [x] **VS2019 を使い続けるか** → VS2026 Community に移す（2026-11-30 Shunsuke。[ADR-007](../decisions/ADR-007_vs2026-community.md)、constitution 2.1.0）。以下は検討したときの記録。VS2019 は 2024 年に通常のサポートが終わり、延長サポートの期間に入っている。新しいテストの道具は VS2022 以降を前提にすることが増えていて、「VS2019 で動くか」が毎回の確認事項になる。実際に、画像の比較の第一候補だった Verify は、VS2019 では使えない見込みで見送った。constitution の「技術的な制約」（VS2019、MSBuild 16.x）に関わるので、変えるなら ADR を書いて改定する。
- [ ] **画像の比較に Verify を使うか**。VS2026 に移すので、Verify（.NET SDK 9.0.301 以上が前提）が使えるようになる見込み。自前の比較のままにするか、ソリューションを作るときに検討し直す。
- [ ] **CI の実行場所**。UI Automation は、ログインした画面のある環境でないと動かない。GitHub Actions の Windows ランナーなら動く。社内 GitLab で自前の Windows ランナーを使う場合は、ランナーをサービスではなく、ログインしたセッションで動かす必要がある。
- [x] **画像の比較** → 当面は自前の比較（System.Drawing）。大部分はグラフに渡すデータを比べ、画像の比較は少数に絞る（2026-11-30 Shunsuke。上の「画像の比較」）。VS2026 に移すので（ADR-007）、Verify を使うかは下の未決事項「画像の比較に Verify を使うか」で検討する。
- [ ] **グラフの部品**。ScottPlot 5 を第一候補にした（上の「グラフの部品」）。ソリューションを作るときに試し、`/speckit-plan` で決める。
- [x] **通信ライブラリ（DLL）は 32 ビットか 64 ビットか** → 両方の版があるので、64 ビット版を使い、アプリも 64 ビット（x64）で作る（2026-11-30 Shunsuke。[sdk.md](../../03_reference/rtmc64/sdk.md)）。メモリの約 2 GB の制限はなくなり、SkiaSharp のネイティブの DLL も 64 ビット用を同梱する。テストのプロジェクトも x64 で動かす。
- [x] **.NET Framework の版との相性** → .NET Framework 4.8 に決定（2026-11-30 Shunsuke。[ADR-009](../decisions/ADR-009_wpf-netfx48.md)）。FlaUI 5.0.0 の前提（4.8 以上）を満たす。NUnit は最新が 5.0.0 になっていたが、.NET Framework 用の版があり、4.8（x64）で動いた（[2026-11-30_ui-layout.md](2026-11-30_ui-layout.md)「開発機での確認」）。Verify を使う場合は、その対応版をソリューションを作るときに確かめる。
- [x] **大きなデータでの速さの目標** → 1 系列 100 万点で、読み込み 10 秒以内、目盛を変えたときの描き直し 1 秒以内。目安の基準とし、テストで目標と実際が大きく離れたら考え直す（2026-12-01 Shunsuke。spec 001 の SC-005）。以下は決める前の記録。点数の上限をなくしたので（[ADR-006](../decisions/ADR-006_no-point-limit.md)）、数百万点のデータもありうる。何点を何秒で読み込めるか、目盛を変えたときなどの画面の操作がどれくらいで反応するかを、spec 001 の受け入れ条件に数値で書くか。spec 001 の `/speckit-clarify` で決める（2026-12-01 Shunsuke）。
- [ ] **実機テストの進め方の細部**（ADR-004 の「影響」）。分類の付け方、実行の指定のしかた、実行の記録の残し方。`/speckit-plan` で決める。

## メモ

- 2026-11-30: これまでの開発でも、安全な試験機（モータの先に円盤が付いているだけのもの）で、実際のサーボの応答を使ってテストしてきた（Shunsuke）。条件を幅広く振れるので、人の確認を前提に実機テストを認めるほうが効果的。
- 2026-11-30: 動作の指令をテストのコードから送る案（条件を振った試験を丸ごと自動化できる）と、人が別のツールで動かす案を比べ、後者に決めた（Shunsuke）。理由は ADR-004。
- 2026-11-30: E2E のツールの候補を調べ直した。Appium の Windows 用ドライバーが WinCore に入れ替わり、WinAppDriver を使う旧来のドライバーは legacy 扱いになっていた。FlaUI に決めた（Shunsuke）。
- 2026-11-30: 単体テストのフレームワークの候補を調べた。xUnit v3 は公式に VS2022 以降が前提で、NUnit と MSTest も最新版の VS2019 での動作は公式に書かれていない。実機テストに `[Explicit]` を使えることを決め手に、NUnit に決めた（Shunsuke）。
- 2026-11-30: 画像の比較の候補を調べた。Verify の最新版は .NET SDK 9.0.301 以上が前提で、VS2019 では使えない見込み。当面は自前の比較にし、VS2022 以降に移したら Verify を検討することにした（Shunsuke）。
- 2026-11-30: グラフの部品の候補を調べた。32,000 点は古い Excel の制限なのでなくしたい（Shunsuke）→ ADR-006。大量の点を描く前提になったので、ScottPlot 5 を第一候補にした。
- 2026-11-30: VS2019 を使い続けるかを検討し、VS2026 Community に移すことにした（Shunsuke）。会社は Community の使用条件の「enterprise」に当たらない（社員 10 名以下、売上 1.5 億円未満）。→ ADR-007。
