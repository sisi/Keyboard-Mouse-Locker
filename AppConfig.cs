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
    // ロック中に Wi-Fi が切れたらシャットダウンする（既定OFF）。
    public bool ShutdownOnWifiDisconnect { get; set; } = false;
    // ロック中に充電器(AC電源)が外れたらシャットダウンする（既定OFF、ノートPC向け）。
    public bool ShutdownOnPowerDisconnect { get; set; } = false;
    // 切断を検知してからシャットダウンまでの猶予(秒)。この間ずっと
    // 切れたままだった場合だけシャットダウンする。一時的な途切れ対策。
    public int ShutdownDelaySeconds { get; set; } = 10;
    // true のとき切断シャットダウンの動作確認モード。実際には
    // シャットダウンせず、通知がONなら通知だけ送る。OFFのときは
    // ログに残るだけ。つなぎ直すとまた1回だけ通知する。
    public bool ShutdownTestMode { get; set; } = false;
    public bool LockKeyboard { get; set; } = true;
    public bool LockMouseButtons { get; set; } = true;
    public bool AllowMouseMovement { get; set; } = false;
    public bool HideMousePointer { get; set; } = false;
    public string Hotkey { get; set; } = "Ctrl+Alt+X";
    public bool PlaySound { get; set; } = true;
    // 音の大きさ(%)。Console.Beep には音量指定がないため、
    // SoundEffects がサイン波 WAV をこの振幅で鳴らす。既定 40。
    public int SoundVolumePercent { get; set; } = 40;
    public int AggregateMinutes { get; set; } = 5;
    // true のときロック中はトレイアイコンを非表示にする（解除はホットキーのみ）。
    public bool HideTrayIconWhenLocked { get; set; } = false;
    // false のとき lock-notify.log を作らない・書かない。
    public bool EnableLogging { get; set; } = true;
    // false のときロック/解除の Windows トースト(バルーン)通知を出さない。
    public bool ShowToastNotifications { get; set; } = true;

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
