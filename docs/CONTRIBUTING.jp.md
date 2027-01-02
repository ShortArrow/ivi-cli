[English](CONTRIBUTING.md) | **日本語**

# ivi-cli への貢献ガイド

貢献をご検討いただき、ありがとうございます。本ファイルは **ナビゲーションハブ** であり、各トピックはその領域を統括する Architecture Decision Record (ADR) へリンクします。方針の記載先を ADR に一本化するため、ここには方針を重複して記載しません。

## はじめに

```sh
git clone https://github.com/ShortArrow/ivi-cli.git
cd ivi-cli
dotnet tool restore
dotnet restore --locked-mode
dotnet build
dotnet test --filter "Category!=Integration"
```

最初の `dotnet build` で `dotnet husky install` が実行され、ローカル hooks が有効になります。

## ブランチ運用とコミット

GitHub Flow（単一の `main`、短命の topic branch、squash-merge、Conventional Commits）— [ADR 0022](adr/0022-branching-strategy.md) を参照。

## ローカル hooks

Husky.Net の pre-commit が CSharpier を実行します。pre-push では、`origin/main` を比較対象として、[ドキュメント](#ドキュメント) で説明する文書の検査を実行します。事前に fetch してください。push 時にはビルドとテストを実行しません。ビルドとテストは CI（`pr.yml`）で実行します。[ADR 0025](adr/0025-dev-automation-hooks.md) を参照してください。

## CI ゲーティング

`pr.yml`（PR）、`nightly.yml`（スケジュール、Integration を含む）、`release.yml`（tag 起動）— [ADR 0020](adr/0020-ci-cd-strategy.md) を参照。`docs-sync-check` ジョブでは、英語版と日本語版の両方を含め、変更に合わせて文書を更新することを必須としています（[ドキュメント](#ドキュメント) を参照）。

## 依存パッケージの追加

PackageReference を 1 つ増やすことは、再配布義務を 1 つ増やすことでもあります。そのアセンブリは release アーカイブ・コンテナイメージ・tool パッケージのいずれでも `ivicli` と並んで配布されます。同じ PR で `THIRD-PARTY-NOTICES.md` にエントリを追加してください。`notices-sync` ジョブは、`THIRD-PARTY-NOTICES.md` と `src/IviCli.Cli/packages.lock.json` を突き合わせます。記載漏れがある場合や、パッケージの削除後もエントリが残っている場合は、ジョブが失敗します。ライセンスはパッケージではなくプロジェクト本体から読むこと — NuGet のメタデータにライセンスを一切宣言していない依存が複数あります。[ADR 0046](adr/0046-licensing.md) を参照。

## ドキュメント

リポジトリの文書は英語版を正本とします。PRD・README・本ファイルには、言語切り替え用のヘッダー（`**English** | [日本語](...)`）を付けた日本語版（`*.jp.md`）が必要です。[ADR 0024](adr/0024-documentation-policy.md) を参照してください。

文書は、それが説明するコードと同じ PR で変更します。`.github/scripts/docs-follow.sh` は、次のときに PR と push を失敗させます。

- PRD・README・本ファイル・conformance 文書・ガイド `simulated-or-real` のいずれかで、一方の言語版だけが変更されたとき（相手の言語版に反映する内容がなければ、片方のページだけを変更できます。コミットの題名の末尾に、日本語版なら `[jp-only]`、英語版なら `[en-only]`、どちらにも使える印として `[wording-only]` を付けます。ページごとに判定し、マージを除き、そのページに触れたすべてのコミットに、そのページの言語に使える印が必要です）
- `src/` に `feat`・`fix`・`perf` のいずれかに該当する変更、または破壊的な変更を加えたのに、`docs/CHANGELOG.md` の `[Unreleased]` に記載がないとき
- `docs/cli-reference.md` が変わったのに PRD と CHANGELOG が変わっていないとき、またはコマンドが増減したのに README のコマンド一覧が変わっていないとき
- `*FormatterTests.cs` で出力の期待値を変更したのに、PRD と CHANGELOG が更新されていないとき

`docs/cli-reference.md` は生成物です。コマンド・引数・オプション、またはそれらの `--help` の説明文を変更したら、`IVICLI_UPDATE_CLI_REFERENCE=1 dotnet test --project tests/IviCli.Cli.Tests -- --filter-class "*CliReferenceTests"` を実行し、`docs/cli-reference.md` をコミットしてください。どの文書も説明していない変更では、コミットメッセージに `Docs-Unaffected: <理由>` という行を足してください。検査時に、レビュー担当者向けにその理由が表示されます。検査では、文書が変更されたかどうかだけを確認します。内容が正しいかどうかは、レビューで確認します。

## アーキテクチャ

Clean Architecture + DDD + handler レベル CQRS（[ADR 0003](adr/0003-architecture-style.md)）を `src/` および `tests/` の層アセンブリ群（[ADR 0021](adr/0021-repository-layout.md)）として実装。DI composition は [ADR 0010](adr/0010-dependency-injection.md) を参照。`tests/IviCli.Cli.Tests/Architecture/` の NetArchTest スイートが PR ごとに依存方向を検証します。

## テスト

xUnit v3 + Shouldly + Testably.Abstractions。テストは `src/` と 1 対 1 で対応する構成にします（`IviCli.<Layer>.Tests`）。挙動変更には TDD（Red → Green → Refactor）を採用してください。

[user-behaviour.md](user-behaviour.md) にはユーザーが行うことと期待される結果が記載されており、「Pinned by」列には各行のテストが記載されています。実際の `ivicli` を使って行を再現するテストには `[Trait("UserAction", "<row ID>")]` が付き、その行にはそのテストを記載する必要があります。行には通常のテストを記載することもでき、そのテストにはこの trait は付きません。テストの完全な名前は `Class.Method` として記載し、テストクラス全体を記載する場合はクラス名だけを記載します。テストの名前を変更した場合は、同じプルリクエストで、そのテストを記載している行も更新します。`.github/scripts/user-behaviour-trace.sh` は `pr.yml` によって実行され、存在しない名前、行に記載されていない trait 付きテスト、または同じ ID を持つ二つの行があると失敗します。このチェックでは、テストが行の内容をアサートしているかどうかは分からないため、その確認はレビューで行います。

Integration テストには `[Trait("Category", "Integration")]` を付与します。Integration テストは PR ビルドでは既定でスキップされ、`nightly.yml` で実行されます。

## 品質保証とサポート範囲

各リリースで検証する内容、pre-1.0 の互換性契約、動作確認済み計測器に関する方針、サポート水準については、[ADR 0047](adr/0047-quality-assurance-and-support-scope.md) を参照してください。プラットフォームカバレッジ（出荷 RID ごとのネイティブテスト + スモーク）— [ADR 0016](adr/0016-cross-platform-policy.md) を参照。脆弱性は public issue ではなく [SECURITY.md](../SECURITY.md) を通して報告してください。

## ADR

採択された決定はすべて [`docs/adr/`](adr/) に記録します。ADR には現在有効な決定を記載します。決定が変わったときは、新しい ADR で置き換えず、通常の PR で既存の ADR を書き直します。規約は [ADR 0000](adr/0000-adr-policy.md) にあります。
