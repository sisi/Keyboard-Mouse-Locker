using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KeyboardMouseLocker;

/// <summary>config.json の内容。exe と同じフォルダに置く。</summary>
public sealed class AppConfig
{
    public string SlackWebhookUrl { get; set; } = string.Empty;
    // Slack 通知の ON/OFF。OFF のときは URL が入っていても送らない。
    public bool EnableSlackNotifications { get; set; } = true;
    public string DiscordWebhookUrl { get; set; } = string.Empty;
    // Discord 通知の ON/OFF。OFF のときは URL が入っていても送らない。
    public bool EnableDiscordNotifications { get; set; } = false;
    // ロック中に Wi-Fi が切れたらシャットダウンする（既定ON）。
    public bool ShutdownOnWifiDisconnect { get; set; } = true;
    // ロック中に充電器(AC電源)が外れたらシャットダウンする（既定ON、ノートPC向け）。
    public bool ShutdownOnPowerDisconnect { get; set; } = true;
    // 切断を検知してからシャットダウンまでの猶予(秒)。この間ずっと
    // 切れたままだった場合だけシャットダウンする。一時的な途切れ対策。
    public int ShutdownDelaySeconds { get; set; } = 0;
    // true のとき切断シャットダウンの動作確認モード。実際には
    // シャットダウンせず、通知がONなら通知だけ送る。OFFのときは
    // ログに残るだけ。つなぎ直すとまた1回だけ通知する。
    public bool ShutdownTestMode { get; set; } = false;
    // ロック中に USB 機器の抜き差しを検知する（既定ON）。
    public bool DetectUsbDevices { get; set; } = true;
    // USB 機器の抜き差しを検知したらシャットダウンする（既定OFF）。
    // OFF のときは検知して通知するだけ。
    public bool ShutdownOnUsbDeviceChange { get; set; } = false;
    // ロック中に外部モニターの取り外しを検知する（既定ON）。
    public bool DetectDisplayChange { get; set; } = true;
    // 外部モニターの取り外しを検知したらシャットダウンする（既定OFF）。
    // OFF のときは検知して通知するだけ。
    public bool ShutdownOnDisplayChange { get; set; } = false;
    // ロック中にタッチパッドのデバイス自体を無効化する（既定OFF）。
    // 精密タッチパッドのスクロールは Direct Manipulation で処理され
    // フックに届かないことがあるため、その対策。管理者権限が必要。
    public bool DisableTouchpadWhenLocked { get; set; } = false;
    public bool LockKeyboard { get; set; } = true;
    public bool LockMouseButtons { get; set; } = true;
    public bool AllowMouseMovement { get; set; } = false;
    public bool HideMousePointer { get; set; } = true;
    public string Hotkey { get; set; } = "Ctrl+Alt+X";
    public bool PlaySound { get; set; } = true;
    // 音の大きさ(%)。Console.Beep には音量指定がないため、
    // SoundEffects がサイン波 WAV をこの振幅で鳴らす。既定 20。
    public int SoundVolumePercent { get; set; } = 20;
    public int AggregateMinutes { get; set; } = 1;
    // true のときロック中はトレイアイコンを非表示にする（解除はホットキーのみ）。
    public bool HideTrayIconWhenLocked { get; set; } = true;
    // false のとき log.txt を作らない・書かない。
    public bool EnableLogging { get; set; } = true;
    // false のときロック/解除の Windows トースト(バルーン)通知を出さない。
    public bool ShowToastNotifications { get; set; } = false;
    // 無操作が続いたら自動でロックする（既定ON）。
    public bool EnableAutoLock { get; set; } = true;
    // 自動ロックするまでの無操作時間（分）。既定60。
    public int AutoLockIdleMinutes { get; set; } = 60;
    // 自動ロックしたときの音の大きさ(%)。0 で無音。既定20。
    // 手動ロック／解除の音量(SoundVolumePercent)とは別に設定できる。
    public int AutoLockSoundVolumePercent { get; set; } = 20;
    // ロック／解除時にコマンドを実行する（既定ON。コマンドが空欄なら何もしない）。
    public bool EnableLockCommand { get; set; } = true;
    // ロック時に実行するコマンド。cmd.exe /c で実行するので、環境変数
    // (%LOCALAPPDATA%など)や引用符付きパス、引数をそのまま書ける。
    // 空欄なら実行しない。config.json に平文で残る。
    public string LockCommand { get; set; } = string.Empty;
    // 解除時に実行するコマンド。書き方は LockCommand と同じ。
    public string UnlockCommand { get; set; } = string.Empty;

    [JsonIgnore]
    public string ConfigPath { get; set; } = string.Empty;

    public static AppConfig Load(string path)
    {
        var config = new AppConfig { ConfigPath = path };
        try
        {
            if (!File.Exists(path))
            {
                return config;
            }

            string json = File.ReadAllText(path);
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            AppConfig? loaded = JsonSerializer.Deserialize<AppConfig>(json, options);
            if (loaded is null)
            {
                return config;
            }

            loaded.ConfigPath = path;
            if (loaded.AggregateMinutes < 1)
            {
                loaded.AggregateMinutes = 1;
            }

            if (loaded.AggregateMinutes > 60)
            {
                loaded.AggregateMinutes = 60;
            }

            if (string.IsNullOrWhiteSpace(loaded.Hotkey))
            {
                loaded.Hotkey = "Ctrl+Alt+X";
            }

            if (loaded.ShutdownDelaySeconds < 0)
            {
                loaded.ShutdownDelaySeconds = 0;
            }

            if (loaded.ShutdownDelaySeconds > 120)
            {
                loaded.ShutdownDelaySeconds = 120;
            }

            if (loaded.SoundVolumePercent < 0)
            {
                loaded.SoundVolumePercent = 0;
            }

            if (loaded.SoundVolumePercent > 100)
            {
                loaded.SoundVolumePercent = 100;
            }

            if (loaded.AutoLockIdleMinutes < 1)
            {
                loaded.AutoLockIdleMinutes = 1;
            }

            if (loaded.AutoLockIdleMinutes > 1440)
            {
                loaded.AutoLockIdleMinutes = 1440;
            }

            if (loaded.AutoLockSoundVolumePercent < 0)
            {
                loaded.AutoLockSoundVolumePercent = 0;
            }

            if (loaded.AutoLockSoundVolumePercent > 100)
            {
                loaded.AutoLockSoundVolumePercent = 100;
            }

            loaded.LockCommand ??= string.Empty;
            loaded.UnlockCommand ??= string.Empty;

            return loaded;
        }
        catch (Exception ex)
        {
            Logger.Log("設定ファイルの読み込みに失敗しました。既定値を使います: " + ex.Message);
            return config;
        }
    }

    public void Save()
    {
        if (string.IsNullOrWhiteSpace(ConfigPath))
        {
            return;
        }

        try
        {
            var options = new JsonSerializerOptions { WriteIndented = true };
            string json = JsonSerializer.Serialize(this, options);
            File.WriteAllText(ConfigPath, json);
        }
        catch (Exception ex)
        {
            Logger.Log("設定ファイルの保存に失敗しました: " + ex.Message);
        }
    }
}
