# ADR-007: 開発環境を Visual Studio 2026 Community に移す

- **ステータス**: 決定（決定 / 置き換え済み）
- **決定日**: 2026-11-30
- **関係者**: Shunsuke
- **検討メモ**: [2026-11-30_test-strategy.md](../discussions/2026-11-30_test-strategy.md)「VS2019 を使い続けるか」
- **反映先の仕様**: constitution「技術的な制約」（2.1.0 で改定）
- **置き換えた ADR / 置き換えられた ADR**: なし

## 背景

- constitution は「Visual Studio 2019（MSBuild 16.x）で開発する」としていた。開発機には VS2019 Community（MSBuild 16.11）が入っている。
- VS2019 は 2024-04-09 に通常のサポートが終わり、延長サポートは 2029-04-10 まで。アプリを作って保守していく期間の途中で終わる。
- テストの検討で、VS2019 が制約になる場面が続いた。
  - 画像の比較の第一候補だった Verify は、最新版が .NET SDK 9.0.301 以上を前提にしていて、VS2019 では使えない見込み。
  - xUnit v3 の公式のランナーは VS2022 以降。NUnit と MSTest の最新版も、VS2019 で動くかは公式に書かれていない。
  - VS2019 は .NET 5 までしか扱えず、将来新しい .NET に移る道が閉じている。
- 候補は、VS2019 を使い続ける、VS2022（17.14、2032-01 まで）に移る、VS2026（最新の版）に移る、の 3 つだった。VS2026 は .NET Framework 4.8.1、4.8 などを対象にできる（Microsoft の互換性の資料）。

## 決定

- 開発環境を **Visual Studio 2026 Community** に移す。ビルドには VS2026 の MSBuild を使う。
- アプリは今までどおり **.NET Framework** の上で作る（版は constitution の TODO のまま。テストの道具の都合で 4.8 以上が自然）。新しい .NET（8、10）に移るかは、この ADR では決めない。
- **Community を使う条件**: 会社が Community の使用条件の「enterprise」に当たらないこと（2026-11-30 Shunsuke 確認: 社員 10 名以下、売上 1.5 億円未満）。
  - 「enterprise」は、関連会社も含めて、PC か利用者が 250 を超える、または年間の売上が 100 万米ドルを超える組織。enterprise に当たらない組織では、5 人まで Community を使える。
  - 売上の判定は米ドルで行われる。1.5 億円は、1 ドル 150 円なら 100 万ドルちょうど、140 円なら約 107 万ドルで、相場によっては超える。**毎年、関連会社の分も含めて、米ドルに換算して確かめる**。
  - 条件を外れたら、または使う人が 6 人以上になったら、Professional（MSDN のサブスクリプション。人ごとのライセンスで共有はできない）に切り替える。機能の違いはこのプロジェクトではほぼない（VS2026 ではコードカバレッジも Community で使える）。

## 却下した案と理由

| 案 | 却下した理由 |
|---|---|
| VS2019 を使い続ける | 2029-04 にサポートが終わる。新しいテストの道具が使えないか、毎回 VS2019 で動くかを確かめることになる |
| VS2022（17.14）に移る | 2032-01 まで使えるが、すでに次の版（VS2026）が出ていて、今後は修正だけになる。今から移るなら最新の版がよい |
| VS2026 Professional（MSDN）を使う | MSDN のライセンスは人ごとで数に限りがある。会社が enterprise に当たらない間は、Community で足りる |

## 影響

- **constitution**: 「技術的な制約」の「Visual Studio 2019（MSBuild 16.x）で開発する」を、VS2026 に改める。原則ではなく制約の変更なので MINOR（2.0.0 → 2.1.0）。
- **`scripts/build.ps1`**: VS2026 の MSBuild を探すように直す。VS2026 が入っていない PC では、分かりやすいメッセージで止まる。
- **VS2026 のインストール**: 開発機には人が入れる（Community、「.NET デスクトップ開発」のワークロードと .NET Framework 4.8 の開発ツール）。VS2019 と同じ PC に入れられるので、VS2019 を残したまま移れる。
- **テストの検討メモ**: 試すこと（NUnit、ScottPlot）は VS2026 で行う。画像の比較は「VS2022 以降に移したら Verify を検討する」という見直しの条件を満たしたので、Verify を使うかを検討し直す。
- **CI**: ビルド用の PC には Build Tools を使える見込み（Microsoft の資料）。CI を作るときに、Community の条件のもとでの扱いも確かめる。
- **開発機での確認（2026-11-30。Shunsuke が VS2026 Community を入れ、Claude が確かめた）**: 作業用フォルダの使い捨てのプロジェクトで確かめた。リポジトリには入れていない。通信ライブラリは使っていない。
  - VS2026 Community、「.NET デスクトップ開発」、.NET Framework 4.8 の参照アセンブリと SDK、MSBuild が入っている。.NET SDK は 11.0.100。
  - `scripts/build.ps1` が VS2026 の MSBuild を見つけた。インストール先は `C:\Program Files\Microsoft Visual Studio\18\Community`（フォルダ名は 18）。
  - .NET Framework 4.8、x64 で、計算の部品、NUnit のテスト、WinForms の exe（ScottPlot.WinForms を使う）のビルドが通った。
  - NUnit 4.6.0、NUnit3TestAdapter 6.3.1、Microsoft.NET.Test.Sdk 18.12.0 の最新の組み合わせで、VS2026 の `vstest.console` からテストが動いた。許容誤差つきの比較、`[TestCase]`、x64 での実行、`[Apartment(STA)]` を確かめた。`[Explicit]` のテストは普段の実行で飛ばされ、名前を指定したときだけ動いた。
  - ScottPlot 5.1.59 で、200 万点を画面なしで PNG に描けた（約 0.3 秒）。
  - 新しく作るソリューションは `.slnx`（新しい形式）になる（`dotnet new sln` で確かめた）。`build.ps1` が `.sln` と `.slnx` の両方を探すようにし、`.slnx` を VS2026 の MSBuild でビルドできることを確かめた。
  - `dotnet sln` で作ったソリューションには「Any CPU」の構成しかなく、`-Platform x64` を付けるとビルドが失敗した。ソリューションを作るときは、x64 の構成を用意する。
  - 画面に出したときの動き、印刷、FlaUI、Verify はまだ確かめていない。
- **リスク**: VS2026 は出て間もなく、他社の部品のデザイナーとの組み合わせで不具合の報告がある。今の候補の ScottPlot は、もともとデザイナーを使わない。
