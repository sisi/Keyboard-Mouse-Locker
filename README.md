# Keyboard Mouse Locker

外出時にキーボードとマウスをロックし、ロック中に誰かが操作したら Slack / Discord に通知する、Windows 用のポータブルツールです。BlueLife KeyFreeze のような「画面はそのまま、入力だけブロックする」使い方に、Slack / Discord 通知を足したものです。

- Windows 10 / 11 64bit、.NET 8、インストール不要（exe 1本、自己完結型）
- 起動時はロックしない。ロック開始はトレイメニューとホットキーだけ
- トレイアイコンはロック中も消えない。赤い錠前＝ロック中、緑の錠前＝解除中
- ロック／解除時に音が鳴る（ロックと解除で音程が違う）。サイン波のやわらかい効果音で、音量は既定40%（設定で変更可）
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
- ロック中の操作：初回はすぐ通知、その後は設定した間隔（既定 5分）ごとに集計して通知。5分間に何もなければ通知しません
  - 例：「⚠️ ロック中に操作を検知しました … キーボード 3回 / クリック 1回 / ホイール 0回 / マウス移動 2回」
  - 例：「📊 ロック中の操作まとめ（5分間） …」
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
  "ShutdownTestMode": false
}
```

| 項目 | 意味 | 既定値 |
| --- | --- | --- |
| SlackWebhookUrl | Slack Incoming Webhook の URL。空なら通知なし | （空） |
| EnableSlackNotifications | Slack通知を送る。OFF のときは URL が入っていても送らない | true |
| DiscordWebhookUrl | Discord Webhook の URL。空なら通知なし | （空） |
| EnableDiscordNotifications | Discord通知を送る。OFF のときは URL が入っていても送らない | false |
| ShutdownOnWifiDisconnect | ロック中に Wi-Fi が切れたらシャットダウンする | false |
| ShutdownOnPowerDisconnect | ロック中に充電器が外れたらシャットダウンする（ノートPC向け） | false |
| ShutdownDelaySeconds | 切断してからシャットダウンまでの猶予（秒・0〜120） | 10 |
| ShutdownTestMode | 切断シャットダウンの動作確認モード。ON のときは実際にはシャットダウンせず、通知がONなら通知だけ送る | false |
| LockKeyboard | キーボードキーをロックする | true |
| LockMouseButtons | マウスキー（クリック・ホイール）をロックする | true |
| AllowMouseMovement | マウスの動きを許可する（true でも移動は検知・カウントする） | false |
| HideMousePointer | ロック中にマウスポインタを非表示にする | false |
| Hotkey | ロック／解除のホットキー（例: `Ctrl+Alt+X`、`Ctrl+Alt+L`） | Ctrl+Alt+X |
| PlaySound | ロック／解除時に音を鳴らす | true |
| SoundVolumePercent | 音の大きさ（%・0〜100） | 40 |
| AggregateMinutes | まとめ通知の間隔（分、1〜60） | 5 |
| HideTrayIconWhenLocked | ロック中にトレイアイコンを非表示にする（解除はホットキーのみ） | false |
| EnableLogging | ログ（log.txt）を残す。OFF のときはファイルを作らない | true |
| ShowToastNotifications | Windowsトースト通知（ロック／解除のバルーン）を出す | true |

`SlackWebhookUrl` は秘密情報です。コードには直書きせず、このファイルだけに入れてください。`config.example.json` は見本です。

## Slack Webhook URL の作り方

1. https://api.slack.com/apps を開き、「Create New App」→「From scratch」でアプリを作ります（名前とワークスペースを選びます）。
2. 左のメニューで「Incoming Webhooks」を開き、ON にします。
3. 「Add New Webhook to Workspace」で通知を送りたいチャンネルを選び、「許可する」を押します。
4. 表示された `https://hooks.slack.com/...` の URL をコピーし、設定画面の「Slack Incoming Webhook URL」に貼って保存します。
5. 設定画面の「Slackテスト送信」を押して、Slack にテスト通知が届くことを確認します。

通知の時刻は「2026-12-04 13時58分」のように、日付はそのまま、時刻だけ HH時mm分 で送ります。PC名は載せていません。

## Discord Webhook URL の作り方

1. Discord で通知を送りたいサーバーのチャンネルを開き、チャンネル名の横の「チャンネルを編集」→「連携サービス」→「ウェブフック」→「新しいウェブフック」を押します。
2. 表示された `https://discord.com/api/webhooks/...` の URL をコピーし、設定画面の「Discord Webhook URL」に貼って保存します。
3. 設定画面の「Discord通知を送る」にチェックを入れて保存し、「Discordテスト送信」を押して、Discord にテスト通知が届くことを確認します。

## 通知の ON/OFF と、ロック通知に解除キーを載せないこと

- Slack通知・Discord通知は、それぞれ設定画面で ON/OFF できます（`EnableSlackNotifications` / `EnableDiscordNotifications`）。OFF のときは URL が入っていても送りません。テスト送信ボタンは、ON/OFF に関係なくその場で1通だけ送ります。
- ロックの通知（Slack / Discord / トースト）には解除のホットキーを載せていません。Slack や Discord を見る人に解除キーが漏れないようにするためです。ホットキーは設定画面と `config.json` で確認してください。

## ロック中の切断でシャットダウンする

設定画面の「ロック中の切断でシャットダウン」は、既定では OFF です。ON にすると、ロック中に次のどちらかが起きたときに PC をシャットダウンします。

- Wi-Fi が切れた（`ShutdownOnWifiDisconnect`）
- 充電器（AC電源）が外れた（`ShutdownOnPowerDisconnect`、ノートPC向け。デスクトップ PC は常に AC電源ありと判定されるため、この機能は働きません）

仕組みと注意点です。

- ロックした時点で Wi-Fi / 充電器がつながっていた場合だけ監視します。ロック前から切れていた場合は、すぐにはシャットダウンしません。
- 切断を検知してもすぐには切らず、`ShutdownDelaySeconds`（既定10秒）の間ずっと切れたままだった場合だけシャットダウンします。一時的に途切れただけでは切れません。
- シャットダウン前に Slack / Discord へ通知を送ります。ただし Wi-Fi 切断の場合は、ネットワーク自体が切れているため通知が届かないことがあります。充電器が外れただけなら、Wi-Fi は生きているので通知は届きます。
- シャットダウンは `shutdown.exe /s /t 5` で、5秒後に実行されます。

### 動作確認モード（シャットダウンしないで試す）

設定画面の「動作確認モード（シャットダウンせず通知だけ送る）」（`ShutdownTestMode`）を ON にすると、切断を検知しても実際にはシャットダウンせず、通知が ON なら通知だけ送ります。通知が OFF のときはログ（`log.txt`）に残るだけです。

試し方は、動作確認モードを ON にして Wi-Fi のシャットダウンを ON にし、ロックしてから Wi-Fi を切ります。猶予（既定10秒）が過ぎると、通知に「動作確認モードのためシャットダウンしません」と届きます。切れたままでは1回だけ送り、つなぎ直すとまた1回だけ送れるようになります。本番で使うときは動作確認モードを OFF にしてください。

なお、通知には PC名を載せていません。ロック・解除・検知・シャットダウンの通知はすべて、時刻と内容だけです。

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
- 「ロック中はトレイアイコンを非表示」を ON にすると、ロック中はトレイから解除できません。解除はホットキー（既定 `Ctrl+Alt+X`）だけになります。初めて使うときは OFF のまま試してください。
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
