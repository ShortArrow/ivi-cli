[English](../README.md) | **日本語**

# ivi-cli

[![Ask DeepWiki](https://deepwiki.com/badge.svg)](https://deepwiki.com/ShortArrow/ivi-cli)

`ivi-cli` は、VISA/IVI 経由で計測器を管理・診断・操作する統合 CLI です。

> ステータス: **v0.6.0（pre-1.0.0）。** 以下の機能を実装済みです。
>
> - CLI のコア機能
> - HiSLIP / VXI-11 / SOCKET ゲートウェイ
> - シナリオ駆動の mock-VISA コンテナ（ghcr.io/shortarrow/ivi-cli-mock）
> - モックを USB 計測器または COM ポートとして認識させる USB/IP ゲートウェイ
> - シリアル計測器への対応（VISA ランタイムの有無を問わない）
> - 管理用 HTTP / WebSocket API（PAT + TLS + 監査）
> - OpenTelemetry
> - LAN および USB 機器の検出（LXI mDNS + VXI-11 ブロードキャスト、インストール済みの VISA ランタイムを介した USB 機器の検出、`--port` で有効にするソケットスキャン）
>
> 1.0.0 までは破壊的変更の可能性が残ります。[CHANGELOG.md](CHANGELOG.md) も参照。

## ハイライト

- **状態保持型・VISA ネイティブな CLI**
  - **シェルのカレントディレクトリのような「現在の機器」。** `ivicli visa add psu1 <resource>` でエイリアスを一度登録します。次に、`ivicli visa use psu1` で `psu1` を *現在の機器* に設定します。以降の `visa query` / `write` / `script` では、VISA リソースもエイリアスも指定する必要がありません。
  - **VISA 互換。** 標準的な `TCPIP::` / `USB::` / `GPIB::` / `ASRL::` のリソース文字列を独自構文なしで扱います。`USB::` を使用するには、VISA ランタイムがインストールされている必要があります。リソース文字列でシリアルポートを直接指定する場合（`ASRL/dev/ttyUSB0::INSTR`、`ASRLCOM3::INSTR`）、VISA ランタイムは不要です。`ASRL1::INSTR` がこのマシンのどのポートに対応するかは、`visa asrl add` で登録します。
  - **自動化指向。** stdout にはデータ（`--json` を含む）を出力し、stderr にはログを出力します。終了コードは POSIX の慣習に従います。bash / zsh / PowerShell のシェル補完もサポートしています。
- **検出と可視化**
  - **自動検出。** `ivicli visa scan` は、LXI mDNS / DNS-SD と VXI-11 portmapper broadcast を使って LAN 上の機器を検出します。応答した機器はすべて一覧表示します。`--add` を付ければそのまま `visa add` でまとめて登録します。
  - **IVI Configuration Store の中身を覗く。** `ivicli driver list` / `ivicli logical list` で `IviConfigurationStore.xml` を読み、インストール済み IVI ドライバ / 論理名を列挙。Configuration Server GUI を開かずに、「機器とは通信できるものの、ドライバが適合しない」といった問題を調査できます。
- **バックエンドとゲートウェイ**
  - **複数のバックエンド。** Local NI-VISA / HiSLIP / VXI-11 / raw TCP SOCKET / シリアルポート / Fake（プログラム可能、シナリオ再生対応）/ Replay（厳密な決定論的再生）を、単一の `IIviBackend` ポートを介して提供します。
  - **ゲートウェイサーバ。** ローカル計測器を HiSLIP (`TCPIP::host::hislip0::INSTR`) または raw socket で公開できます。テストを再デプロイすることなく、リモートの PyVISA / NI-VISA クライアントからその計測器を操作できます。
- **ハードウェアなしでテスト**
  - **モック計測器を動かす。** `Fake` バックエンドは、*シナリオ*に従って SCPI に応答します。シナリオは `query → response` ルールの集合です。各ルールには、サービスリクエストを発生させるステータスバイトも指定できます。`ivicli` や自作の VISA アプリは、実機を使わずにモックと通信できます。
  - **モックを USB 経由で接続する。** `usbip` ゲートウェイは、シナリオを設定したデバイスを USB/IP で公開します。usbip-win2（Windows）や `vhci-hcd`（Linux）で接続すると、ホストの USB スタックとベンダー製の VISA は、そのデバイスを USBTMC 計測器（`USB0::0x1209::0x0001::<device>::INSTR`）として認識します。CDC-ACM プロファイルなら普通の COM ポートです。
  - **記録と再生。** 実機とのセッション（`IVICLI_CAPTURE=<path>`）または SCPI スクリプトの実行内容（`mock scenario record --from-script foo.scpi`）をシナリオに記録できます。`mock scenario activate <scenario> --for <device>` を実行すると、機器の代わりにシナリオが応答します。このため、回帰テストに実機は不要です。
  - **SCPI スクリプトの実行と Lint。** `visa script foo.scpi` は、現在の機器に対して `.scpi` ファイル（[SCPI](https://www.ivifoundation.org/downloads/SCPI/scpi-99.pdf) コマンドと ivi-cli 独自のインラインアサーション）を実行します。`visa lint foo.scpi` は、実行前に未知の SCPI ルート（IEEE 488.2 + SCPI core）を検出します。
  - **監査向け。** `IVICLI_CAPTURE=<path>` を設定すると、すべてのバックエンド操作が NDJSON ログに逐次記録されます。記録内容は `tail -f path | jq` で後から確認できます。また、`ivicli mock received <device> --match ':VOLT'` を使うと、モックに実際に届いた SCPI 書き込みをアウトオブバンドで確認できます。この方法は、テストが独自の VISA スタックを介してモックを操作する場合に有効です。
- **コントロールプレーン（HTTP / WebSocket API）**
  - **JSON HTTP API。** `ivicli api start` で JSON HTTP API を `http://127.0.0.1:8080/v1` に公開（`/openapi/v1.json` 付き）。AI エージェント、ダッシュボード、CI スクリプトから、VISA を直接使わずにデバイスの一覧取得、SCPI クエリの送信、ステータスの取得ができます。
  - **ブラウザ向けストリーミング。** `ws://127.0.0.1:8080/v1/devices/{name}/visa` に WebSocket で接続し、`{op:'query',scpi:'…'}` フレームを送信すると、`{event:'response',…}` の形式で応答を受け取れます。ダッシュボードや AI エージェントのランタイム向け。
  - **API のアクセス制限。** `ivicli api token create` で PAT を生成（表示は 1 回限り、保存されるのはハッシュのみ）。HTTP では `Authorization: Bearer …`、WebSocket では `ivi-cli-pat.<token>` サブプロトコルを使ってトークンを検証します。このため、ループバック以外のアドレスにも安全にバインドできます。

## インストール

```sh
# self-contained single-file バイナリ。.NET のインストールは要りません。
# GitHub Releases から各 OS / arch のアーティファクトを取得してください。

# .NET tool。必要なのは ASP.NET Core 10 ランタイムで、
# base ランタイムだけでは起動しません（`ivicli api start` が
# ASP.NET Core のリスナーを内包するため）。
dotnet tool install -g ivi-cli
```

各リリースでは、`win-x64` / `win-arm64` / `linux-x64` / `linux-arm64` / `osx-x64` / `osx-arm64` 向けのバイナリを提供します。

[インストールガイド](guides/install.md)では、mise やコンテナを使った導入方法を説明しています。ランタイムを別々のパッケージで提供するディストリビューションもあります。こうした環境で `No frameworks were found` と表示された場合の対処方法も紹介しています。

## クイックスタート

```sh
# 1. 計測器を登録
ivicli visa add psu1 TCPIP0::192.168.0.10::inst0::INSTR
ivicli visa use psu1

# 2. 通信
ivicli visa query "*IDN?"
ivicli visa write "OUTP ON"

# 3. 実機からシナリオを記録し、シナリオに応答させ、そのあと実機に戻す
echo '*IDN?' > smoke.scpi
ivicli mock scenario record psu1-smoke --from-script smoke.scpi
ivicli mock scenario activate psu1-smoke --for psu1 &&
  ivicli visa query "*IDN?"
ivicli mock scenario deactivate --for psu1

# 4. 登録したすべての計測器をライブ表示で監視（Ctrl+C で終了）
ivicli visa watch --interval 500

# 5. リモートクライアント用に HiSLIP で公開
ivicli server add hislip-srv --type hislip --port 4880
ivicli server route add hislip-srv hislip0 psu1
ivicli server start hislip-srv
```

設定ファイルは OS ごとに XDG 風のパスに置かれます:

| OS | 既定パス |
| --- | --- |
| Linux | `$XDG_CONFIG_HOME/ivi-cli/config.toml`（既定で `~/.config/ivi-cli/config.toml`） |
| macOS | `~/.config/ivi-cli/config.toml` |
| Windows | `%LOCALAPPDATA%\ivi-cli\config.toml` |

環境変数 `IVICLI_CONFIG` で上書き可能です。

## すぐ試す — ハードウェア不要

### 1. コンテナの中で

計測器の役をするコンテナを起動します。`ivicli` はコンテナに入っているため、この手順で必要なのは Docker だけです。ここではコンテナ名を `bench` とします。

```sh
docker run -d --name bench -p 4880:4880 -p 5025:5025 ghcr.io/shortarrow/ivi-cli-mock:latest
```

`docker exec` は、そのコンテナの中でコマンドを実行します。計測器が返す内容を選んでから、問い合わせます。コンテナ内での計測器の名前は `mock1` です。

```sh
docker exec bench ivicli mock rule add default --match "MEAS:VOLT?" --respond 3.271
docker exec bench ivicli visa query mock1 "MEAS:VOLT?"
```

```text
3.271
```

コンテナは最初から `*IDN?`、`*RST`、`*OPC?`、`SYST:ERR?` にも応答します。

### 2. 自分のマシンから

ここまでは、すべてコンテナの中で完結しています。選んだ応答を自分のマシンから受け取るには、コンテナを再起動します。ポートの背後にあるサーバーは、起動時に応答を読み込むためです。

```sh
docker restart bench
```

`docker ps` に `healthy` と表示されるまで待ちます。

これで自分のプログラムから `TCPIP::localhost::hislip0::INSTR`（HiSLIP）または `TCPIP::localhost::5025::SOCKET`（raw socket）に接続できます。`ivicli` を自分のマシンに[インストール](#インストール)している場合は、次のコマンドで試せます。`my-meter` は、自分のマシンで計測器に付ける名前です。

```sh
ivicli visa add my-meter TCPIP::localhost::hislip0::INSTR
ivicli visa query my-meter "MEAS:VOLT?"
```

```text
3.271
```

使い終わったら、コンテナを削除します。`my-meter` を登録した場合は、その登録も削除します。

```sh
docker rm -f bench
ivicli visa remove my-meter
```

## VISA 計測器をモックする

VISA 計測器を操作するアプリの開発時に、実機を用意せずにテストしたい場合は、アプリが送信する SCPI コマンドに応答するモックを起動できます。

- **既製のモック計測器を動かす** — 上記のコンテナまたは CLI 単体を使います。
- **自分の計測器用にシナリオを書く** — `*IDN?`・各クエリ・状態遷移をマッピング。
- **モックを公開する** — `ivicli mock serve my-dmm --type hislip` で待ち受けを開始します。接続先のリソースが表示されます。`ivicli mock unserve <name>` を実行すると、`mock serve` で登録したものが削除されます。
- **アプリを接続する** — `ivicli` や任意の VISA クライアントから接続します。NI-VISA / Keysight-VISA を使うアプリの場合は、モックを NI MAX に登録します。

→ 手順は **[Mock a VISA instrument](guides/mock-a-visa-instrument.md)**（英語ガイド）、完全な実例は **[PSU サンプル](samples/psu/)**（drop-in シナリオ + セットアップスクリプト）。

## サブコマンドマップ

| グループ | 動詞 | 用途 |
| --- | --- | --- |
| `visa` | `add` `remove` `list` `use` `current` `scan` `query` `write` `read` `status` `script` `monitor` `watch` `lint` + `asrl add` / `asrl list` / `asrl remove` | 計測器の管理と通信 |
| `mock scenario` | `list` `create` `remove` `show` `activate` `deactivate` `record` `import` + `scene add` / `scene remove` | モックデバイス用シナリオの編集と記録 |
| `mock received` | `<device>` | デバイスが受信した SCPI 書き込みを `IVICLI_CAPTURE` トラフィックログから確認 |
| `mock serve` / `mock unserve` | `<scenario>` / `<name>` | `mock serve` では 1 つのコマンドでシナリオを単一のアドレスに公開し、`mock unserve` では公開時の登録内容を削除 |
| `server` | `add` `remove` `list` `route add` / `route remove` / `route list` `start` `stop` `status` `log` | ゲートウェイサーバのライフサイクル |
| `api` | `start` `stop` `token create` `token list` `token revoke` | Management JSON HTTP API + WebSocket サブプロトコル + PAT 認証 |
| top-level | `doctor` `completion <shell>` | 環境ヘルスチェック + シェル補完 |

## 詳細度 / フォーマットのフラグ

| フラグ | 効果 |
| --- | --- |
| （なし） | Information 以上 |
| `-v`, `--verbose` | Debug 以上 |
| `-vv` | Trace 以上 |
| `-q`, `--quiet` | Warning 未満のログをコンソールに出力しない（ファイル出力には影響なし） |
| `--log-file <path>` | ローテーションするログファイルの出力先を上書き |
| `--log-format human\|json` | コンソールの出力フォーマット（既定値は `human`） |

## シェル補完

```sh
# bash: .bashrc から source
eval "$(ivicli completion bash)"

# zsh: .zshrc から source
eval "$(ivicli completion zsh)"

# PowerShell: $PROFILE から source
ivicli completion powershell | Out-String | Invoke-Expression
```

導入後は、`<Tab>` キーでサブコマンド、オプション、実行時識別子（デバイスのエイリアス、サーバ名、シナリオ名）を補完できます。

## どう繋がるか

`ivicli` は呼び出し側と計測器の間に立ちます。使い方は次の 4 通りです:

**1 · 実機を操作**

```mermaid
flowchart LR
    u["you / CI"] -->|"VISA — NI-VISA / HiSLIP / VXI-11 / SOCKET"| c["ivicli"] --> i["計測器 (LAN, USB/GPIB, シリアル)"]
```

**2 · ハードウェアなしでテスト**

```mermaid
flowchart LR
    u["you / CI"] --> c["ivicli"] -->|"Fake / Replay / mock container"| n["ハードウェアなし"]
```

**3 · ローカル計測器を公開**

```mermaid
flowchart LR
    r["remote PyVISA / NI-VISA client"] -->|"HiSLIP / SOCKET gateway"| c["ivicli"] --> i["ローカル計測器"]
```

**4 · コントロールプレーン**

```mermaid
flowchart LR
    a["AI agent / dashboard / CI"] -->|"HTTP / WebSocket API"| c["ivicli"] --> i["計測器"]
```

内部の層構成はコントリビュータ向けの内容です。これには、Clean Architecture と、アーキテクチャテストで保証する一方向の依存関係が含まれます。利用者向けのこの README では、説明を省いています。

## サポートと品質

**各リリースの検証項目。** `vX.Y.Z` リリースは、タグ付けされたコミットが以下の条件をすべて満たした場合にのみ公開されます。

- 6 種類のバイナリ（win / linux / osx × x64 / arm64）がそれぞれビルドされ、単体テストとアーキテクチャテストに合格していること。さらに、各バイナリについて、**同じ OS とアーキテクチャのネイティブランナー上で**起動時のスモークテストを実施していること。
- モックコンテナが、マルチアーキテクチャイメージのプッシュ前に、amd64 と arm64 **両方の**ネイティブ環境で HEALTHCHECK と SCPI の往復通信のスモークテストに合格していること。
- タグ・プロジェクトバージョン・CHANGELOG エントリの一致。

統合テストスイート（実際のソケットを使ったテスト、PyVISA との相互運用テスト）は、3 種類の OS で毎晩実行されます。このテストの合格はリリースの必須条件ではありません。

**互換性の約束（pre-1.0）。** バージョンが 0.x の間は、**`--json` の出力スキーマ** と **`config.toml` およびシナリオの TOML スキーマ** の 2 項目について互換性を維持します。いずれかの互換性を損なう変更を行う場合は、マイナーバージョンを上げ（0.Y → 0.Y+1）、変更内容を CHANGELOG に明記する必要があります。パッチリリースでは、これらの互換性を維持します。1.0 までは、それ以外の項目（人が読むための出力、ログの文言、管理用 API の構成、コンテナの内部）がどのリリースでも変わる可能性があります。

**動作確認済み計測器。** 実機での動作確認結果は [docs/verified-instruments.md](verified-instruments.md) に記載しています。各記録は確認時点の結果を示しています。一覧にない計測器については、標準規格への準拠を目指し、可能な範囲で対応します。

**サポート。** GitHub Issues で可能な範囲で対応します。SLA はありません。サポート対象は最新リリースのみです。修正は新しいリリースとして提供します。過去のバージョンへのバックポートは行いません。脆弱性については [SECURITY.md](../SECURITY.md) を参照してください。

## ドキュメント

- [PRD](PRD.jp.md) — プロダクト要件
- [Architecture Decision Records](adr/) — 採択済みの意思決定
- [Domain glossary](domain-glossary.md) — ユビキタス言語カタログ
- [規格への準拠](conformance.jp.md) — VISA・VXI-11・HiSLIP への準拠箇所、規格からの逸脱箇所、および規格に定めのない部分に対する ivi-cli 独自の定義
- [Guides](guides/) — タスク指向の how-to。まずは [Mock a VISA instrument](guides/mock-a-visa-instrument.md)。どのコマンドが実機に届くかは [Is this device simulated or real?](guides/simulated-or-real.md) で説明しています
- [Samples](samples/) — ハードウェアなしでテストするための **モック計測器** 一式: そのまま投入できるシナリオ + セットアップスクリプト（例: [PSU モック](samples/psu/)）
- [Contributing](CONTRIBUTING.jp.md) — ローカル開発・ブランチ運用・hooks

## ソースからビルド

```sh
dotnet tool restore
dotnet restore --locked-mode
dotnet build
dotnet test --filter "Category!=Integration"
```

初回に `dotnet husky install` を実行すると、コミット時に CSharpier によるフォーマットチェックがローカルで行われるようになります。ビルドとテストはプッシュ時ではなく CI で実行されます。

## ライセンス

本プロジェクトはデュアルライセンスを採用しています。利用者は以下のいずれかのライセンスを選択できます。

- MIT ライセンス（[LICENSE-MIT](../LICENSE-MIT) または <http://opensource.org/licenses/MIT>）
- Apache License, Version 2.0（[LICENSE-APACHE](../LICENSE-APACHE) または <http://www.apache.org/licenses/LICENSE-2.0>）

貢献者が明示的に別段の定めをしない限り、貢献者が本プロジェクトへの組み込みを目的として意図的に提出した貢献（Apache-2.0 ライセンスに定義される Contribution）は、追加の条項なしに上記のデュアルライセンスで提供されるものとします。
