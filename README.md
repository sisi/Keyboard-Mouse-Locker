# Keyboard Mouse Locker

外出時にキーボードとマウスをロックし、ロック中に誰かが操作したら Slack / Discord に通知する、Windows 用のポータブルツールです。BlueLife KeyFreeze のような「画面はそのまま、入力だけブロックする」使い方に、Slack / Discord 通知を足したものです。

- Windows 10 / 11 64bit、.NET 8、インストール不要（exe 1本、自己完結型）
- 起動時はロックしない。ロック開始はトレイメニューとホットキーだけ
- トレイアイコンはロック中も消えない。赤い錠前＝ロック中、緑の錠前＝解除中
- ロック／解除時に音が鳴る（ロックと解除で音程が違う）。サイン波のやわらかい効果音で、音量は既定20%（設定で変更可）
- 通知は Slack Incoming Webhook と Discord Webhook。Bot トークンや OAuth は不要

## 使い方

1. `KeyboardMouseLocker.exe` と `config.json` を同じフォルダに置きます（zip を解凍するだけです）。
2. `KeyboardMouseLocker.exe` をダブルクリックで起動します。タスクトレイに緑の錠前アイコンが出ます。起動直後はロックされません。
3. 初回はトレイアイコンを右クリック →「設定...」を開き、Slack の Webhook URL を入れて「保存」します。URL が空のままでもロックは使えますが、Slack 通知は送られません。
4. 外出するとき、トレイメニューで「両方ロック」を選ぶか、`Ctrl+Alt+X` を押します。ロック音が鳴り、アイコンが赤い錠前に変わります。
5. 戻ったら `Ctrl+Alt+X` を押して解除します。解除音が鳴り、アイコンが緑に戻ります。

トレイメニューは次の通りです。

- ロックする／ロックを解除する
- キーボードだけロック
- マウスだけロック
- 両方ロック
- 設定...
- 終了

トレイアイコンのダブルクリックでもロック／解除を切り替えられます。

## Slack 通知の内容

- ロック開始：「🔒 キーボード・マウスをロックしました」（時刻 JST・PC名・ロック対象・解除キー）
- ロック中の操作：初回はすぐ通知、その後は設定した間隔（既定 1分）ごとに集計して通知。1分間に何もなければ通知しません
  - 例：「⚠️ ロック中に操作を検知しました … キーボード 3回 / クリック 1回 / ホイール 0回 / マウス移動 2回」
  - 例：「📊 ロック中の操作まとめ（1分間） …」
- ロック解除：「🔓 ロックを解除しました」（ロック中の検知回数の合計つき）

検知するのはロック対象が ON のものだけです。たとえば「キーボードだけロック」ならマウスの操作は検知しません。マウス移動は「マウスの動きを許可」が ON でも検知・カウントします（ブロックするかどうかと、検知するかどうかは別です）。なお、マウス移動は 1回の移動で数千イベント来るため、100ms ごとに 1回として数えています。

送信に失敗してもアプリは落ちません。結果は `log.txt` に残ります。

## config.json の書き方

exe と同じフォルダの `config.json` を編集するか、設定画面から変更します。初回起動時に `config.json` が無ければ既定値で自動作成されます。

```json
{
  "SlackWebhookUrl": "https://hooks.slack.com/triggers/XXXX/XXXX/XXXX",
  "EnableSlackNotifications": true,
  "DiscordWebhookUrl": "https://discord.com/api/webhooks/XXXX/XXXX",
  "EnableDiscordNotifications": false,
  "LockKeyboard": true,
  "LockMouseButtons": true,
  "AllowMouseMovement": false,
  "HideMousePointer": false,
  "Hotkey": "Ctrl+Alt+X",
  "PlaySound": true,
  "SoundVolumePercent": 40,
  "AggregateMinutes": 5,
  "HideTrayIconWhenLocked": false,
  "EnableLogging": true,
  "ShowToastNotifications": true,
  "ShutdownOnWifiDisconnect": false,
  "ShutdownOnPowerDisconnect": false,
  "ShutdownDelaySeconds": 10,
  "ShutdownTestMode": false,
  "DetectUsbDevices": false,
  "ShutdownOnUsbDeviceChange": false,
  "DetectDisplayChange": false,
  "ShutdownOnDisplayChange": false
}
```

| 項目 | 意味 | 既定値 |
| --- | --- | --- |
| SlackWebhookUrl | Slack Incoming Webhook の URL。空なら通知なし | （空） |
| EnableSlackNotifications | Slack通知を送る。OFF のときは URL が入っていても送らない | true |
| DiscordWebhookUrl | Discord Webhook の URL。空なら通知なし | （空） |
| EnableDiscordNotifications | Discord通知を送る。OFF のときは URL が入っていても送らない | false |
| ShutdownOnWifiDisconnect | ロック中に Wi-Fi が切れたらシャットダウンする | true |
| ShutdownOnPowerDisconnect | ロック中に充電器が外れたらシャットダウンする（ノートPC向け） | true |
| ShutdownDelaySeconds | 切断してからシャットダウンまでの猶予（秒・0〜120。0 なら検知してすぐ） | 0 |
| ShutdownTestMode | 切断シャットダウンの動作確認モード。ON のときは実際にはシャットダウンせず、通知がONなら通知だけ送る | false |
| DetectUsbDevices | ロック中に USB 機器の抜き差しを検知する | true |
| ShutdownOnUsbDeviceChange | USB 機器の抜き差しを検知したらシャットダウンする（OFF なら検知して通知するだけ） | false |
| DetectDisplayChange | ロック中に外部モニターの抜き差しを検知する | true |
| ShutdownOnDisplayChange | 外部モニターの抜き差しを検知したらシャットダウンする（OFF なら検知して通知するだけ） | false |
| DisableTouchpadWhenLocked | ロック中にタッチパッドのデバイス自体を無効化する（管理者権限が必要） | false |
| LockKeyboard | キーボードキーをロックする | true |
| LockMouseButtons | マウスキー（クリック・ホイール）をロックする | true |
| AllowMouseMovement | マウスの動きを許可する（true でも移動は検知・カウントする） | false |
| HideMousePointer | ロック中にマウスポインタを非表示にする | true |
| Hotkey | ロック／解除のホットキー（例: `Ctrl+Alt+X`、`Ctrl+Alt+L`） | Ctrl+Alt+X |
| PlaySound | ロック／解除時に音を鳴らす | true |
| SoundVolumePercent | 音の大きさ（%・0〜100） | 20 |
| AggregateMinutes | まとめ通知の間隔（分、1〜60） | 1 |
| HideTrayIconWhenLocked | ロック中にトレイアイコンを非表示にする（解除はホットキーのみ） | true |
| EnableLogging | ログ（log.txt）を残す。OFF のときはファイルを作らない | true |
| ShowToastNotifications | Windowsトースト通知（ロック／解除のバルーン）を出す | false |
| EnableAutoLock | 無操作が続いたら自動でロックする | true |
| AutoLockIdleMinutes | 自動ロックするまでの無操作時間（分・1〜1440） | 60 |
| AutoLockSoundVolumePercent | 自動ロックしたときの音の大きさ（%・0〜100。0 で無音） | 20 |
| EnableLockCommand | ロック／解除時にコマンドを実行する（コマンドが空欄なら何もしない） | true |
| LockCommand | ロック時に実行するコマンド（cmd.exe /c で実行。空欄なら実行しない） | （空欄） |
| UnlockCommand | 解除時に実行するコマンド（cmd.exe /c で実行。空欄なら実行しない） | （空欄） |

`SlackWebhookUrl` は秘密情報です。コードには直書きせず、このファイルだけに入れてください。`config.example.json` は見本です。

## Slack Webhook URL の作り方

1. https://api.slack.com/apps を開き、「Create New App」→「From scratch」でアプリを作ります（名前とワークスペースを選びます）。
2. 左のメニューで「Incoming Webhooks」を開き、ON にします。
3. 「Add New Webhook to Workspace」で通知を送りたいチャンネルを選び、「許可する」を押します。
4. 表示された `https://hooks.slack.com/...` の URL をコピーし、設定画面の「Slack Incoming Webhook URL」に貼って保存します。
5. 設定画面の「Slackテスト送信」を押して、Slack にテスト通知が届くことを確認します。

通知の時刻は「13時58分」のように、時と分だけ送ります。年月日や「時刻:」の文字は付けません。PC名は載せていません。

## Discord Webhook URL の作り方

1. Discord で通知を送りたいサーバーのチャンネルを開き、チャンネル名の横の「チャンネルを編集」→「連携サービス」→「ウェブフック」→「新しいウェブフック」を押します。
2. 表示された `https://discord.com/api/webhooks/...` の URL をコピーし、設定画面の「Discord Webhook URL」に貼って保存します。
3. 設定画面の「Discord通知を送る」にチェックを入れて保存し、「Discordテスト送信」を押して、Discord にテスト通知が届くことを確認します。

## 通知の ON/OFF と、ロック通知に解除キーを載せないこと

- Slack通知・Discord通知は、それぞれ設定画面で ON/OFF できます（`EnableSlackNotifications` / `EnableDiscordNotifications`）。OFF のときは URL が入っていても送りません。テスト送信ボタンは、ON/OFF に関係なくその場で1通だけ送ります。
- ロックの通知（Slack / Discord / トースト）には解除のホットキーを載せていません。Slack や Discord を見る人に解除キーが漏れないようにするためです。ホットキーは設定画面と `config.json` で確認してください。

## ロック中の切断でシャットダウンする

設定画面の「ロック中の切断でシャットダウン」は、既定では ON です。ON にすると、ロック中に次のどちらかが起きたときに PC をシャットダウンします。

- Wi-Fi が切れた（`ShutdownOnWifiDisconnect`）
- 充電器（AC電源）が外れた（`ShutdownOnPowerDisconnect`、ノートPC向け。デスクトップ PC は常に AC電源ありと判定されるため、この機能は働きません）

仕組みと注意点です。

- ロックした時点で Wi-Fi / 充電器がつながっていた場合だけ監視します。ロック前から切れていた場合は、すぐにはシャットダウンしません。
- 切断を検知したらすぐシャットダウンします（`ShutdownDelaySeconds` は既定0秒。秒数を大きくすると、その間ずっと切れたままだった場合だけシャットダウンするので、一時的な途切れを無視できます）。
- シャットダウン前に Slack / Discord へ通知を送ります。ただし Wi-Fi 切断の場合は、ネットワーク自体が切れているため通知が届かないことがあります。充電器が外れただけなら、Wi-Fi は生きているので通知は届きます。
- シャットダウンは `shutdown.exe /s /t 5` で、5秒後に実行されます。

### 動作確認モード（シャットダウンしないで試す）

設定画面の「動作確認モード（シャットダウンせず通知だけ送る）」（`ShutdownTestMode`）を ON にすると、切断を検知しても実際にはシャットダウンせず、通知が ON なら通知だけ送ります。通知が OFF のときはログ（`log.txt`）に残るだけです。

試し方は、動作確認モードを ON にして Wi-Fi のシャットダウンを ON にし、ロックしてから Wi-Fi を切ります。検知すると、通知に「動作確認モードのためシャットダウンしません」と届きます（猶予は既定0秒です）。切れたままでは1回だけ送り、つなぎ直すとまた1回だけ送れるようになります。本番で使うときは動作確認モードを OFF にしてください。

なお、通知には PC名を載せていません。ロック・解除・検知・シャットダウンの通知はすべて、時刻と内容だけです。

## 盗難検知（USB・外部モニター）

設定画面の「盗難検知（ロック中）」から、ロック中の USB 機器の抜き差しと、外部モニターの取り外しを検知できます。どちらも既定では ON です（検知して通知するだけ。シャットダウンは既定OFFのままです）。

- **USB機器の抜き差し**（`DetectUsbDevices`）：USBメモリが挿された、知らないキーボード・マウスが挿された、自分のマウスが抜かれた、などを検知します。通知には種類も出ます（例: 「USBストレージが接続されました」「USBキーボード/マウス(HID)が取り外されました」）。複合デバイス（1台で複数の機能を持つ機器）は1回にまとめて通知します。
- **外部モニターの抜き差し**（`DetectDisplayChange`）：モニターの機器としての抜き差しを検知します（HDMI・DisplayPort）。画面数だけを見ていると、ノートPCのふたを閉じて外部モニターだけを使っている場合（HDMIを抜くと内蔵画面に切り替わり、画面数は1のまま）など、抜き差しが分からないため、機器レベルの通知も見ています。画面数が減った場合の検知も残してあります。モニターを増やした場合は基準を更新するので、あとで外したときに検知できます。

それぞれに「検知して通知するだけ」と「検知して通知してシャットダウンする」の2段階があります。

| 検知 | シャットダウン | 動き |
| --- | --- | --- |
| OFF | OFF | 何もしない |
| ON | OFF | 検知して通知するだけ |
| ON | ON | 検知して通知してシャットダウンする |

シャットダウンを ON にした場合は、「動作確認モード」を ON にしておくと、実際にはシャットダウンせず通知だけ送るので、安全に試せます。動作確認モードは切断シャットダウンと共通の設定です。

## タッチパッドのホイールがロック中に効いてしまう場合

原因は2つ考えられます。

1. **ロックの種類**：トレイの「キーボードだけロック」や、ホットキーで前回キーボードだけロックしていた場合、マウスはそもそもロックされません。ホイールを止めたいときは「両方ロック」でロックし、設定で「マウスキーをロック」が ON になっていることを確認してください。
2. **精密タッチパッドのスクロール**：ノートPCの2本指スクロールは、Edge や Chrome などが Direct Manipulation という仕組みで処理するため、低レベルフック（WH_MOUSE_LL）に届かず、フックだけでは止められないことがあります。普通のマウスホイールはフックで止まりますが、タッチパッドのスクロールだけがブラウザで効いてしまう、というのがこの場合です。

2の対策として、設定画面の「ロック中にタッチパッドを無効化する」（`DisableTouchpadWhenLocked`、既定OFF）を用意しています。ロックするとタッチパッドのデバイス自体を無効化するので、どの経路のスクロールも止まります。解除・終了時に必ず有効化し直します。

注意点です。

- **管理者権限が必要です**。exe を右クリック →「管理者として実行」で起動してください。管理者でない場合はログに残して何もしません（フックによるブロックはそのまま働きます）。
- 万が一アプリが落ちてタッチパッドが無効化されたままになった場合に備え、無効化したデバイスの一覧を `touchpad-disabled.json` に残し、次回起動時に有効化し直します。手動で戻すときは、デバイスマネージャーでタッチパッドを右クリック →「デバイスを有効にする」か、PC を再起動してください。

## 自動ロック（無操作でロック）

キーボード・マウスの操作がない状態が、設定した分数（`AutoLockIdleMinutes`、既定60分）続くと、自動でロックします（`EnableAutoLock`、既定ON）。ロックし忘れて席を離れたときの保険です。

- 無操作時間は、Windows 全体の最終入力時刻（`GetLastInputInfo`）で見ます。既存の1秒タイマーから「最後の入力はいつか」を1回聞くだけなので、動作が重くなることはありません。自動ロックが OFF のときや、すでにロック中のときは問い合わせ自体をしません。
- 設定画面を開いている間は自動ロックしません。
- 自動ロックは「両方ロック」になります（ロック対象の設定 `LockKeyboard` / `LockMouseButtons` / `AllowMouseMovement` はそのまま効きます）。
- 通知とログには「無操作が◯分続いたため、自動でロックしました」と出るので、手動ロックと区別できます。
- 自動ロックしたときの音量は、手動ロック／解除の音量（`SoundVolumePercent`）とは別に設定できます（`AutoLockSoundVolumePercent`、既定20%。0 にすると自動ロック時だけ無音）。ただし「音を鳴らす」（`PlaySound`）が OFF のときは、自動ロック時も鳴りません。

## ロック／解除時にコマンドを実行する

ロックしたとき・解除したときに、任意のコマンドを実行できます（`EnableLockCommand`、既定ON。コマンドが空欄なら何も実行しません）。手動ロック・ホットキー・自動ロックのどれでも実行されます。

例えば、ロック時にモニターの輝度とコントラストを0にして画面を真っ暗にし、解除時に戻す場合（[Monitorian](https://github.com/emoacht/Monitorian) 使用）:

- ロック時: `"%LOCALAPPDATA%\Microsoft\WindowsApps\Monitorian.exe" /set all 0 /set contrast 0`
- 解除時: `"%LOCALAPPDATA%\Microsoft\WindowsApps\Monitorian.exe" /set all 50 /set contrast 50`（戻したい値に合わせて変えてください）

仕組みと注意点です。

- コマンドは `cmd.exe /c` で実行するので、環境変数（`%LOCALAPPDATA%` など）や引用符付きのパス、引数をそのまま書けます。コマンドプロンプトのウィンドウは出しません。
- ロック処理を止めないよう、コマンドの終了は待ちません。結果（終了コード）は `log.txt` に残ります。30秒たっても終わらないコマンドは、そのまま放っておきます（強制終了はしません）。
- 設定画面の「ロック時をテスト」「解除時をテスト」で、保存前にその場で実行して確かめられます。実際にコマンドが走るので、輝度を0にするコマンドならテストでも画面が暗くなります。
- コマンドは `config.json` に平文で残り、そのまま実行されます。信頼できるコマンドだけを書いてください。

## 設定画面について

設定画面はカード＋トグル式のモダンな画面です。画像の「Keyboard Mouse Locker」のような見た目で、項目をタップ（クリック）して切り替えます。

## ログ

exe と同じフォルダの `log.txt` に、ロック／解除、検知回数、Slack / Discord 送信の成功／失敗が残ります。設定画面の「ログを残す」を OFF にすると、ログファイルは作られません（既にあるファイルは自動では消えないので、要らなければ手で消してください）。

## 制限事項（必ず読んでください）

- 誤操作防止が目的で、セキュリティ対策ではありません。Windows のロック画面（Win+L）の代わりにはなりません。
- `Ctrl+Alt+Del` は Windows の仕様でブロックできません。押すと Windows のセキュリティ画面が開きます。
- 電源ボタンや、PC の電源を切る操作も防げません。
- 管理者権限で動いているアプリや、一部のゲームなど、フックを迂回する入力はブロックできない場合があります。
- ホットキーはキーボードの入力をフック内で検知しています。キーボードがまったく繋がっていない状態では解除できません。解除キーは忘れないようにしてください。
- 「ロック中はトレイアイコンを非表示」は既定では ON になっています。ロック中はトレイから解除できず、解除はホットキー（既定 `Ctrl+Alt+X`）だけになります。
- マウスポインタの非表示は、終了時・解除時に元に戻します。万が一ポインタが見えなくなったままの場合は、アプリを再起動して解除するか、PC を再起動してください。

## ソースコードと GitHub でのビルド

この zip にはソースコード一式（`*.cs`、`KeyboardMouseLocker.csproj`、`build.sh`、`.github/workflows/build-windows.yml`、`.gitignore`）も入っています。zip を解凍したフォルダをそのまま GitHub のリポジトリに push すれば使えます。

GitHub Actions のワークフロー（`.github/workflows/build-windows.yml`）は、push / Pull Request / 手動実行のときに Windows 上でビルドします。

- `windows-latest` + .NET 8 SDK で `dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true`
- できた `KeyboardMouseLocker.exe` + `config.example.json` + `README.md` を Artifact（`KeyboardMouseLocker-windows`）としてアップロードします

Actions の実行結果の「Artifacts」から zip をダウンロードできます。

## ビルド方法（開発者向け・ローカル）

.NET 8 SDK が必要です。ソースのフォルダで次を実行します。

```
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

`publish/KeyboardMouseLocker.exe` ができます（`build.sh` も同じことをします）。

## 変更履歴

- v1.2.10 (2026-12-18): アプリのアイコンを設定した（青い角丸四角に白い南京錠。`app.ico`、生成スクリプトは `make-icon.py`）。exe 自体のアイコン（エクスプローラー、タスクバー、Alt+Tab）に加え、設定画面のウィンドウにも同じアイコンが付くので、開いたときに見分けやすくなった。トレイのロック中（赤）／解除中（緑）アイコンは従来どおり。
- v1.2.9 (2026-12-15): Ctrl+X だけでホットキーが反応してしまう場合がある問題を修正。原因は、Ctrl+Alt+Del や UAC の画面、スリープ復帰などで Alt キーを離した信号を取りこぼすと、内部で追っている「Alt が押されたまま」の状態が固まってしまうため。解除中などキーを握りつぶしていない間は OS のキー状態を正とし、セッション変化（ワークステーションのロック/解除）とスリープ復帰のタイミングでも追っている状態をリセットするようにした。ロック中の解除判定は従来どおり内部で追った状態を使う。
- v1.2.8 (2026-12-15): ロック／解除時に任意のコマンドを実行できるようにした（`EnableLockCommand` 既定ON、`LockCommand` / `UnlockCommand` は空欄なら実行しない）。手動ロック・ホットキー・自動ロックのすべてのロックで実行される。コマンドは `cmd.exe /c` で実行するので環境変数や引用符付きパスをそのまま書け、ウィンドウは出さない。終了は待たず、結果（終了コード）は log.txt に残る。設定画面に「ロック／解除時のコマンド」カードとテスト実行ボタンを追加。想定例は Monitorian でロック時に輝度・コントラストを0にし、解除時に戻す使い方。
- v1.2.7 (2026-12-14): 自動ロックしたときの音量を、手動ロック／解除の音量とは別に設定できるようにした（`AutoLockSoundVolumePercent`、既定20%。0 で自動ロック時だけ無音）。設定画面の「自動ロック」カードに「自動ロック時の音量（%・既定20）」を追加。「音を鳴らす」（`PlaySound`）が OFF のときは自動ロック時も鳴らない。
- v1.2.6 (2026-12-14): ホットキーがたまに1回で反応しない問題を修正し、無操作で自動ロックする機能を追加。ホットキーの原因は、修飾キーが揃う前に本体キー（X）を押してしまうと「押下中」と記録され、その後修飾キーを揃えても長押しの繰り返しが全部無視されていたため。実際にホットキーが成立したときだけ「押下中」にし、修飾キーを離したときに記録をリセットするようにしたので、押し順が少しずれても全部そろった時点で反応する。自動ロックは `EnableAutoLock`（既定ON）と `AutoLockIdleMinutes`（既定60分）で、Windows の最終入力時刻を1秒ごとに1回聞くだけなので負荷はほぼない。設定画面を開いている間は発動せず、自動ロックは両方ロックになる。
- v1.2.5 (2026-12-05): 起動後に他のディスプレイを繋ぐと設定画面が縮小されて見づらくなる問題を修正。原因は、DPI対応が SystemAware（起動時の画面のDPIに固定）で、DPIの違う画面ではWindowsがビットマップを縮小表示していたため。アプリを PerMonitorV2 対応にし、設定画面は AutoScaleMode.Dpi＋基準96 DPIを明示したので、画面ごとにネイティブな大きさでくっきり表示され、別の画面へ移しても自動で伸縮する。角丸の半径もDPIに合わせるようにした。
- v1.2.4 (2026-12-05): ポインタ非表示がやはり効かない問題を修正。ログでは ShowCursor カウンタが -1 になっていたが消えなかった。原因は、ShowCursor は自プロセスのウィンドウ上でしか効かず、他のアプリの上ではポインタが表示されたままになるため。修正：システムカーソル自体を透明なカーソルに置き換える方法（`SetSystemCursor`、全13種類）に変えた。解除・終了時はレジストリの設定からシステムカーソルを読み直して元に戻す（`SystemParametersInfo(SPI_SETCURSORS)`）。起動時も読み直すので、前回ロック中に落ちて透明なままだった場合も戻る。
- v1.2.3 (2026-12-05): ポインタ非表示が効かない場合がある問題を修正。`ShowCursor(false)` は内部カウンタ方式で、他のアプリがカウンタを上げていると1回呼んだだけでは 1→0 で表示されたままになるため、戻り値が 0 未満になるまで繰り返し呼ぶようにした。解除時は 0 以上になるまで繰り返し呼んで表示に戻す。起動時にポインタが隠れたままだった場合（前回ロック中に落ちた場合）は、表示に戻すようにした。
- v1.2.2 (2026-12-05): 既定の設定を変更。切断シャットダウン（Wi-Fi・充電器）を既定ON、猶予を既定0秒（検知してすぐシャットダウン）に。USB・外部モニターの検知を既定ON（検知して通知するだけ。シャットダウンは既定OFFのまま）。ポインタ非表示とトレイアイコン非表示を既定ON、まとめ通知の間隔を既定1分、音量を既定20%、トースト通知を既定OFFに。なお、すでに `config.json` がある場合は、その中の値が優先されるので、新しい既定値を使うには `config.json` を消して作り直すか、設定画面で変えてください。
- v1.2.1 (2026-12-04): HDMI モニターの抜き差しが検知できない場合がある問題を修正。画面数だけを見る方法に加え、モニターの機器としての抜き差し（GUID_DEVINTERFACE_MONITOR）も見るようにした。ふたを閉じて外部モニターだけを使っている場合など、画面数が変わらない抜き差しも検知できる。タッチパッドのホイールがロック中に効いてしまう場合の対策として、ロック中にタッチパッドのデバイス自体を無効化する設定（`DisableTouchpadWhenLocked`、既定OFF、管理者権限が必要）を追加。解除・終了時に必ず有効化し直し、アプリが落ちた場合に備えた復旧ファイル（`touchpad-disabled.json`）も用意した。
- v1.2.0 (2026-12-04): 盗難検知を追加。ロック中の USB 機器の抜き差し（`DetectUsbDevices`）と外部モニターの取り外し（`DetectDisplayChange`）を検知する。それぞれ「検知して通知するだけ」と「検知して通知してシャットダウンする」（`ShutdownOnUsbDeviceChange` / `ShutdownOnDisplayChange`）の2段階がある。シャットダウン側は動作確認モード（通知だけ）も使える。
- v1.1.3 (2026-12-04): 通知の時刻を年月日なしの「13時58分」だけにした。「時刻:」の文字も付けない。ログ（`log.txt`）の時刻は今まで通り年月日まで残す。
- v1.1.2 (2026-12-04): ログファイルを `lock-notify.log` から `log.txt` に変更。まとめ通知の文言からサービス名を外した（設定画面の「Slackまとめ通知の間隔」→「まとめ通知の間隔」。まとめ通知は Slack と Discord の両方に送られる）。
- v1.1.1 (2026-12-04): 設定画面のボタンとトグルスイッチの四隅が黒く残る不具合を修正。角丸の描画だけでなく、コントロール自体の Region も角丸に切り取るようにした。
- v1.1.0 (2026-12-04): プロジェクト名を KeyFreezeSlack から Keyboard Mouse Locker に変更（exe は `KeyboardMouseLocker.exe` になりました。`config.json` の名前と中身は変わらないので、古い `config.json` を新しい exe の隣に置けばそのまま使えます）。通知の時刻を「HH時mm分」表記に変更（例: 2026-12-04 13時58分）。設定画面をカード＋トグル式のモダンな見た目に作り直した。
- v1.0.6 (2026-12-04): 通知（ロック・解除・検知・シャットダウン・テスト送信）から PC名の表記を外した。切断シャットダウンに動作確認モード（`ShutdownTestMode`）を追加。ON のときは実際にはシャットダウンせず、通知が ON なら通知だけ送る。切れたままでは1回だけ送り、つなぎ直すとまた送れる。
- v1.0.5 (2026-12-04): 既定のホットキーを Ctrl+Alt+F から Ctrl+Alt+X に変更（すでに `config.json` がある場合は、その中のホットキーが優先されるので、設定画面で変えるか `config.json` を消して作り直してください）。ロック中に Wi-Fi や充電器が切れたらシャットダウンする機能を追加（既定OFF、`ShutdownOnWifiDisconnect` / `ShutdownOnPowerDisconnect`、猶予 `ShutdownDelaySeconds` 既定10秒。シャットダウン前に通知を送る）。ロックの通知（Slack / Discord / トースト）に解除のホットキーを載せないようにした。Slack通知・Discord通知の ON/OFF 設定を追加（`EnableSlackNotifications` / `EnableDiscordNotifications`）。Discord Webhook 通知に対応（`DiscordWebhookUrl`、設定画面にテスト送信ボタンあり）。
- v1.0.4 (2026-12-03): zip にソースコード一式と GitHub Actions ワークフロー（`.github/workflows/build-windows.yml`）を追加。ログを残すかどうか（`EnableLogging`）と Windows トースト通知の ON/OFF（`ShowToastNotifications`）を設定できるようにした。効果音を Console.Beep（矩形波・音量指定なし）からサイン波のやわらかい音に変更し、音量を既定40%にした（`SoundVolumePercent`、設定画面で 0〜100% に変更可）。
- v1.0.3 (2026-12-02): 「ホットキーでロックはできるのに解除できない」不具合を修正。原因は、ロック中に Ctrl/Alt の keydown をフックで握りつぶすと OS に Ctrl/Alt が押されたことが伝わらず、`GetAsyncKeyState` が「押されていない」と返すため、解除キー(Ctrl+Alt+F)が検知できなくなっていた。ロックは解除中に押すので Ctrl/Alt が OS に届き検知できた、という非対称なバグだった。修飾キーの状態をフック内で自分で追うようにし、`GetAsyncKeyState` は補助だけにした。長押しのオートリピートで何度も切り替わらないよう、ホットキー本体の keydown は最初の1回だけ受け付けるようにした。
- v1.0.2 (2026-12-02): v1.0.1 でも直っていなかった起動時の `EntryPointNotFoundException` を修正。原因は `GetModuleHandle` と同じで、`SetWindowsHookEx` にも実は `SetWindowsHookExW` しかなく、`LibraryImport` では W が付かなかったため。`LibraryImport` を全てやめ、`DllImport(CharSet.Unicode)` に戻した。フックの例外ログにスタックトレースも残すようにした。「ロック中はトレイアイコンを非表示」設定を追加（設定画面・config.json の `HideTrayIconWhenLocked`。ON のとき解除はホットキーのみになるので注意）。
- v1.0.1 (2026-12-02): 起動直後に `System.EntryPointNotFoundException: GetModuleHandle` で落ちる不具合を修正。原因は `LibraryImport` が `GetModuleHandle` のエクスポート名に W を付けず、kernel32 には `GetModuleHandleW` しかないため。`EntryPoint="GetModuleHandleW"` を明示し、失敗時は hMod=0 でフックを再試行するようにした。フックの例外は起動時に握りつぶしてログに残すようにした。

## 未検証の点

- Linux 上でクロスコンパイルしたため、Windows 実機での実行確認はできていません。初めて使うときは、解除キー（既定 `Ctrl+Alt+X`）が効くことを、ロックする前に必ず試してください。
- Slack への実際の送信も、この環境では確認できていません。設定画面のテスト送信で確認してください。
