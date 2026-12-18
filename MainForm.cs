using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;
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

// 盗難検知の種類。シャットダウン通知の文言と、
// 動作確認モードの通知済みフラグの切り替えに使う。
public enum TheftKind
{
    Wifi,
    Power,
    Usb,
    Display,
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
    // 設定画面を開いている間は自動ロックしないための目印
    private bool _settingsOpen;
    // 透明カーソルに置き換えたシステムカーソルのハンドル。
    // SetSystemCursor で置き換えたあと、元に戻すまで保持する。
    private IntPtr _blankCursor = IntPtr.Zero;
    private bool _systemCursorHidden;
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

    // 盗難検知(USB・外部モニター)用。
    private int _screensAtLock;
    private DateTime _lastDisplayEventUtc = DateTime.MinValue;
    private readonly Dictionary<string, DateTime> _recentDeviceEvents = new();
    private IntPtr _usbNotifyHandle = IntPtr.Zero;
    private IntPtr _monitorNotifyHandle = IntPtr.Zero;
    private bool _sessionNotifyRegistered;
    // ロック中に無効化したタッチパッドのインスタンスID。解除・終了時に戻す。
    private List<string> _disabledTouchpadIds = new();

    public MainForm()
    {
        string baseDir = AppContext.BaseDirectory;
        string configPath = Path.Combine(baseDir, "config.json");
        Logger.SetPath(Path.Combine(baseDir, "log.txt"));

        _config = AppConfig.Load(configPath);
        Logger.SetEnabled(_config.EnableLogging);
        if (!File.Exists(configPath))
        {
            _config.Save();
        }

        // 前回アプリが落ちてタッチパッドが無効化されたままの場合に戻す
        TouchpadManager.RecoverOnStartup();

        // 前回アプリがロック中に落ちてポインタが隠れたままの
        // 場合に、表示に戻す
        EnsureCursorVisible();

        // 前回アプリがロック中に落ちてシステムカーソルが透明な
        // ままだった場合に、レジストリの設定から読み直して戻す。
        // 何も変わっていなければ、ただ読み直すだけ。
        NativeMethods.SystemParametersInfo(SPI_SETCURSORS, 0, IntPtr.Zero, SPIF_SENDCHANGE);

        ApplyConfigToHooks();
        (_iconLocked, _hIconLocked) = CreateLockIcon(locked: true);
        (_iconUnlocked, _hIconUnlocked) = CreateLockIcon(locked: false);

        Text = "Keyboard Mouse Locker";
        Icon = AppIcon.Load();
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
            // USB 機器とモニターの抜き差しを WM_DEVICECHANGE で受け取る。
            // 設定が OFF でも登録だけしておき、検知するかどうかは
            // 設定で切り替える(再起動なしで ON/OFF できるように)。
            // モニターは GUID_DEVINTERFACE_MONITOR で受ける。画面数だけを
            // 見ていると、ノートPCのふたを閉じて外部モニターだけを使っている
            // 場合(HDMIを抜くと内蔵画面に切り替わり画面数は1のまま)など、
            // 抜き差しが分からないため。
            _usbNotifyHandle = RegisterDeviceNotification(Handle,
                new Guid("A5DCBF10-6530-11D2-901F-00C04FB951ED"));
            _monitorNotifyHandle = RegisterDeviceNotification(Handle,
                new Guid("E6F07B5F-EE97-4A90-B076-33F57BF4EAA7"));
            if (_usbNotifyHandle == IntPtr.Zero)
            {
                Logger.Log("USB 機器の検知登録に失敗しました。USB の抜き差し検知は使えません。");
            }

            if (_monitorNotifyHandle == IntPtr.Zero)
            {
                Logger.Log("モニターの検知登録に失敗しました。モニターの抜き差し検知は使えません。");
            }

            // ワークステーションのロック/解除などのセッション変化を受け取る。
            // 変化の前後では修飾キーの keyup を取りこぼしやすく、追っている
            // 状態が「押されたまま」に固まると Ctrl+X だけでホットキーが
            // 成立してしまうため、変化があったら状態をリセットする。
            _sessionNotifyRegistered =
                NativeMethods.WTSRegisterSessionNotification(Handle, 0);
            if (!_sessionNotifyRegistered)
            {
                Logger.Log("セッション変化の通知登録に失敗しました。");
            }

            if (!_hooks.Install())
            {
                MessageBox.Show(
                    "キーボード／マウスのフックをインストールできませんでした。ログ (log.txt) を確認してください。",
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

    // ShowCursor は内部カウンタ方式で、カーソルが表示されるのは
    // カウンタが 0 以上のときだけ。カウンタはシステム全体で共有
    // されていて、他のアプリやフレームワークが ShowCursor(true)
    // を呼んでいると 1 以上になっていることがある。その状態で
    // ShowCursor(false) を1回呼んでも 1→0 で表示されたままに
    // なる。戻り値(新しいカウンタ値)が 0 未満になるまで繰り返す。
    private static void HideCursorCompletely()
    {
        int count = 0;
        for (int i = 0; i < 100; i++)
        {
            count = NativeMethods.ShowCursor(false);
            if (count < 0)
            {
                break;
            }
        }

        Logger.Log($"ポインタを非表示にしました (ShowCursor カウンタ: {count})");
    }

    // 逆に、戻り値が 0 以上になるまで ShowCursor(true) を繰り返す。
    private static void ShowCursorCompletely()
    {
        int count = 0;
        for (int i = 0; i < 100; i++)
        {
            count = NativeMethods.ShowCursor(true);
            if (count >= 0)
            {
                break;
            }
        }

        Logger.Log($"ポインタを表示に戻しました (ShowCursor カウンタ: {count})");
    }

    // システムカーソルの種類(SetSystemCursor 用)。
    private const uint OCR_NORMAL = 32512;
    private const uint OCR_IBEAM = 32513;
    private const uint OCR_WAIT = 32514;
    private const uint OCR_CROSS = 32515;
    private const uint OCR_UP = 32516;
    private const uint OCR_SIZENWSE = 32642;
    private const uint OCR_SIZENESW = 32643;
    private const uint OCR_SIZEWE = 32644;
    private const uint OCR_SIZENS = 32645;
    private const uint OCR_SIZEALL = 32646;
    private const uint OCR_NO = 32648;
    private const uint OCR_HAND = 32649;
    private const uint OCR_APPSTARTING = 32650;
    private const uint SPI_SETCURSORS = 0x0057;
    private const uint SPIF_SENDCHANGE = 0x0002;

    // 完全に透明な 32x32 カーソルを作る。AND マスクを全て 1(透明)、
    // XOR マスクを全て 0 にする。1行は 32bit/8 = 4バイト、32行で128バイト。
    private static IntPtr CreateBlankCursor()
    {
        byte[] andMask = new byte[32 * 4];
        Array.Fill(andMask, (byte)0xFF);
        byte[] xorMask = new byte[32 * 4];
        return NativeMethods.CreateCursor(IntPtr.Zero, 0, 0, 32, 32, andMask, xorMask);
    }

    // ShowCursor だけでは他のアプリの上ではポインタが表示されたまま
    // になるため、システムカーソル自体を透明なカーソルに置き換える。
    // これでどのウィンドウの上でもポインタが見えなくなる。
    private void HideSystemCursor()
    {
        if (_systemCursorHidden)
        {
            return;
        }

        _blankCursor = CreateBlankCursor();
        if (_blankCursor == IntPtr.Zero)
        {
            Logger.Log("透明カーソルの作成に失敗しました。ポインタは表示されたままです。");
            return;
        }

        uint[] ids =
        {
            OCR_NORMAL, OCR_IBEAM, OCR_WAIT, OCR_CROSS, OCR_UP,
            OCR_SIZENWSE, OCR_SIZENESW, OCR_SIZEWE, OCR_SIZENS, OCR_SIZEALL,
            OCR_NO, OCR_HAND, OCR_APPSTARTING,
        };
        int failed = 0;
        foreach (uint id in ids)
        {
            if (!NativeMethods.SetSystemCursor(_blankCursor, id))
            {
                failed++;
            }
        }

        _systemCursorHidden = true;
        Logger.Log(failed == 0
            ? "システムカーソルを透明にしました。"
            : $"システムカーソルを透明にしました（失敗 {failed} 件）。");
    }

    // システムカーソルをレジストリの設定から読み直して元に戻す。
    private void RestoreSystemCursor()
    {
        if (!_systemCursorHidden)
        {
            return;
        }

        NativeMethods.SystemParametersInfo(SPI_SETCURSORS, 0, IntPtr.Zero, SPIF_SENDCHANGE);
        if (_blankCursor != IntPtr.Zero)
        {
            NativeMethods.DestroyCursor(_blankCursor);
            _blankCursor = IntPtr.Zero;
        }

        _systemCursorHidden = false;
        Logger.Log("システムカーソルを元に戻しました。");
    }

    // 起動時にポインタが表示されていることを保証する。前回アプリが
    // ロック中に落ちてポインタが隠れたままだった場合に、表示に戻す。
    // すでに表示されている場合はカウンタを動かさない。
    private static void EnsureCursorVisible()
    {
        int count = NativeMethods.ShowCursor(true);
        if (count > 0)
        {
            // もともと表示されていた(カウンタが 0 以上だった)ので戻す
            NativeMethods.ShowCursor(false);
            return;
        }

        while (count < 0)
        {
            count = NativeMethods.ShowCursor(true);
        }

        Logger.Log($"起動時にポインタが隠れていたため、表示に戻しました (ShowCursor カウンタ: {count})");
    }

    public void Lock(LockMode mode, bool autoLock = false)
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
        // 外部モニター検知の基準もロック時点の画面数にする
        _screensAtLock = Screen.AllScreens.Length;
        _lastDisplayEventUtc = DateTime.MinValue;
        // タッチパッドの無効化(設定が ON のときだけ)。管理者権限が
        // ない場合は TouchpadManager がログに残して何もしない。
        if (_config.DisableTouchpadWhenLocked)
        {
            _disabledTouchpadIds = TouchpadManager.DisableTouchpads();
        }

        if (_config.HideMousePointer && !_cursorHidden)
        {
            HideCursorCompletely();
            HideSystemCursor();
            _cursorHidden = true;
        }

        UpdateTray();
        if (_config.HideTrayIconWhenLocked)
        {
            // ロック中はトレイからアイコンを消す。解除はホットキーのみになる。
            _tray.Visible = false;
        }
        PlaySound(locked: true,
            volumePercent: autoLock ? _config.AutoLockSoundVolumePercent : null);

        string target = DescribeTarget();
        Logger.Log(autoLock
            ? $"無操作が{_config.AutoLockIdleMinutes}分続いたため、自動でロックしました。対象: {target}"
            : $"ロックしました。対象: {target}");
        // 通知に解除のホットキーを載せない(Slack を見る人にも
        // 解除キーが漏れないようにする)。ホットキーは設定画面と
        // config.json で確認できる。
        ShowToast(autoLock ? "自動でロックしました" : "ロックしました");
        _ = SendNotificationAsync(
            (autoLock
                ? $"🔒 無操作が{_config.AutoLockIdleMinutes}分続いたため、自動でロックしました\n"
                : "🔒 キーボード・マウスをロックしました\n") +
            $"{JstClock.TimeText}\n" +
            $"ロック対象: {target}");
        RunLockUnlockCommand(_config.LockCommand, "ロック時");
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
        RestoreTouchpads();
        // ロック中にアイコンを隠していた場合は、解除時に必ず戻す
        _tray.Visible = true;

        if (_cursorHidden)
        {
            ShowCursorCompletely();
            RestoreSystemCursor();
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
            $"{JstClock.TimeText}{summary}");
        RunLockUnlockCommand(_config.UnlockCommand, "解除時");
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

    // ロック／解除時に、設定されたコマンドを実行する。手動ロック・
    // ホットキー・自動ロックのどれでも Lock() を通るので、すべての
    // ロックで実行される。結果は待たず、別スレッドで待ってログに残す。
    private void RunLockUnlockCommand(string command, string timing)
    {
        if (!_config.EnableLockCommand)
        {
            return;
        }

        string trimmed = (command ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            string result = await RunCommandAsync(trimmed, timeoutSeconds: 30);
            Logger.Log($"{timing}コマンド: {result}（{trimmed}）");
        });
    }

    // コマンドを cmd.exe /c で実行する。環境変数(%LOCALAPPDATA%など)や
    // 引用符付きのパス、引数をそのまま書けるようにするため、シェル経由に
    // している。ウィンドウは出さない。終了を最大 timeoutSeconds 秒待ち、
    // 結果を文字列で返す。時間切れでもプロセスは殺さない(GUIアプリの
    // ように終わらないコマンドを想定)。
    internal static async Task<string> RunCommandAsync(string command, int timeoutSeconds)
    {
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = "/c " + command,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
            };
            using var process = Process.Start(startInfo);
            if (process == null)
            {
                return "起動できませんでした";
            }

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
            try
            {
                await process.WaitForExitAsync(timeout.Token);
                return $"実行しました（終了コード {process.ExitCode}）";
            }
            catch (OperationCanceledException)
            {
                return $"実行しました（{timeoutSeconds}秒たっても終了していないため、結果は不明です）";
            }
        }
        catch (Exception ex)
        {
            return $"実行に失敗しました: {ex.Message}";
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

    // 無操作が設定した分数続いたら自動でロックする。
    // 既存の1秒タイマーから呼ばれ、Windows に「最後の入力はいつか」を
    // 1回聞くだけなので、動作が重くなることはない。自動ロックが OFF の
    // ときや設定画面を開いている間は、問い合わせ自体をしない。
    private void CheckAutoLock()
    {
        if (!_config.EnableAutoLock || _settingsOpen)
        {
            return;
        }

        var info = new LastInputInfo
        {
            CbSize = (uint)Marshal.SizeOf<LastInputInfo>(),
        };
        if (!NativeMethods.GetLastInputInfo(ref info))
        {
            return;
        }

        // ティックカウントは約49.7日で一周するが、uint の引き算なら
        // 一周をまたいでも無操作時間が正しく出る。
        uint idleMs = (uint)Environment.TickCount - info.DwTime;
        if (idleMs >= (uint)_config.AutoLockIdleMinutes * 60_000u)
        {
            // 自動ロックは両方ロックにする（ロック対象の設定はそのまま効く）
            Lock(LockMode.Both, autoLock: true);
        }
    }

    private void Timer_Tick(object? sender, EventArgs e)
    {
        if (_mode == LockMode.None)
        {
            // ロックしていない間は、無操作が続いたら自動でロックするかだけ見る
            CheckAutoLock();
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
                $"{JstClock.TimeText}\n" +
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
                $"{JstClock.TimeText}\n" +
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
                    _ = TriggerShutdownAsync("Wi-Fi が切断されました", TheftKind.Wifi);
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
                    _ = TriggerShutdownAsync("充電器(AC電源) が切断されました", TheftKind.Power);
                }
            }
            else
            {
                _powerDisconnectSince = null;
                _powerTestNotified = false;
            }
        }
    }

    // 盗難検知(USB・外部モニター)の共通処理。shutdownEnabled が
    // false なら検知して通知するだけ。true なら通知してシャットダウンする。
    // 動作確認モードのときは、どちらもシャットダウンしない。
    private async Task HandleTheftEventAsync(string title, TheftKind kind, bool shutdownEnabled)
    {
        if (!shutdownEnabled)
        {
            Logger.Log($"ロック中に {title}。(検知のみ)");
            await SendNotificationAsync(
                $"⚠️ ロック中に {title}\n" +
                $"{JstClock.TimeText}").ConfigureAwait(false);
            return;
        }

        await TriggerShutdownAsync(title, kind).ConfigureAwait(false);
    }

    private async Task TriggerShutdownAsync(string title, TheftKind kind)
    {
        if (_shutdownInProgress)
        {
            return;
        }

        // 動作確認モード: 実際にはシャットダウンせず、通知だけ送る。
        // 通知がOFFならログに残るだけ。Wi-Fi / 充電器は切れたままでは
        // 1回だけ送る。USB / 外部モニターは出来事ごとの検知なので、
        // 重複防止はそちらの側で行う。
        if (_config.ShutdownTestMode)
        {
            if (kind == TheftKind.Wifi)
            {
                _wifiTestNotified = true;
            }
            else if (kind == TheftKind.Power)
            {
                _powerTestNotified = true;
            }

            Logger.Log($"ロック中に {title}。(動作確認モードのためシャットダウンしません)");
            await SendNotificationAsync(
                $"⚠️ ロック中に {title}\n" +
                $"{JstClock.TimeText}\n" +
                $"動作確認モードのためシャットダウンしません。").ConfigureAwait(false);
            return;
        }

        _shutdownInProgress = true;
        Logger.Log($"ロック中に {title}。シャットダウンします。");
        // シャットダウン前に通知を送る。Wi-Fi 切断の場合は
        // ネットワーク自体が切れているため通知は届かないことがある。
        await SendNotificationAsync(
            $"⚠️ ロック中に {title}\n" +
            $"{JstClock.TimeText}\n" +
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

    // USB 機器の抜き差し(WM_DEVICECHANGE)と画面の変化(WM_DISPLAYCHANGE)
    // を受け取る。ウィンドウは非表示でもハンドルがあるので届く。
    protected override void WndProc(ref Message m)
    {
        const int WM_DEVICECHANGE = 0x0219;
        const int WM_DISPLAYCHANGE = 0x007E;
        const int WM_POWERBROADCAST = 0x0218;
        const int WM_WTSSESSION_CHANGE = 0x02B1;
        if (m.Msg == WM_DEVICECHANGE)
        {
            HandleDeviceChange(m.WParam, m.LParam);
        }
        else if (m.Msg == WM_DISPLAYCHANGE)
        {
            HandleDisplayChange();
        }
        else if (m.Msg == WM_WTSSESSION_CHANGE || m.Msg == WM_POWERBROADCAST)
        {
            // セッション変化(ワークステーションのロック/解除など)と
            // スリープ復帰の前後では、修飾キーの keyup を取りこぼして
            // 追っている状態が固まることがあるため、リセットしておく。
            _hooks.ResetModifierState();
        }

        base.WndProc(ref m);
    }

    private static IntPtr RegisterDeviceNotification(IntPtr hwnd, Guid classGuid)
    {
        try
        {
            var filter = new DevBroadcastDeviceInterface
            {
                DeviceType = 5, // DBT_DEVTYP_DEVICEINTERFACE
                ClassGuid = classGuid,
            };
            filter.Size = Marshal.SizeOf(filter);
            IntPtr ptr = Marshal.AllocHGlobal(filter.Size);
            try
            {
                Marshal.StructureToPtr(filter, ptr, false);
                // DEVICE_NOTIFY_WINDOW_HANDLE = 0
                return NativeMethods.RegisterDeviceNotification(hwnd, ptr, 0);
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }
        }
        catch (Exception ex)
        {
            Logger.Log("機器の検知登録に失敗しました: " + ex.Message);
            return IntPtr.Zero;
        }
    }

    private void RestoreTouchpads()
    {
        if (_disabledTouchpadIds.Count == 0)
        {
            return;
        }

        TouchpadManager.EnableTouchpads(_disabledTouchpadIds);
        _disabledTouchpadIds = new List<string>();
    }

    private void HandleDeviceChange(IntPtr wParam, IntPtr lParam)
    {
        if (_mode == LockMode.None)
        {
            return;
        }

        int eventType = wParam.ToInt32();
        bool arrived = eventType == 0x8000; // DBT_DEVICEARRIVAL
        bool removed = eventType == 0x8004; // DBT_DEVICEREMOVECOMPLETE
        if (!arrived && !removed)
        {
            return;
        }

        if (lParam == IntPtr.Zero)
        {
            return;
        }

        // DEV_BROADCAST_HDR: size(4) + devicetype(4)。5以外(ボリューム等)は無視する。
        // ボリュームも見ると、USBメモリ1本で2通の通知になってしまうため。
        if (Marshal.ReadInt32(lParam, 4) != 5)
        {
            return;
        }

        // デバイスパスは構造体の28バイト目から。\\?\USB#VID_...#...#{GUID} の形。
        // モニターは \\?\DISPLAY#...#{E6F07B5F-EE97-4A90-B076-33F57BF4EAA7}。
        string path = Marshal.PtrToStringUni(lParam + 28) ?? string.Empty;
        bool isMonitor = path.Contains("E6F07B5F-EE97-4A90-B076-33F57BF4EAA7", StringComparison.OrdinalIgnoreCase);
        if (isMonitor)
        {
            if (!_config.DetectDisplayChange)
            {
                return;
            }
        }
        else if (!_config.DetectUsbDevices)
        {
            return;
        }

        // 複合デバイスは MI_00 / MI_01 のように複数のインタフェースで
        // 通知が来るので、MI_xx と #{GUID} を除いて1台にまとめる。
        int brace = path.IndexOf("#{", StringComparison.Ordinal);
        string basePath = brace >= 0 ? path[..brace] : path;
        while (true)
        {
            int mi = basePath.IndexOf("&MI_", StringComparison.OrdinalIgnoreCase);
            if (mi < 0)
            {
                break;
            }

            int hash = basePath.IndexOf('#', mi);
            basePath = hash >= 0 ? basePath[..mi] + basePath[hash..] : basePath[..mi];
        }

        string key = basePath + (arrived ? "+in" : "-out");
        DateTime now = DateTime.UtcNow;
        if (_recentDeviceEvents.TryGetValue(key, out DateTime last) && (now - last).TotalSeconds < 2)
        {
            return;
        }

        _recentDeviceEvents[key] = now;
        // 古い記録を掃除して辞書が膨らまないようにする
        foreach (string oldKey in new List<string>(_recentDeviceEvents.Keys))
        {
            if ((now - _recentDeviceEvents[oldKey]).TotalSeconds > 10)
            {
                _recentDeviceEvents.Remove(oldKey);
            }
        }

        if (isMonitor)
        {
            string title = $"外部モニターが{(arrived ? "接続" : "取り外し")}されました";
            _ = HandleTheftEventAsync(title, TheftKind.Display, _config.ShutdownOnDisplayChange);
            return;
        }

        string desc = ClassifyUsbDevice(path);
        string usbTitle = $"{desc}が{(arrived ? "接続" : "取り外し")}されました";
        _ = HandleTheftEventAsync(usbTitle, TheftKind.Usb, _config.ShutdownOnUsbDeviceChange);
    }

    private static string ClassifyUsbDevice(string path)
    {
        if (path.Contains("USBSTOR", StringComparison.OrdinalIgnoreCase))
        {
            return "USBストレージ";
        }

        if (path.Contains("HID", StringComparison.OrdinalIgnoreCase))
        {
            return "USBキーボード/マウス(HID)";
        }

        if (path.Contains("USB", StringComparison.OrdinalIgnoreCase))
        {
            return "USBデバイス";
        }

        return "デバイス";
    }

    private void HandleDisplayChange()
    {
        if (_mode == LockMode.None || !_config.DetectDisplayChange)
        {
            return;
        }

        DateTime now = DateTime.UtcNow;
        // 解像度の変更でも WM_DISPLAYCHANGE は来るので、2秒以内の
        // 連続した通知は1回にまとめる。
        if ((now - _lastDisplayEventUtc).TotalSeconds < 2)
        {
            return;
        }

        _lastDisplayEventUtc = now;
        int current = Screen.AllScreens.Length;
        int before = _screensAtLock;
        // 増えた場合も基準を更新しておき、あとで外れたときに検知できるようにする
        _screensAtLock = current;
        if (current < before)
        {
            _ = HandleTheftEventAsync("外部モニターが取り外されました", TheftKind.Display, _config.ShutdownOnDisplayChange);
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

    // volumePercent を渡すと、その音量(%)で鳴らす。自動ロック時は
    // 手動ロックとは別の音量(AutoLockSoundVolumePercent)を使う。
    // 「音を鳴らす」(PlaySound)が OFF のときは、どちらも鳴らない。
    private void PlaySound(bool locked, int? volumePercent = null)
    {
        if (!_config.PlaySound)
        {
            return;
        }

        double volume = (volumePercent ?? _config.SoundVolumePercent) / 100.0;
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
        _settingsOpen = true;
        using var form = new SettingsForm(_config);
        DialogResult result = form.ShowDialog();
        _settingsOpen = false;
        if (result != DialogResult.OK)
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
                HideCursorCompletely();
                HideSystemCursor();
                _cursorHidden = true;
            }
            else if (!_config.HideMousePointer && _cursorHidden)
            {
                ShowCursorCompletely();
                RestoreSystemCursor();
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

        if (_usbNotifyHandle != IntPtr.Zero)
        {
            NativeMethods.UnregisterDeviceNotification(_usbNotifyHandle);
            _usbNotifyHandle = IntPtr.Zero;
        }

        if (_monitorNotifyHandle != IntPtr.Zero)
        {
            NativeMethods.UnregisterDeviceNotification(_monitorNotifyHandle);
            _monitorNotifyHandle = IntPtr.Zero;
        }

        if (_sessionNotifyRegistered)
        {
            NativeMethods.WTSUnRegisterSessionNotification(Handle);
            _sessionNotifyRegistered = false;
        }

        RestoreTouchpads();

        if (_cursorHidden)
        {
            ShowCursorCompletely();
            RestoreSystemCursor();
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
