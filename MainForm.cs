using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace KeyboardMouseLocker;

public enum LockMode
{
    None,
    Keyboard,
    Mouse,
    Both,
}

/// <summary>
/// タスクトレイ常駐のメイン画面。ウィンドウ自体は表示しない。
/// トレイアイコンはロック中も非表示にせず、色と錠前の形で状態を区別する。
/// </summary>
public sealed class MainForm : Form
{
    private readonly AppConfig _config;
    private readonly InputHooks _hooks = new();
    private readonly NotifyIcon _tray = new();
    private readonly ContextMenuStrip _menu = new();
    private readonly ToolStripMenuItem _toggleItem = new();
    private readonly ToolStripMenuItem _lockKeyboardItem = new();
    private readonly ToolStripMenuItem _lockMouseItem = new();
    private readonly ToolStripMenuItem _lockBothItem = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
    private readonly Icon _iconLocked;
    private readonly Icon _iconUnlocked;
    private readonly IntPtr _hIconLocked;
    private readonly IntPtr _hIconUnlocked;

    private LockMode _mode = LockMode.None;
    private LockMode _lastMode = LockMode.Both;
    private bool _cursorHidden;
    private bool _allowClose;
    private bool _immediatePending;
    private DateTime _summaryStartUtc = DateTime.UtcNow;

    // 切断シャットダウン用。ロックした時点で Wi-Fi / AC電源が
    // つながっていた場合だけ、その後の切断を監視する。
    // ロック前から切れていた場合は、即シャットダウンしない。
    private bool _wifiConnectedAtLock;
    private bool _acConnectedAtLock;
    private DateTime? _wifiDisconnectSince;
    private DateTime? _powerDisconnectSince;
    private bool _shutdownInProgress;
    // 動作確認モードで通知済みかどうか(種類ごと)。
    // つなぎ直すとリセットされ、また1回だけ通知する。
    private bool _wifiTestNotified;
    private bool _powerTestNotified;

    public MainForm()
    {
        string baseDir = AppContext.BaseDirectory;
        string configPath = Path.Combine(baseDir, "config.json");
        Logger.SetPath(Path.Combine(baseDir, "lock-notify.log"));

        _config = AppConfig.Load(configPath);
        Logger.SetEnabled(_config.EnableLogging);
        if (!File.Exists(configPath))
        {
            _config.Save();
        }

        ApplyConfigToHooks();
        (_iconLocked, _hIconLocked) = CreateLockIcon(locked: true);
        (_iconUnlocked, _hIconUnlocked) = CreateLockIcon(locked: false);

        Text = "Keyboard Mouse Locker";
        ShowInTaskbar = false;
        WindowState = FormWindowState.Minimized;

        _toggleItem.Text = "ロックする";
        _toggleItem.Click += (_, _) => ToggleLock();
        _lockKeyboardItem.Text = "キーボードだけロック";
        _lockKeyboardItem.Click += (_, _) => Lock(LockMode.Keyboard);
        _lockMouseItem.Text = "マウスだけロック";
        _lockMouseItem.Click += (_, _) => Lock(LockMode.Mouse);
        _lockBothItem.Text = "両方ロック";
        _lockBothItem.Click += (_, _) => Lock(LockMode.Both);

        var settingsItem = new ToolStripMenuItem("設定...");
        settingsItem.Click += (_, _) => OpenSettings();
        var exitItem = new ToolStripMenuItem("終了");
        exitItem.Click += (_, _) => ExitApp();

        _menu.Items.Add(_toggleItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(_lockKeyboardItem);
        _menu.Items.Add(_lockMouseItem);
        _menu.Items.Add(_lockBothItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(settingsItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(exitItem);

        _tray.Icon = _iconUnlocked;
        _tray.Text = "Keyboard Mouse Locker - 解除中";
        _tray.Visible = true;
        _tray.ContextMenuStrip = _menu;
        _tray.DoubleClick += (_, _) => ToggleLock();

        _hooks.HotkeyPressed += () => BeginInvoke(new Action(ToggleLock));

        _timer.Tick += Timer_Tick;
        _timer.Start();

        Load += (_, _) =>
        {
            Hide();
            if (!_hooks.Install())
            {
                MessageBox.Show(
                    "キーボード／マウスのフックをインストールできませんでした。ログ (lock-notify.log) を確認してください。",
                    "Keyboard Mouse Locker", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else
            {
                Logger.Log("Keyboard Mouse Locker を起動しました。ロックはトレイメニューまたは " + _config.Hotkey + " で開始します。");
            }
        };

        FormClosing += (_, e) =>
        {
            if (!_allowClose)
            {
                e.Cancel = true;
                Hide();
            }
        };
    }

    private void ApplyConfigToHooks()
    {
        _hooks.LockKeyboard = _config.LockKeyboard;
        _hooks.LockMouseButtons = _config.LockMouseButtons;
        _hooks.BlockMouseMovement = !_config.AllowMouseMovement;
        if (Hotkey.TryParse(_config.Hotkey, out Hotkey hotkey, out _))
        {
            _hooks.Hotkey = hotkey;
        }
    }

    public void Lock(LockMode mode)
    {
        if (mode == LockMode.None)
        {
            Unlock();
            return;
        }

        _lastMode = mode;
        _mode = mode;
        _hooks.IsLocked = true;
        ApplyConfigToHooks();
        _hooks.Stats.SnapshotAndReset();
        _immediatePending = true;
        _summaryStartUtc = DateTime.UtcNow;
        // 切断監視の基準をロック時点の状態にする
        _wifiConnectedAtLock = IsWifiConnected();
        _acConnectedAtLock = IsAcConnected();
        _wifiDisconnectSince = null;
        _powerDisconnectSince = null;
        _shutdownInProgress = false;
        _wifiTestNotified = false;
        _powerTestNotified = false;

        if (_config.HideMousePointer && !_cursorHidden)
        {
            NativeMethods.ShowCursor(false);
            _cursorHidden = true;
        }

        UpdateTray();
        if (_config.HideTrayIconWhenLocked)
        {
            // ロック中はトレイからアイコンを消す。解除はホットキーのみになる。
            _tray.Visible = false;
        }
        PlaySound(locked: true);

        string target = DescribeTarget();
        Logger.Log($"ロックしました。対象: {target}");
        // 通知に解除のホットキーを載せない(Slack を見る人にも
        // 解除キーが漏れないようにする)。ホットキーは設定画面と
        // config.json で確認できる。
        ShowToast("ロックしました");
        _ = SendNotificationAsync(
            $"🔒 キーボード・マウスをロックしました\n" +
            $"時刻: {JstClock.NowText}\n" +
            $"ロック対象: {target}");
    }

    public void Unlock()
    {
        if (_mode == LockMode.None)
        {
            return;
        }

        var pending = _hooks.Stats.SnapshotAndReset();
        _mode = LockMode.None;
        _hooks.IsLocked = false;
        _wifiDisconnectSince = null;
        _powerDisconnectSince = null;
        _shutdownInProgress = false;
        _wifiTestNotified = false;
        _powerTestNotified = false;
        // ロック中にアイコンを隠していた場合は、解除時に必ず戻す
        _tray.Visible = true;

        if (_cursorHidden)
        {
            NativeMethods.ShowCursor(true);
            _cursorHidden = false;
        }

        UpdateTray();
        PlaySound(locked: false);

        string summary = DetectionStats.Total(pending) > 0
            ? $"\nロック中の検知: {FormatCounts(pending)}"
            : "\nロック中の検知: なし";
        Logger.Log("ロックを解除しました。" + summary.Trim());
        ShowToast("ロックを解除しました");
        _ = SendNotificationAsync(
            $"🔓 ロックを解除しました\n" +
            $"時刻: {JstClock.NowText}{summary}");
    }

    public void ToggleLock()
    {
        if (_mode == LockMode.None)
        {
            Lock(_lastMode);
        }
        else
        {
            Unlock();
        }
    }

    private void UpdateTray()
    {
        bool locked = _mode != LockMode.None;
        _tray.Icon = locked ? _iconLocked : _iconUnlocked;
        _tray.Text = locked ? "Keyboard Mouse Locker - ロック中" : "Keyboard Mouse Locker - 解除中";
        _toggleItem.Text = locked ? "ロックを解除する" : "ロックする";
        _lockKeyboardItem.Checked = _mode == LockMode.Keyboard;
        _lockMouseItem.Checked = _mode == LockMode.Mouse;
        _lockBothItem.Checked = _mode == LockMode.Both;
    }

    private string DescribeTarget()
    {
        var parts = new List<string>();
        if (_mode is LockMode.Keyboard or LockMode.Both)
        {
            parts.Add(_config.LockKeyboard ? "キーボード" : "キーボード（設定でOFF）");
        }

        if (_mode is LockMode.Mouse or LockMode.Both)
        {
            parts.Add(_config.LockMouseButtons ? "マウス（クリック・ホイール）" : "マウス（設定でOFF）");
            parts.Add(_config.AllowMouseMovement ? "マウス移動は許可（検知のみ）" : "マウス移動もブロック");
        }

        if (_config.HideMousePointer)
        {
            parts.Add("ポインタ非表示");
        }

        if (_config.HideTrayIconWhenLocked)
        {
            parts.Add("ロック中はトレイアイコン非表示（解除はホットキーのみ）");
        }

        if (parts.Count == 0)
        {
            return "（ロック対象がすべてOFFです。設定を確認してください）";
        }

        return string.Join("、", parts);
    }

    private static string FormatCounts((long Keyboard, long Click, long Wheel, long Move) s)
        => $"キーボード {s.Keyboard}回 / クリック {s.Click}回 / ホイール {s.Wheel}回 / マウス移動 {s.Move}回";

    private void Timer_Tick(object? sender, EventArgs e)
    {
        if (_mode == LockMode.None)
        {
            return;
        }

        // 切断シャットダウンは、操作の検知が無くても毎秒チェックする
        CheckDisconnectShutdown();

        var peek = _hooks.Stats.Peek();
        if (DetectionStats.Total(peek) == 0)
        {
            return;
        }

        if (_immediatePending)
        {
            var snap = _hooks.Stats.SnapshotAndReset();
            _immediatePending = false;
            _summaryStartUtc = DateTime.UtcNow;
            Logger.Log($"検知（即通知）: {FormatCounts(snap)}");
            _ = SendNotificationAsync(
                $"⚠️ ロック中に操作を検知しました\n" +
                $"時刻: {JstClock.NowText}\n" +
                $"{FormatCounts(snap)}\n" +
                $"このあと{_config.AggregateMinutes}分ごとに集計して通知します。");
        }
        else if ((DateTime.UtcNow - _summaryStartUtc).TotalMinutes >= _config.AggregateMinutes)
        {
            var snap = _hooks.Stats.SnapshotAndReset();
            _summaryStartUtc = DateTime.UtcNow;
            if (DetectionStats.Total(snap) == 0)
            {
                return;
            }

            Logger.Log($"検知（{_config.AggregateMinutes}分集計）: {FormatCounts(snap)}");
            _ = SendNotificationAsync(
                $"📊 ロック中の操作まとめ（{_config.AggregateMinutes}分間）\n" +
                $"時刻: {JstClock.NowText}\n" +
                $"{FormatCounts(snap)}");
        }
    }

    private async Task SendNotificationAsync(string text)
    {
        bool anyEnabled = false;

        if (_config.EnableSlackNotifications)
        {
            anyEnabled = true;
            var notifier = new SlackNotifier(_config.SlackWebhookUrl);
            if (!notifier.IsConfigured)
            {
                Logger.Log("Slack通知をスキップしました（Webhook URL未設定）");
            }
            else
            {
                var (ok, detail) = await notifier.SendAsync(text).ConfigureAwait(false);
                Logger.Log(ok
                    ? $"Slack通知を送信しました（{detail}）"
                    : $"Slack通知の送信に失敗しました（{detail}）");
            }
        }

        if (_config.EnableDiscordNotifications)
        {
            anyEnabled = true;
            var notifier = new DiscordNotifier(_config.DiscordWebhookUrl);
            if (!notifier.IsConfigured)
            {
                Logger.Log("Discord通知をスキップしました（Webhook URL未設定）");
            }
            else
            {
                var (ok, detail) = await notifier.SendAsync(text).ConfigureAwait(false);
                Logger.Log(ok
                    ? $"Discord通知を送信しました（{detail}）"
                    : $"Discord通知の送信に失敗しました（{detail}）");
            }
        }

        if (!anyEnabled)
        {
            Logger.Log("通知をスキップしました（Slack・Discord とも OFF）");
        }
    }

    private static bool IsWifiConnected()
    {
        try
        {
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211
                    && ni.OperationalStatus == OperationalStatus.Up)
                {
                    return true;
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Log($"Wi-Fi 状態の確認に失敗しました: {ex.Message}");
        }

        return false;
    }

    private static bool IsAcConnected()
    {
        try
        {
            // デスクトップ PC は常に Online になる。ノートPC向けの判定。
            return SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Online;
        }
        catch
        {
            // 分からなければ「つながっている」扱いにし、誤シャットダウンを防ぐ
            return true;
        }
    }

    private void CheckDisconnectShutdown()
    {
        if (_shutdownInProgress || _mode == LockMode.None)
        {
            return;
        }

        if (_config.ShutdownOnWifiDisconnect && _wifiConnectedAtLock)
        {
            if (!IsWifiConnected())
            {
                _wifiDisconnectSince ??= DateTime.UtcNow;
                if ((DateTime.UtcNow - _wifiDisconnectSince.Value).TotalSeconds >= _config.ShutdownDelaySeconds
                    && !_wifiTestNotified)
                {
                    _ = TriggerShutdownAsync("Wi-Fi", isWifi: true);
                    return;
                }
            }
            else
            {
                // つなぎ直したら、動作確認モードの通知もまた送れるようにする
                _wifiDisconnectSince = null;
                _wifiTestNotified = false;
            }
        }

        if (_config.ShutdownOnPowerDisconnect && _acConnectedAtLock)
        {
            if (!IsAcConnected())
            {
                _powerDisconnectSince ??= DateTime.UtcNow;
                if ((DateTime.UtcNow - _powerDisconnectSince.Value).TotalSeconds >= _config.ShutdownDelaySeconds
                    && !_powerTestNotified)
                {
                    _ = TriggerShutdownAsync("充電器(AC電源)", isWifi: false);
                }
            }
            else
            {
                _powerDisconnectSince = null;
                _powerTestNotified = false;
            }
        }
    }

    private async Task TriggerShutdownAsync(string reason, bool isWifi)
    {
        if (_shutdownInProgress)
        {
            return;
        }

        // 動作確認モード: 実際にはシャットダウンせず、通知だけ送る。
        // 通知がOFFならログに残るだけ。切れたままでは1回だけ送る。
        if (_config.ShutdownTestMode)
        {
            if (isWifi)
            {
                _wifiTestNotified = true;
            }
            else
            {
                _powerTestNotified = true;
            }

            Logger.Log($"ロック中に {reason} の切断を検知しました。(動作確認モードのためシャットダウンしません)");
            await SendNotificationAsync(
                $"⚠️ ロック中に {reason} が切断されました\n" +
                $"時刻: {JstClock.NowText}\n" +
                $"動作確認モードのためシャットダウンしません。").ConfigureAwait(false);
            return;
        }

        _shutdownInProgress = true;
        Logger.Log($"ロック中に {reason} の切断を検知しました。シャットダウンします。");
        // シャットダウン前に通知を送る。Wi-Fi 切断の場合は
        // ネットワーク自体が切れているため通知は届かないことがある。
        await SendNotificationAsync(
            $"⚠️ ロック中に {reason} が切断されました\n" +
            $"時刻: {JstClock.NowText}\n" +
            $"シャットダウンします。").ConfigureAwait(false);

        try
        {
            // 5秒後にシャットダウン。通知の送信を待ってから実行する。
            Process.Start(new ProcessStartInfo
            {
                FileName = "shutdown.exe",
                Arguments = "/s /t 5",
                UseShellExecute = false,
                CreateNoWindow = true,
            });
            Logger.Log("シャットダウンを開始しました。");
        }
        catch (Exception ex)
        {
            Logger.Log($"シャットダウンの開始に失敗しました: {ex.Message}");
            _shutdownInProgress = false;
        }
    }

    private void ShowToast(string text)
    {
        if (!_config.ShowToastNotifications)
        {
            return;
        }

        try
        {
            _tray.ShowBalloonTip(1500, "Keyboard Mouse Locker", text, ToolTipIcon.Info);
        }
        catch
        {
            // トーストが出なくてもロック動作には影響させない
        }
    }

    private void PlaySound(bool locked)
    {
        if (!_config.PlaySound)
        {
            return;
        }

        double volume = _config.SoundVolumePercent / 100.0;
        _ = Task.Run(() =>
        {
            try
            {
                if (locked)
                {
                    SoundEffects.PlayLockSound(volume);
                }
                else
                {
                    SoundEffects.PlayUnlockSound(volume);
                }
            }
            catch
            {
                // 音が出なくてもロック動作には影響させない
            }
        });
    }

    private void OpenSettings()
    {
        using var form = new SettingsForm(_config);
        if (form.ShowDialog() != DialogResult.OK)
        {
            return;
        }

        _config.Save();
        ApplyConfigToHooks();
        Logger.SetEnabled(_config.EnableLogging);
        Logger.Log("設定を保存しました。");

        // ロック中のアイコン表示設定が変わった場合は、すぐ反映する
        _tray.Visible = _mode == LockMode.None || !_config.HideTrayIconWhenLocked;

        if (_mode != LockMode.None)
        {
            if (_config.HideMousePointer && !_cursorHidden)
            {
                NativeMethods.ShowCursor(false);
                _cursorHidden = true;
            }
            else if (!_config.HideMousePointer && _cursorHidden)
            {
                NativeMethods.ShowCursor(true);
                _cursorHidden = false;
            }
        }

        UpdateTray();
    }

    private void ExitApp()
    {
        Unlock();
        _allowClose = true;
        _hooks.Dispose();
        _tray.Visible = false;
        Logger.Log("Keyboard Mouse Locker を終了しました。");
        Close();
    }

    private static (Icon Icon, IntPtr Handle) CreateLockIcon(bool locked)
    {
        Color background = locked
            ? Color.FromArgb(0xC0, 0x39, 0x2B)
            : Color.FromArgb(0x27, 0xAE, 0x60);
        var bitmap = new Bitmap(32, 32);
        using (Graphics g = Graphics.FromImage(bitmap))
        {
            g.Clear(background);
            using var pen = new Pen(Color.White, 3);
            // 錠前：ロック中は閉じたツル、解除中は少し浮かせて開いたツル
            g.DrawArc(pen, 10, locked ? 5 : 2, 12, 12, 180, 180);
            g.FillRectangle(Brushes.White, 8, 14, 16, 12);
            using var hole = new SolidBrush(background);
            g.FillRectangle(hole, 14, 18, 4, 5);
        }

        IntPtr handle = bitmap.GetHicon();
        bitmap.Dispose();
        return (Icon.FromHandle(handle), handle);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
            _hooks.Dispose();
            _tray.Dispose();
            _menu.Dispose();
            _iconLocked.Dispose();
            _iconUnlocked.Dispose();
        }

        if (_cursorHidden)
        {
            NativeMethods.ShowCursor(true);
            _cursorHidden = false;
        }

        if (_hIconLocked != IntPtr.Zero)
        {
            NativeMethods.DestroyIcon(_hIconLocked);
        }

        if (_hIconUnlocked != IntPtr.Zero)
        {
            NativeMethods.DestroyIcon(_hIconUnlocked);
        }

        base.Dispose(disposing);
    }
}
