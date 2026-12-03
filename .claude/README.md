# Claude Code 権限設定の説明

[settings.json](settings.json) に書いた権限ルールの意味と、そう決めた理由をまとめています。
settings.json は JSON なのでコメントを書けません。ルールを変えたときは、このファイルも一緒に直してください。

## 前提

- アプリは C# で書き、Visual Studio 2026 でビルドします（[ADR-007](../docs/02_design/decisions/ADR-007_vs2026-community.md)）。
- 開発中も **実機のコントローラ (RTMC64) に DLL 経由で接続しています**。ビルドした exe やテストを動かすと、実機に指令が届くおそれがあります。
- Claude Code は Bash と PowerShell の両方のツールを使えます。そのため、同じ内容のルールを `Bash(...)` と `PowerShell(...)` の 2 通りで書いています。

## 3 つの区分

| 区分 | 動き |
|---|---|
| `allow` | 確認なしで実行します |
| `ask` | 実行する前に、毎回ユーザーに確認します |
| `deny` | 常に拒否します |

どこにも書いていない操作は、既定の動きに従って確認が求められます。
1 つの操作に複数のルールが当てはまるときは、`deny` → `ask` → `allow` の順に優先されます。

## allow（確認なしで実行）

| ルール | 意味・理由 |
|---|---|
| `git status` / `diff` / `log` / `show` / `branch` | 読むだけの git コマンドです。何も変更しないので許可しています |
| `scripts/build.ps1` | ビルド用のスクリプトです（詳しくは下の「ビルドスクリプト」）。ビルドはするが exe は実行しないので、実機には影響しません。Bash からは `powershell -ExecutionPolicy Bypass -File scripts/build.ps1` の書き方、PowerShell からはそれに加えて `./scripts/build.ps1`、`.\scripts\build.ps1` の書き方を許可します（PowerShell からの `-ExecutionPolicy Bypass` の書き方は 2026-12-03 に足した。test.ps1 とそろえるため） |
| `scripts/test.ps1` | 単体テストと ViewModel のテストを実行するスクリプトです（詳しくは下の「テストスクリプト」）。開発→テストを確認なしで進められるように許可しています。実行する DLL を固定し、実機テスト（`TestCategory=Hardware`）を常に除き、exe を起動しないので、実機には影響しません（ADR-004）。E2E はこのスクリプトでは実行しません。許可する書き方は build.ps1 と同じです |
| `.venv/Scripts/python scripts/convert_pdf.py` | PDF マニュアルを Markdown に変換するスクリプトです。作業フォルダの中で完結します |
| `WebFetch(domain:learn.microsoft.com)` | C# や .NET の公式ドキュメントを読めるようにします |

## ask（毎回確認）

### Git の変更系
| ルール | 意味・理由 |
|---|---|
| `git commit` / `push` / `merge` / `rebase` | 履歴を変えたり、リモートに公開したりする操作です。コミットは毎回確認すると決めています |
| `git checkout` / `switch` / `stash` | 作業中の変更が切り替わったり退避されたりして、気づかないうちに作業状態が変わるおそれがあります |

### 実機に影響しうる操作
| ルール | 意味・理由 |
|---|---|
| `*bin*TPCVisualLoggingApp.exe*` | ビルドした通常の exe を実行すると、DLL 経由で実機のコントローラと通信します。以前は `*bin/Debug/*` などフォルダで止めていましたが、テストの DLL のパス（`tests\...\bin\Debug\...`）にも当たり、テストのたびに確認が出たため、exe の名前で止めるように絞りました。**exe の名前（`AssemblyName`）を変えたときは、このルールも直してください** |
| `*vstest.console*`、`dotnet test` | テストを直接実行する操作です。E2E（モック専用の exe を起動して画面を操作する）はここで確認します。実行中にウィンドウが開いてマウスやフォーカスを取るので、人が作業していないことを確かめてから実行します。単体テストは `scripts/test.ps1` を使えば確認なしで実行できます |
| `dotnet run` | exe の実行と同じ理由です |
| `PowerShell(Start-Process:*)` | どのプログラムでも起動できてしまうため確認します |

### パッケージ・依存関係
| ルール | 意味・理由 |
|---|---|
| `dotnet add` / `nuget install` / `Install-Package` | NuGet パッケージを追加する操作です。依存関係を増やすときは人が判断します |
| `packages.config` の Edit / Write | ファイルを直接書き換えてパッケージを追加する経路もふさぎます |
| `.venv/Scripts/pip install` | Python の仮想環境にパッケージを追加する操作です |

### その他
| ルール | 意味・理由 |
|---|---|
| `scripts/build.ps1`、`scripts/test.ps1` の Edit / Write | どちらも確認なしで実行できます。中身を書き換えられると何でも実行できてしまうので、編集だけは確認します |
| `PowerShell(Remove-Item:*)` | ファイルを削除する操作です |
| `PowerShell(Stop-Process:*)` | 動いているプロセスを止める操作です。Visual Studio や通信中のプロセスを巻き込むおそれがあります |

## deny（常に拒否）

| ルール | 意味・理由 |
|---|---|
| `docs/03_reference/*/source/**` の Edit / Write | 原本の PDF マニュアルです（`*` は製品ごとのフォルダ）。変換の元になるので書き換えを禁止しています |
| `docs/03_reference/*/sdk/**` の Edit / Write | 製品のソフトウェアパッケージ（ライブラリ本体、ヘッダーなど）です。購入した人だけが入手できる原本なので、書き換えを禁止しています。Git にも入れません（`.gitignore`）。置き場所の説明は、`sdk/` の外の `sdk.md`（例: `docs/03_reference/rtmc64/sdk.md`）に置きます |
| `git push --force` / `-f` | リモートの履歴が壊れます |
| `git reset --hard` / `git clean` | まだコミットしていない作業が消え、元に戻せません |
| `rm -rf` | まとめて削除する操作で、元に戻せません |
| `.env`、`.env.*`、`*.pfx`、`*.snk` の Read | パスワードや署名用の鍵など、機密情報が入るファイルです |

> **注意:** シェルコマンドの deny は前方一致で判定するので、完全ではありません。
> 例えば `git push origin main --force` のように順番を変えると通ってしまいます。最後の守りは、人が確認することです。

## ビルドスクリプト（scripts/build.ps1）

MSBuild は PATH に入っていないので、このスクリプトで VS2026 の `MSBuild.exe` を探してビルドします。

```powershell
.\scripts\build.ps1                          # Debug ビルド（.sln か .slnx を自動で探す）
.\scripts\build.ps1 -Configuration Release
.\scripts\build.ps1 -Solution src\Foo.sln -Platform x64
```

- MSBuild はまず vswhere で VS2026（18.x）を探します。見つからなければ、VS2026 の既定のインストール先（`Program Files\Microsoft Visual Studio\18` か `2026` の下）を順に探します。VS2026 がなければ、エラーで止まります。
- ビルドだけを行い、exe は実行しません。
- Windows PowerShell 5.1 で日本語が化けないよう、**BOM 付きの UTF-8** で保存しています。編集するときもこの形式を保ってください。

## テストスクリプト（scripts/test.ps1）

単体テストと ViewModel のテスト（quickstart の段 1・2）を、VS2026 の `vstest.console.exe` で実行します。

```powershell
.\scripts\test.ps1                                       # 単体テストをすべて実行する
.\scripts\test.ps1 -Build                                # 先に build.ps1 で Debug|x64 をビルドしてから実行する
.\scripts\test.ps1 -Filter "FullyQualifiedName~Linearity" # vstest の /TestCaseFilter の書式で絞る
```

- 実行する DLL は `tests\TpcVisualLogging.UnitTests\bin\Debug\net48\TpcVisualLogging.UnitTests.dll` に固定しています。引数で別の DLL は指定できません。
- 絞り込みには、常に `TestCategory!=Hardware` を付けます。`-Filter` に `Hardware` を含めると、実行せずに止まります（ADR-004）。
- **実機テストを足すときは、`[Category("Hardware")]` と `[Explicit]` の両方を付けてください。** 分類を付け忘れると、このスクリプトで確認なしに実行されてしまいます。
- E2E は実行しません。E2E は `vstest.console.exe` を直接呼ぶので、毎回確認が出ます。
- build.ps1 と同じく、**BOM 付きの UTF-8** で保存しています。

## 個人用の設定

自分だけで使う許可は `.claude/settings.local.json` に書きます（Git では共有しません）。
チーム全員に関係するルールは settings.json に書き、このファイルも直してください。

## 設定が効いているか確かめる

Claude Code で `/permissions` を実行すると、読み込まれているルールの一覧が表示されます。
