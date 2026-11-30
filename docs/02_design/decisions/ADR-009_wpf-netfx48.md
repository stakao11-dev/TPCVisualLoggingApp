# ADR-009: 画面は WPF で、.NET Framework 4.8 の上で作る

- **ステータス**: 決定（決定 / 置き換え済み）
- **決定日**: 2026-11-30
- **関係者**: Shunsuke
- **検討メモ**: [2026-11-30_ui-layout.md](../discussions/2026-11-30_ui-layout.md)「UI の技術」「顧客の環境と保守の条件」
- **反映先の仕様**: constitution 2.2.0 の「技術的な制約」（TODO(DOTNET_VERSION) を解消する）。spec には未反映（`/speckit-plan` の前提になる）
- **置き換えた ADR / 置き換えられた ADR**: なし（[ADR-007](ADR-007_vs2026-community.md) が「新しい .NET に移るかは決めない」としていたことを、ここで決める）

## 背景

- constitution は、対象の .NET Framework の版を「未定（TODO(DOTNET_VERSION)）」としていた。UI の技術も決まっていなかった。
- 画面の並べ方は案 E（1 つの解析 + 比べる）に決まり、タブの分割やドッキングの部品は要らなくなった（[ADR-008](ADR-008_screen-layout.md)）。
- 候補は、UI が WinForms、WPF、WinUI 3、.NET が .NET Framework 4.8 と .NET 10（LTS、サポートは 2028 年 11 月 14 日まで）だった。
- 決めるために、次のことを確かめた（2026-11-30 Shunsuke）。
  - 古い PC は想定しない。弊社の主要な製品はすべてイーサネットでつなげるので、新しい PC とコントローラを LAN でつないで使う形を想定する。
  - 顧客の環境は、インターネットにつなげないことがありうる。
  - 2〜3 年ごとにアプリを配り直すのは、頻度が高すぎる。保守も大変になる。
  - 保守する人は、WPF や XAML の経験はない。WinForms が得意というわけでもない。
  - これから開発するときの、テストの工数を減らすことを優先する。

## 決定

- 画面は **WPF** で作る。画面の動き（比べるときに目盛をそろえる、など）は ViewModel に書き（MVVM）、ViewModel は画面を出さずに NUnit でテストする。画面を動かす E2E テスト（FlaUI）は少数に絞る。
- アプリは **.NET Framework 4.8** の上で作る。4.8.1 ではなく 4.8 を対象にする（4.8.1 が入った PC でもそのまま動く）。
- 画面以外の部品（解析、データの保持、取得のインターフェイス、ViewModel など）は、なるべく **.NET Standard 2.0** で作る。あとで新しい .NET に移すときに、作り直すのを画面のプロジェクトだけにするため。どの部品をどう分けるかは `/speckit-plan` で決める。
- アプリは 64 ビット（x64）で作る（これまでの決定どおり。[sdk.md](../../03_reference/rtmc64/sdk.md)）。

## 却下した案と理由

| 案 | 却下した理由 |
|---|---|
| .NET 10 | サポートが 2028 年 11 月に終わる。サポートの切れた .NET で動かし続けないためには 2〜3 年ごとに版を上げて配り直すことになり、頻度が高すぎる。アプリに同梱して配ると、.NET のセキュリティ修正のたびに配り直しが要る。同梱しないと、インターネットにつなげない顧客の PC にランタイムを入れてもらう必要がある。今風の見た目の利点も、WPF の Fluent テーマが .NET 10 でもまだ試験的な扱い（WPF0001）で小さかった |
| WinForms | 画面とロジックが混ざりやすく、画面の動きのテストを E2E に頼りがちになる。テストの工数を減らす、という優先に合わない。見た目も古い |
| WinUI 3 | 新しい .NET が前提で、上の .NET 10 と同じ問題がある。実行に Windows App SDK のランタイムか同梱が要り、開発の道具もまだ発展途中 |

## 影響

- **constitution**: 「技術的な制約」の TODO(DOTNET_VERSION) を「.NET Framework 4.8」に、UI を「WPF」にする改定を行う（2.2.0）。
- **顧客への配り方**: .NET Framework 4.8 は Windows 10（22H2）と 11 に最初から入っているので、exe と、顧客の環境に合う通信ライブラリの DLL を置くだけで動く。インターネットにつながらなくてよい。配布の形の細部は、企画書 10 章の「顧客に提供する場合の形」とあわせて決める。
- **保守**: .NET Framework 4.8 は Windows と同じ間保守され、セキュリティ修正は Windows Update で届く。アプリを .NET の都合で配り直す必要はない。ただし新しい機能は増えないので、新しいライブラリが .NET Framework に対応しなくなることは少しずつ増える。部品を選ぶときは、.NET Framework（または .NET Standard 2.0）に対応しているかを確かめる。
- **新しい C# の機能**: .NET Framework では、新しい C# の機能の一部が使えないか、使うのにひと手間要る。`LangVersion` を latest にして使える範囲で使う。
- **保守する人の学習**: WPF、XAML、MVVM を覚える必要がある。ViewModel の書き方は CommunityToolkit.Mvvm にそろえると、書く量と覚えることが減る（部品の選択は `/speckit-plan` で決める）。
- **開発機での確認（2026-11-30。Claude が作業用フォルダの使い捨てのプロジェクトで確かめた。リポジトリには入れていない）**:
  - 計算の部品と ViewModel（.NET Standard 2.0）、WPF の exe（.NET Framework 4.8、x64）、NUnit のテスト（.NET Framework 4.8、x64）を、VS2026 の MSBuild で警告もエラーもなくビルドできた。exe は x64 で作られた。
  - WPF の exe に、ScottPlot.WPF 5.1.59、WPF UI 4.3.0、通信ライブラリの 64 ビット用の C# 宣言を入れてビルドできた。宣言のファイルは Shift_JIS なので、`CodePage` を 932 にする必要がある。通信ライブラリは呼んでいない。
  - CommunityToolkit.Mvvm 8.4.2 の `[ObservableProperty]` と `[RelayCommand]` が .NET Standard 2.0 で使えた。
  - NUnit 5.0.0、NUnit3TestAdapter 6.3.1、Microsoft.NET.Test.Sdk 18.12.0 で、VS2026 の `vstest.console` から、計算のテストと ViewModel のテストが通った。
  - まだ確かめていないこと: exe を画面に出したときの見た目と動き、FlaUI での操作、通信ライブラリの呼び出し。ソリューションを作るときに確かめる。
- **見直す条件**: 顧客から .NET Framework では困るという声が出たとき、使いたい部品が .NET Framework に対応しなくなったとき、または Microsoft が .NET Framework 4.8 のサポートの終わりを発表したとき。移すときは、画面のプロジェクトを新しい .NET に作り直す。
