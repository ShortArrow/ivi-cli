[English](PRD.md) | **日本語**

---

# PRD (Product Requirements Document)

## 1. 製品概要

`IVI-CLI` は、VISA/IVI ベースの計測器環境を管理・診断・操作するための統合 CLI ツールである。

SCPI 操作だけでなく、VISA/IVI 環境診断・alias 管理・remote instrument gateway・CI/AI integration を統合する。

---

# 2. ゴール

## 2.1 Primary Goals

### G1. VISA/IVI 環境の可視化

CLI から、VISA の実装、デバイス、論理名、およびバックエンドの状態を把握できる。

---

### G2. 計測器操作 UX の改善

操作状態を保持することで、毎回 VISA リソースを入力する必要がない UX を提供する。以下に操作例を示す。

```bash
ivicli visa use psu1
ivicli visa query "*IDN?"
```

---

### G3. Remote Instrument Operation

別の PC に接続された計測器群を、次のように透過的に操作できる。

```bash
ivicli --server lab visa query psu1 "*IDN?"
```

---

### G4. Automation Friendly

CI/CD、PowerShell、bash、Python、AI エージェント、リモートラボに適合する。

---

# 3. 非ゴール

以下は初期スコープ外：

* GUI
* 波形解析
* ドライバ自動生成
* IVI Configuration Store との完全な互換性
* NI MAX 互換 UI
* VISA implementation 自体の提供
* オシロ画面キャプチャ解析

---

# 4. ターゲットユーザー

## Primary

* 計測器制御 / テスト自動化エンジニア
* 組み込み / FPGA 開発者
* SCPI/VISA 利用者

## Secondary

* Remote Lab 管理者
* CI / AI エージェント開発者

---

# 5. コアコンセプト

## 5.1 VISA Resource Compatibility

IVI-CLI は既存 VISA ecosystem との互換性を維持する。

内部では VISA リソース文字列を扱う。ユーザー操作ではエイリアスと論理名を優先する。

---

## 5.2 Alias / Logical Name

長い VISA リソース名を、次のような短い名前に対応付ける。

```text
psu1
scope1
dmm1
```

---

## 5.3 Backend Abstraction

CLI は特定のバックエンドに依存しない。以下のバックエンドを透過的に利用できる。

```text
LocalVisaBackend
HiSlipBackend
Vxi11Backend
SocketBackend
SerialBackend
FakeBackend
ReplayBackend
```

VXI-11クライアントバックエンドは、device_readごとに4096バイトを要求し、1回答あたり最大64回読み取る。要求された量を超えて送信しない計測器からの1回答は最大256 KiBとなり、16 MiBの回答制限は要求より多く送信する計測器にだけ適用される。各RPC応答レコードは、16 MiB にヘッダー用の 4 KiB を足した大きさまでであり、複数のフラグメントに分割された応答レコードは拒否される。open、query、read、write、trigger の実行中に、record limit 超過、answer limit 超過、または複数フラグメントへの分割によって応答が拒否されると、操作は transport error で失敗し、バックエンドはそのセッションを破棄する。close 中に応答が拒否されると teardown は停止し、そのリンクにはそれ以上何も送信せず、接続を解放する。計測器からのエラーコードである error 15 以外の device error 応答ではセッションを破棄せず、クエリ、読み取り、書き込みまたはトリガーの次の呼び出しがそのセッションを使う。error 15 の後は、ADR 0053 §3 に従い、次の操作の前にリンクを破棄して再作成する。

---

# 6. コマンド体系

## 6.1 Command Namespace

```text
ivicli
 ├─ visa      # data plane / VISA transport / SCPI operation
 ├─ server    # gateway / remote instrument publishing
 ├─ mock      # mock scenarios and serving them
 ├─ logical   # logical name management
 ├─ config    # configuration management
 ├─ doctor    # environment diagnostics
 └─ driver    # IVI driver management
```

コマンドを指定せずに `ivicli` を起動すると、最上位のヘルプを標準出力に表示し、終了コード 0 で終了する。存在しないコマンドを指定すると、使用方法のエラー（usage error）となり、0 以外の終了コードで終了する。

---

## 6.2 VISA Operations

### visa scan

```bash
ivicli visa scan                                   # LXI mDNS + VXI-11 broadcast
ivicli visa scan --port 5025 --port 1394           # ローカルサブネットも TCP sweep
ivicli visa scan --port 1394 --host 192.168.0.110  # 既知の単一ホストのみ probe
ivicli visa scan --port 5025 --subnet 10.0.0.0/24  # 明示サブネットを sweep
ivicli visa scan --verbose                         # *IDN? 送信 + 解決した Core port 表示
```

現在見えている VISA resource を列挙。発見結果は host ごとにグループ化され、
1 台のデバイスに対する VXI-11、HiSLIP、SCPI-RAW の各アクセス手段をまとめて表示する。各
host を well-known な計測器ポート（4880・5025・および `--port` 指定分）で
probe し、発見に応答したプロトコルだけでなく、その host が受け付ける全プロトコルを表示する。

`--port <n>`（複数指定可）は、broadcast/mDNS に応答しない raw-SOCKET 計測器
（例：ベンダー固有ポートの Keithley）を見つけるため、ローカルサブネットを
追加で TCP sweep する。sweep はオプトインで `/24` 以下のサブネットに限定。
`--subnet`/`--host` で対象を上書き。`--verbose` は開いている各 SOCKET エンドポイントへ
`*IDN?` を送り機種名を表示する。

USB 計測器はインストール済みの VISA runtime（VISA.NET 共有コンポーネントと
その実装）を通じて列挙する。VISA ランタイムがない環境では、USB 計測器は結果に表示されない。

シリアルポートは `ASRL<port>::INSTR` として一覧に表示する。対応するボードがある場合はボード番号を併記する。対応するボードがない場合は、登録用の `visa asrl add` コマンドを併記する。
`--add` はポート名の形で登録する。一覧には OS が列挙したポートが表示される。`visa scan` はポートを開かず、何も送信しない。そのため、一覧に表示されたポートで計測器が応答するとは限らない。
応答は登録した装置への `visa query` で確かめる。

表示例：

```text
[1] 192.168.0.10
      TCPIP0::192.168.0.10::inst0::INSTR
      TCPIP0::192.168.0.10::hislip0::INSTR
      TCPIP0::192.168.0.10::5025::SOCKET

[2] 192.168.0.110
      TCPIP0::192.168.0.110::1394::SOCKET

[3] ASRL/dev/ttyUSB0::INSTR   (register with: ivicli visa asrl add 1 /dev/ttyUSB0)
```

---

### visa add

```bash
ivicli visa add psu1 TCPIP0::192.168.0.10::inst0::INSTR
ivicli visa add 1 psu1
ivicli visa add dmm1 ASRL/dev/ttyUSB0::INSTR --baud 19200 --read-termination cr
```

VISA resource または scan index から alias を登録する。

シリアルデバイスの回線設定は、`--baud`、`--data-bits`、`--parity`、`--stop-bits`、`--flow-control` で指定する。省略した項目には VISA の既定値（9600 8-N-1、フロー制御なし）が適用される。
`--read-termination` と `--write-termination`（`lf`、`cr`、`crlf`）は、すべてのデバイスで指定できる。これらの設定は、通信方式自体にメッセージの終端を示す仕組みがない SOCKET とシリアル通信で有効になる。

`MOCK::INSTR` は受け付けない。このリソースのデバイスを登録するのは `mock serve`
だけである。

---

### visa asrl

```bash
ivicli visa asrl add 1 /dev/ttyUSB0
ivicli visa asrl list --json
ivicli visa asrl remove 1
```

`ASRL1::INSTR` のようなシリアルのボード番号が、このマシンのどのポートを
指すかを登録する。ボードが未登録の `ASRL1::INSTR` デバイスは、VISA runtime
があればそれを通じて開く。

---

### visa list

```bash
ivicli visa list
```

登録済みの VISA ターゲットを一覧表示する。シリアルデバイスについては回線設定も表示する。終端文字が設定されているデバイスについては、その終端文字も表示する。

---

### visa use

```bash
ivicli visa use psu1
ivicli visa use 1
ivicli visa use psu1 --default
```

current VISA target を設定する。

`--default` を指定した場合、default target として永続化する。

---

### visa current

```bash
ivicli visa current
```

現在選択中の target を表示する。

---

### visa query

```bash
ivicli visa query "*IDN?"
ivicli visa query psu1 "*IDN?"
```

SCPI query を送信し、応答を表示する。

---

### visa write

```bash
ivicli visa write "OUTP ON"
ivicli visa write psu1 "OUTP ON"
```

SCPI command を送信する。

---

### visa read

```bash
ivicli visa read
ivicli visa read psu1
```

現在の VISA session から応答を読み取る。

---

### visa status

```bash
ivicli visa status
ivicli visa status psu1
```

VISA ターゲットの接続状態、応答時間、IDN を表示する。

---

### visa watch

```bash
ivicli visa watch                 # 登録された全デバイスを 1 秒間隔
ivicli visa watch psu1 dmm1 --interval 500
ivicli visa watch --plain --count 3
ivicli visa watch --json | jq
```

登録済みの全デバイス、または指定した一部のデバイスについて、オンライン状態、応答時間、直近の IDN 応答をリアルタイムで表示する。既定は Spectre.Console のライブテーブル。`--plain` は CI / ログ取込み向けに ANSI レスのスナップショットを 1 tick ごとに、`--json` は 1 tick = 1 NDJSON オブジェクトを stdout に書く。Ctrl+C で終了。

---

### visa lint

```bash
ivicli visa lint smoke.scpi
ivicli visa lint smoke.scpi --json | jq
```

`.scpi` スクリプトを実行せずに静的解析する。IEEE 488.2 および SCPI Volume 1 で定義されていないコマンドルートを検出する。v1 はルートレベルの不整合のみ報告。フルコロンパス検証 / パラメータ構文検証は延期。ベンダー固有拡張は対象外。終了コード: ファイル IO / パース失敗 → usage error、`Error` レベルの finding があれば generic failure、warning のみは 0。

---

## 6.3 Server Operations

`server` 名前空間は、リモート計測器ゲートウェイの制御プレーンであり、ローカルの VISA リソースを公開・管理する。

### server start

```bash
ivicli server start
ivicli server start --protocol hislip
```

gateway server を起動する。

---

### server stop

```bash
ivicli server stop
```

gateway server を停止する。

---

### server status

```bash
ivicli server status
```

server 状態と公開 route を表示する。

---

### server route list

```bash
ivicli server route list
```

```text
[hislip0] -> psu1
[hislip1] -> dmm1
```

---

### server route add

```bash
ivicli server route add hislip0 psu1
```

公開する計測器のエンドポイントをローカルデバイスに紐付ける。

---

### server route remove

```bash
ivicli server route remove hislip0
```

route を削除する。

---

## 6.4 Diagnostics

### doctor

```bash
ivicli doctor
```

以下を診断：

* IVI Shared Components
* VISA DLL
* VISA implementation
* PATH
* Backend selection

---

### visa traffic capture

`IVICLI_CAPTURE=<path>`（絶対パス、または rolling-log ディレクトリからの相対パス）を設定すると、CLI 全体の backend 操作が UTF-8 NDJSON ファイルにストリームされる。1 行 1 イベントで、`timestamp` / `device` / `op` (`Open` / `Close` / `Write` / `Query` / `Read`) / `data` / `response` / `ok` / `latencyMs` / `error` を含む。環境変数が設定されていない場合は、オーバーヘッドのない null sink を使用する。監査用 sink で発生したエラーは無視するため、コマンドの実行には影響しない。

---

## 6.5 Driver / IVI Features

`visa` 名前空間は VISA 通信と SCPI 操作を担当する。

メーカー固有 IVI driver / logical name 操作は
`driver` / `logical` 名前空間に分離する。

---

### driver list

```bash
ivicli driver list
```

インストール済みの IVI ドライバを列挙する。

---

### logical list

```bash
ivicli logical list
```

IVI 論理名を列挙する。

---

## 6.6 Mock Operations

`mock` 名前空間では、シナリオの作成（`mock scenario`、`mock scene`、`mock rule`）と提供を行う。本節では、シナリオの提供方法を説明する。

シナリオ、またはシナリオとの紐付けを読み取れないデバイスは、実機に接続しない。コマンドは設定エラーの終了コードで失敗する。ほかのデバイスは接続する。`session.json` と、隣に置く名前の一覧の両方を読み取れないときは、どのデバイスも接続する。HiSLIP のデバイスとプラグインが扱うデバイスには、クライアント側でシナリオが応答することがないため、接続する。`mock scenario remove` は、デバイスに紐付いているシナリオの削除を拒否する。

### mock serve

```bash
ivicli mock serve my-dmm --type socket
ivicli mock serve my-dmm --type hislip --port 4881 --alias dmm
```

既存のシナリオを 1 つのアドレスで提供する。`server start` と同様に、サーバーはフォアグラウンドで動作する。
リソースが `MOCK::INSTR` のデバイスを登録し、そのデバイスにシナリオを紐付ける。次に、そのデバイスへのルートを 1 つ持つサーバーを追加する。最後に、名前とクライアントの接続先リソースを表示する。

`--type` は `socket`、`hislip`、`vxi11`、`usbip` のいずれか。`--port` の既定値は
この順に 5025、4880、1024、3240、`--bind` の既定値は `127.0.0.1`。
`--profile`（`usbtmc` または `cdc-acm`）は `usbip` のルートの USB プロファイルを
決める。デバイスとサーバーには同じ名前を使用する。名前には `--alias` の値を使用する。`--alias` を省略した場合は `mock-<type>-<port>` を使用する。

`MOCK::INSTR` には通信経路がない。このリソースを使用するデバイスは、シナリオが紐付けられている間、そのシナリオに従って応答する。シナリオが紐付けられていない場合は、デバイスを開く処理が失敗する。そのため、通信が実機に届くことはない。
同名のデバイスやサーバーがすでに存在する場合は、登録内容が `mock serve` による登録内容と一致するときに限り再利用する。一致しない場合は、相違点を表示して失敗する。この場合、何も変更しない。サーバーのプロセスが稼働中の場合も処理を拒否する。

---

### mock unserve

```bash
ivicli mock unserve mock-socket-5025
```

その名前のデバイス、そのデバイスとシナリオの紐付け、同じ名前のサーバーとそのルートを削除する。
シナリオは残す。以下のいずれかに該当する場合は、何も削除せずに失敗する。

- デバイスのリソースが `MOCK::INSTR` ではない。
- 別のサーバーがそのデバイスへのルートを持つ。
- サーバーが `mock serve` では追加されないルートを持つ。
- サーバーが稼働している。

---

# 7. Remote Server

## 7.1 Remote Server Strategy

Remote Server は、独自 RPC を第一候補とせず、既存の VISA クライアントから利用できる業界標準プロトコルとの互換性を優先する。

優先順位は以下とする。

```text
1. HiSLIP-compatible server
2. VXI-11-compatible server
3. Raw TCP Socket endpoint
4. IVI-CLI management API
```

`ivicli server` は、単なる独自 gRPC gateway ではなく、既存 VISA client から TCPIP VISA resource として接続できる remote instrument gateway を目指す。

5 番目のサーバー種別である USB/IP デバイスサーバー（§7.7）は、この優先順位の対象外とする。上記の 4 種類はいずれも、TCPIP リソースを開く VISA クライアントを対象とする。一方、USB/IP による公開先は OS の USB スタックである。このため、計測器は LAN 経由の接続先としてではなく、USB ポートに直接接続された機器として認識される。

---

## 7.2 HiSLIP-compatible Server

### 起動

```bash
ivicli server start --protocol hislip
```

または：

```bash
ivicli server serve --protocol hislip
```

### 想定される VISA resource

```text
TCPIP0::192.168.0.50::hislip0::INSTR
```

HiSLIP エンドポイントを IVI-CLI 内部のデバイスレジストリに紐付ける。

例：

```toml
[[servers]]
name = "lab"
type = "hislip"
bind = "0.0.0.0"
port = 4880

[[routes]]
server = "lab"
endpoint = "hislip0"
device = "psu1"
```

---

## 7.3 VXI-11-compatible Server

Batch D で VXI-11 のサーバー側とクライアント側の両方を実装した。`Vxi11GatewayServer` (サーバー) と `Vxi11Backend` (クライアント) が `create_link` / `device_write` / `device_read` / `device_clear` / `destroy_link` ＋併設の portmapper GETPORT をサポートする。Abort / Interrupt チャネル、locking、trigger、本来の port-111 portmapper 通信は引き続き未対応。

```bash
ivicli server start --protocol vxi11
```

---

## 7.4 Raw TCP Socket Endpoint

SCPI over raw TCP socket を提供する。

```bash
ivicli server start --protocol socket --port 5025
```

想定される VISA resource：

```text
TCPIP0::192.168.0.50::5025::SOCKET
```

Raw socket は実装が容易である。一方、ロックや SRQ などの高度な計測器制御には制限がある。

---

## 7.5 IVI-CLI Management API

HiSLIP / VXI-11 / Socket は既存 VISA client 互換のために提供する。

一方、以下の管理機能は独自の管理 API として提供する。

* device registry
* alias / logical name 管理
* route 管理
* status / monitor
* audit log
* authentication
* JSON output
* AI エージェントとの連携

**Batch I で HTTP JSON として実装済み**。ASP.NET Core minimal API を CLI プロセス内に埋め込む形で動作し、`ivicli api start [--port 8080] [--bind 127.0.0.1]` で起動する。v1 エンドポイント: `GET /v1/{devices,servers,scenarios}` + `GET /v1/devices/{name}/status` + `POST /v1/devices/{name}/{query,write}` + `GET /openapi/v1.json` + `GET /healthz`。v1 は既定で loopback バインド。認証 / server lifecycle 系エンドポイント / scenario import / gRPC は v2。

**Batch J で WebSocket サブプロトコルを追加**: `ws://host:port/v1/devices/{name}/visa` は `{op,scpi}` フレームを受け取り `{event:response|ack|error,...}` を返す。ブラウザ / AI agent ランタイム / ダッシュボード向け。

**Batch K で PAT 認証を追加**。トークンは `ivicli api token create` で生成する。HTTP では `Authorization: Bearer <token>`、WebSocket では `Sec-WebSocket-Protocol: ivi-cli-pat.<token>` を使用してトークンを検証する。ループバック以外のアドレスにバインドする場合は、トークンが 1 個以上必要である。ただし、`--allow-anonymous` を指定した場合は、この要件を適用しない。スコープ / mTLS / 有効期限 / 監査ログは v2。

---

## 7.6 Remote Access from IVI-CLI

IVI-CLI 自体は、標準の VISA リソースと管理 API の両方を扱える。

```bash
ivicli --server lab visa query psu1 "*IDN?"
```

内部的には、設定に応じて以下のいずれかを利用する。

```text
Data Plane:
- local VISA
- HiSLIP VISA resource
- VXI-11 VISA resource
- raw TCP SOCKET resource

Control Plane:
- IVI-CLI management API
```

---

## 7.7 USB/IP Device Server

LAN gateway は client の socket までしか届かない。ベンダーの VISA ランタイムによる USB 列挙を通じて計測器にアクセスするコードも、COM ポートを開くコードも、LAN ゲートウェイを使用しない。実機のない試験環境では、これらのコードを検証できない。`usbip` サーバーは、この制約を解消する。このサーバーは、登録済みのデバイスを USB/IP プロトコルで公開する。ホスト側の USB/IP クライアントは、そのデバイスを物理的に接続された機器として取り込む。OS がデバイスを列挙する。クラスドライバがそのデバイスにバインドされる。VISA ランタイムは実機とともにそのデバイスを一覧表示する。

client は host 自身のツール — Windows なら usbip-win2、Linux ならカーネル内蔵の `vhci-hcd` — であり、IVI-CLI は driver を同梱もインストールもしない。

### 起動

```bash
ivicli server add usb-srv --type usbip     # 3240 で listen
ivicli server route add usb-srv 1-1 dut
ivicli server start usb-srv
```

route の endpoint は LAN address ではなく USB bus id であり、1 route が 1 台のエミュレート device に対応する。

### host からの attach

```bash
usbip attach -r <host> -b 1-1
```

### 想定される VISA resource

```text
USB0::0x1209::0x0001::dut::INSTR
```

シリアル番号にはデバイスのエイリアスを使用する。ホストはこのシリアル番号を使って、公開された複数のデバイスを識別する。ホストがデバイスをどの種類の機器として列挙するかは、ルートの `profile` で決まる。

| Profile | 列挙のされ方 | 到達経路 |
| --- | --- | --- |
| `usbtmc`（既定） | USBTMC-USB488 instrument、VID `0x1209` PID `0x0001` | vendor VISA runtime の USB class driver 経由。SCPI・status byte・service request が通る |
| `cdc-acm` | USB serial device、PID `0x0002` | COM port もしくは `/dev/ttyACM*`。115200 8-N-1、改行区切りで 1 行 1 SCPI |

```toml
[[servers]]
name = "usb-srv"
type = "usbip"
bind = "127.0.0.1"
port = 3240

[[routes]]
server = "usb-srv"
endpoint = "1-1"
device = "dut"
profile = "usbtmc"
```

デバイス 1 台につき、同時に確立できる接続は 1 件に限る。接続中のデバイスに対する追加のインポート要求は拒否する。ネットワーク越しの USB/IP は対象外とする。export の想定先は被試験マシン自身であり、既定の bind も loopback である。[ADR 0049](adr/0049-virtual-usb-mock-instrument.md) を参照。

---

# 8. Configuration

## 8.1 config.toml

すべての OS で、設定ファイルの保存先には XDG 形式のパスを優先して使用する。

```text
~/.config/ivicli/config.toml
```

Windows でも以下を既定値として使用する：

```powershell
$HOME/.config/ivicli/config.toml
```

クロスプラットフォームで設定パスを統一する。

必要に応じて環境変数による override を許可する。

例：

```text
IVICLI_CONFIG
```

---

## 8.2 Example

`config.toml` は静的設定を保持する。

current device / current server 等の動的 session state は state directory に保存する。

`visa use` はセッション状態を更新する。`visa use --default` は `config.toml` の `defaults` を更新する。

例：

```text
~/.local/state/ivicli/session.json
```

---

```toml
[defaults]
server = "local"
device = "psu1"

[[devices]]
name = "psu1"
resource = "TCPIP0::192.168.0.10::inst0::INSTR"
timeout_ms = 3000

[[devices]]
name = "scope1"
resource = "USB0::0x0699::...::INSTR"
timeout_ms = 5000

[[devices]]
name = "dmm1"
resource = "ASRL1::INSTR"
timeout_ms = 2000
read_termination = "\r"
write_termination = "\r\n"

[devices.serial]
baud = 19200

[[asrl]]
board = 1
port = "/dev/ttyUSB0"

[[servers]]
name = "local"
type = "local"

[[servers]]
name = "lab"
type = "hislip"
host = "192.168.0.50"
port = 4880
```

`devices` / `servers` / `routes` は table key に動的名称を埋め込まず、array of tables として定義する。

```toml
[[devices]]
name = "psu1"
resource = "TCPIP0::192.168.0.10::inst0::INSTR"
```

array of tables を採用し、schema 化・validation・rename を容易にする。

---

# 9. 出力モード

## Human-readable

```bash
ivicli visa status
```

## JSON

```bash
ivicli visa status --json
```

CI / AI エージェント向け。

---

# 10. システムアーキテクチャ

```text
                    Control Plane
┌─────────────────────────────────────────────────┐
│ config / logical / doctor / server route     │
└─────────────────────────────────────────────────┘
                        ↓
                Management API
                        ↓

                     Data Plane
┌─────────────────────────────────────────────────┐
│ visa query/write/read/status                   │
└─────────────────────────────────────────────────┘
                        ↓
                IIviBackend
                 ├─ LocalVisaBackend
                 ├─ HiSlipBackend
                 ├─ Vxi11Backend
                 ├─ SocketBackend
                 ├─ SerialBackend
                 ├─ FakeBackend
                 └─ ReplayBackend
                        ↓
                    IVI/VISA
```

---

# 11. Naming Conventions

## 11.1 Product Naming

| Purpose      | Name    |
| ------------ | ------- |
| Display Name | IVI-CLI |
| Repository   | ivi-cli |
| Command      | ivicli  |
| Namespace    | IviCli  |

---

## 11.2 Command Naming

command 名は以下を原則とする。

* lower-case
* kebab-case を避ける
* verb-first
* VISA ecosystem terminology を優先

例：

```text
visa scan
visa query
server route add
logical list
```

---

## 11.3 Alias Naming

デバイスのエイリアスと論理名は、短く読みやすいものにする。

推奨例：

```text
psu1
scope1
dmm1
awg1
```

非推奨例：

```text
rackA_main_scope_device
USB_SCOPE_01
```

---

## 11.4 Backend Naming

backend implementation は transport / behavior を明示する。

```text
LocalVisaBackend
HiSlipBackend
Vxi11Backend
SocketBackend
SerialBackend
FakeBackend
ReplayBackend
```

---

# 12. 推奨技術スタック

| Layer           | Technology                                                                        |
| --------------- | --------------------------------------------------------------------------------- |
| Language        | C#                                                                                |
| CLI             | System.CommandLine                                                                |
| Config          | Tomlyn                                                                            |
| Hosting         | Microsoft.Extensions.Hosting                                                      |
| Logging         | Microsoft.Extensions.Logging                                                      |
| Remote Protocol | HiSLIP / VXI-11 / TCP Socket                                                      |
| Management API  | gRPC / HTTP JSON                                                                  |
| VISA            | IVI Foundation / NI-VISA                                                          |
| Testing         | xUnit / NSubstitute / Shouldly                                                    |
| Test Helpers    | Microsoft.Extensions.Logging.Abstractions / System.IO.Abstractions.TestingHelpers |

---

# 13. Testing Strategy

## 13.1 Test Stack

単体テストは以下を基本とする。

| Purpose                 | Package                                   |
| ----------------------- | ----------------------------------------- |
| Test Framework          | xUnit                                     |
| Mock / Substitute       | NSubstitute                               |
| Assertion               | Shouldly                                  |
| Logging Abstraction     | Microsoft.Extensions.Logging.Abstractions |
| File System Test Double | System.IO.Abstractions.TestingHelpers     |

---

## 13.2 Test Targets

Phase 1 では以下を重点的にテストする。

* command parsing
* config load / save / validation
* session state load / save
* alias / resource resolution
* backend abstraction
* connection lifecycle
* timeout / disconnect / reconnect behavior
* JSON output contract
* error handling

VISA の実機に依存する部分のテストでは、`FakeBackend` を優先して使用する。実機を使用するテストは、結合テストとして分離する。

---

## 13.3 Connection Lifecycle Testing

接続・切断・タイムアウトは `FakeBackend` / `FakeSession` で障害注入できるようにする。

テスト対象例：

* open success / open failure
* query timeout
* read timeout
* disconnected during query
* reconnect after failure
* dispose / close called exactly once
* `visa status` の online / offline 判定

実機を使うテストは `integration` category とし、通常の unit test から分離する。

---

# 14. MVP Scope

## MVP に含める

Phase 1:

* visa scan
* visa list
* visa add/remove
* visa use/current
* visa query/write/read
* visa status
* doctor
* driver list — ローカルの IVI Configuration Store からインストール済みの IVI ドライバを列挙する。計測器と通信できるにもかかわらず、ドライバ DLL が見つからない場合やバージョンが一致しない場合のデバッグに欠かせない。
* logical list — 同じストアから IVI 論理名を列挙する。`visa add` する前に、
  どの alias がどの driver session に紐付いているか確認するのに使う。
* config.toml
* --json

Phase 2:

* server start/stop/status
* server route add/remove/list
* HiSLIP-compatible server
* remote instrument gateway

Phase 3 (オペレータ向け自動化):

* visa script — SCPI コマンド列をファイルから読み込み、アクティブなデバイスに対して write / query / sleep / assert / values を行ごとに実行する。
* visa monitor — クエリを一定間隔で繰り返し、タイムスタンプ付きの応答を標準出力
  （および任意で構造化ログ）に流す。中断まで継続。
* mock scenario record — 実行中の query/write トラフィックを、後で再生するために
  シナリオファイルに追記する。
* mock scenario import — NDJSON キャプチャ（IVICLI_CAPTURE の出力）を
  保存された MockScenario に変換し、`mock scenario activate` で機器に
  指定できるようにする。
* mock received — デバイスが受信した SCPI 書き込みを IVICLI_CAPTURE トラフィック
  ログから読み返す。テスト側の VISA スタックを通じてモックを操作する場合に、
  実際にどの書き込みが届いたかを別経路で確認できる。
* server log — ゲートウェイのサーバー別構造化ログを tail（任意で follow / レベル
  フィルタ）。オペレータ向け観測性。

---

## MVP に含めない

* GUI
* Web UI
* Authentication
* TLS
* Streaming waveform
* Full VXI-11 compatibility
* VISA packet replay
* AI integration

---

# 15. 将来拡張

## Planned

* Web UI
* AI エージェントとの連携

---

# 16. UX Philosophy

`IVI-CLI` は SCPI シェルではなく、計測器インフラの運用を目的とした CLI を目指す。
