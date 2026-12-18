using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace KeyboardMouseLocker;

/// <summary>ロック中に検知した操作の回数。フックのコールバックから呼ばれるためスレッドセーフにする。</summary>
public sealed class DetectionStats
{
    private long _keyboard;
    private long _click;
    private long _wheel;
    private long _move;

    public void AddKeyboard() => Interlocked.Increment(ref _keyboard);
    public void AddClick() => Interlocked.Increment(ref _click);
    public void AddWheel() => Interlocked.Increment(ref _wheel);
    public void AddMove() => Interlocked.Increment(ref _move);

    public (long Keyboard, long Click, long Wheel, long Move) Peek()
        => (Interlocked.Read(ref _keyboard), Interlocked.Read(ref _click),
            Interlocked.Read(ref _wheel), Interlocked.Read(ref _move));

    public (long Keyboard, long Click, long Wheel, long Move) SnapshotAndReset()
    {
        return (
            Interlocked.Exchange(ref _keyboard, 0),
            Interlocked.Exchange(ref _click, 0),
            Interlocked.Exchange(ref _wheel, 0),
            Interlocked.Exchange(ref _move, 0));
    }

    public static long Total((long Keyboard, long Click, long Wheel, long Move) s)
        => s.Keyboard + s.Click + s.Wheel + s.Move;
}

internal delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

[StructLayout(LayoutKind.Sequential)]
internal struct KbdLlHookStruct
{
    public uint VkCode;
    public uint ScanCode;
    public uint Flags;
    public uint Time;
    public IntPtr DwExtraInfo;
}

internal static class NativeMethods
{
    // v1.0.1 の教訓: LibraryImport は DllImport(CharSet.Auto) と違い、
    // 関数名に自動で W/A を付けない。kernel32/user32 には
    // GetModuleHandle / SetWindowsHookEx というエクスポートは存在せず、
    // GetModuleHandleW / SetWindowsHookExW しかないため、LibraryImport
    // のままだと EntryPointNotFoundException になる。GetModuleHandle を
    // 直した v1.0.1 でも、次に SetWindowsHookEx で同じ例外が出た。
    // そのため全てを DllImport(CharSet.Unicode) に戻した。これなら
    // W 版がある関数は W 版が、無い関数はそのままの名前が探される。
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    internal static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    internal static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    internal static extern int ShowCursor([MarshalAs(UnmanagedType.Bool)] bool bShow);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool DestroyIcon(IntPtr hIcon);

    // USB 機器の抜き差し検知用。WM_DEVICECHANGE を受け取るには
    // RegisterDeviceNotification で USB デバイスインタフェースを登録する。
    // v1.0.1 の教訓と同じく DllImport(CharSet.Unicode) を使う。
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern IntPtr RegisterDeviceNotification(IntPtr hRecipient, IntPtr notificationFilter, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool UnregisterDeviceNotification(IntPtr handle);

    // ポインタ非表示用。ShowCursor は自プロセスのウィンドウ上でしか
    // 効かない(カウンタが -1 でも他のアプリの上では表示される)ため、
    // システムカーソル自体を透明なカーソルに置き換える。
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern IntPtr CreateCursor(IntPtr hInst, int xHotSpot, int yHotSpot, int nWidth, int nHeight, byte[] pvANDPlane, byte[] pvXORPlane);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SetSystemCursor(IntPtr hcur, uint id);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SystemParametersInfo(uint uiAction, uint uiParam, IntPtr pvParam, uint fWinIni);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool DestroyCursor(IntPtr hcur);

    // 無操作時間の取得用。Windows 全体の最終入力時刻(ティックカウント)を返す。
    // 自動ロックの判定に使う。1秒に1回の問い合わせで負荷はほぼない。
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetLastInputInfo(ref LastInputInfo plii);

    // セッション変化(ワークステーションのロック/解除など)の通知登録用。
    // 修飾キーの keyup を取りこぼして状態が固まるのを防ぐため、
    // 変化があったら追っている状態をリセットする。
    [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool WTSRegisterSessionNotification(IntPtr hWnd, uint dwFlags);

    [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool WTSUnRegisterSessionNotification(IntPtr hWnd);
}

// USB デバイスインタフェースの通知フィルタ。Name は可変長なので
// 先頭1文字だけ宣言し、受け取った側はポインタ計算で文字列を読む。
[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct DevBroadcastDeviceInterface
{
    public int Size;
    public int DeviceType; // DBT_DEVTYP_DEVICEINTERFACE = 5
    public int Reserved;
    public Guid ClassGuid;
    public char Name;
}

// GetLastInputInfo 用。DwTime は最終入力時のティックカウント。
[StructLayout(LayoutKind.Sequential)]
internal struct LastInputInfo
{
    public uint CbSize;
    public uint DwTime;
}

/// <summary>
/// 低レベルフック WH_KEYBOARD_LL / WH_MOUSE_LL で入力を検知・ブロックする。
/// フックですべてのキーを握りつぶすと RegisterHotKey には届かないため、
/// ロック／解除ホットキーはフックのコールバック内で自分で検知する。
/// </summary>
public sealed class InputHooks : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WH_MOUSE_LL = 14;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;
    private const int WM_MOUSEMOVE = 0x0200;
    private const int WM_LBUTTONDOWN = 0x0201;
    private const int WM_RBUTTONDOWN = 0x0204;
    private const int WM_MBUTTONDOWN = 0x0207;
    private const int WM_XBUTTONDOWN = 0x020B;
    private const int WM_MOUSEWHEEL = 0x020A;
    private const int WM_MOUSEHWHEEL = 0x020E;
    private const int VK_CONTROL = 0x11;
    private const int VK_MENU = 0x12;
    private const int VK_SHIFT = 0x10;
    private const int VK_LWIN = 0x5B;
    private const int VK_RWIN = 0x5C;
    private const int VK_LSHIFT = 0xA0;
    private const int VK_RSHIFT = 0xA1;
    private const int VK_LCONTROL = 0xA2;
    private const int VK_RCONTROL = 0xA3;
    private const int VK_LMENU = 0xA4;
    private const int VK_RMENU = 0xA5;

    private readonly HookProc _keyboardProc;
    private readonly HookProc _mouseProc;
    private IntPtr _keyboardHook = IntPtr.Zero;
    private IntPtr _mouseHook = IntPtr.Zero;
    private DateTime _lastMoveCounted = DateTime.MinValue;
    private bool _disposed;

    // v1.0.3 の修正の核心: 修飾キーの状態はフック内で自分で追う。
    // ロック中に Ctrl/Alt の keydown を握りつぶすと、OS には Ctrl/Alt が
    // 押されたことが伝わらず、GetAsyncKeyState は「押されていない」と
    // 返すようになる。解除はロック中に押すものなので、GetAsyncKeyState
    // だけに頼ると解除キー(Ctrl+Alt+F)が永遠に検知できない。
    // ロックは解除中に押すので Ctrl/Alt が OS に届き、検知できた。
    // これが「ロックはできるのに解除できない」の原因。
    private bool _ctrlDown;
    private bool _altDown;
    private bool _shiftDown;
    private bool _winDown;
    // ホットキー本体(F)の長押し・オートリピートで何度も切り替わらないようにする
    private bool _hotkeyKeyDown;

    public DetectionStats Stats { get; } = new();

    /// <summary>MainForm がロック状態に合わせて設定する。</summary>
    public bool IsLocked { get; set; }

    public bool LockKeyboard { get; set; } = true;
    public bool LockMouseButtons { get; set; } = true;

    /// <summary>true のときマウス移動もブロックする (AllowMouseMovement の逆)。</summary>
    public bool BlockMouseMovement { get; set; } = true;

    public Hotkey Hotkey { get; set; } = new Hotkey { Ctrl = true, Alt = true, Key = (int)'X', KeyName = "X" };

    public event Action? HotkeyPressed;

    // 追っている修飾キーの状態を全部リセットする。スリープ復帰や
    // ワークステーションのロック/解除など、keyup を取りこぼしやすい
    // 場面で MainForm から呼ばれる。固まった「押されたまま」を消すため。
    public void ResetModifierState()
    {
        _ctrlDown = false;
        _altDown = false;
        _shiftDown = false;
        _winDown = false;
        _hotkeyKeyDown = false;
    }

    public InputHooks()
    {
        _keyboardProc = KeyboardHookCallback;
        _mouseProc = MouseHookCallback;
    }

    public bool Install()
    {
        // 低レベルフック(WH_KEYBOARD_LL / WH_MOUSE_LL)は hMod=IntPtr.Zero でも
        // 動くことが多いため、GetModuleHandle が取れなくても / 失敗しても
        // hMod=0 でリトライする。例外はここで吸収し、呼び出し元(MainFormのLoad)
        // まで漏らしてアプリを落とさない。
        IntPtr hMod = IntPtr.Zero;
        try
        {
            hMod = NativeMethods.GetModuleHandle(null);
        }
        catch (Exception ex)
        {
            Logger.Log($"GetModuleHandleに失敗しました。hMod=0で続行します: {ex}");
            hMod = IntPtr.Zero;
        }

        try
        {
            _keyboardHook = NativeMethods.SetWindowsHookEx(WH_KEYBOARD_LL, _keyboardProc, hMod, 0);
            _mouseHook = NativeMethods.SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, hMod, 0);
            if (_keyboardHook == IntPtr.Zero || _mouseHook == IntPtr.Zero)
            {
                int error = Marshal.GetLastWin32Error();
                Logger.Log($"フックのインストールに失敗しました(hMod={hMod})。Win32エラー: {error}。hMod=0で再試行します。");
                Uninstall();
                _keyboardHook = NativeMethods.SetWindowsHookEx(WH_KEYBOARD_LL, _keyboardProc, IntPtr.Zero, 0);
                _mouseHook = NativeMethods.SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, IntPtr.Zero, 0);
            }

            if (_keyboardHook == IntPtr.Zero || _mouseHook == IntPtr.Zero)
            {
                int error = Marshal.GetLastWin32Error();
                Logger.Log($"フックのインストールに失敗しました。Win32エラー: {error}");
                Uninstall();
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            // どの P/Invoke で落ちたか分かるよう、スタックトレースまで残す
            Logger.Log($"フックのインストール中に例外が発生しました: {ex}");
            Uninstall();
            return false;
        }
    }

    public void Uninstall()
    {
        try
        {
            if (_keyboardHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_keyboardHook);
                _keyboardHook = IntPtr.Zero;
            }
        }
        catch (Exception ex)
        {
            Logger.Log($"キーボードフックの解除に失敗しました: {ex}");
            _keyboardHook = IntPtr.Zero;
        }

        try
        {
            if (_mouseHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_mouseHook);
                _mouseHook = IntPtr.Zero;
            }
        }
        catch (Exception ex)
        {
            Logger.Log($"マウスフックの解除に失敗しました: {ex}");
            _mouseHook = IntPtr.Zero;
        }
    }

    private void UpdateModifierState(int vkCode, bool down)
    {
        bool isModifier = true;
        switch (vkCode)
        {
            case VK_CONTROL:
            case VK_LCONTROL:
            case VK_RCONTROL:
                _ctrlDown = down;
                break;
            case VK_MENU:
            case VK_LMENU:
            case VK_RMENU:
                _altDown = down;
                break;
            case VK_SHIFT:
            case VK_LSHIFT:
            case VK_RSHIFT:
                _shiftDown = down;
                break;
            case VK_LWIN:
            case VK_RWIN:
                _winDown = down;
                break;
            default:
                isModifier = false;
                break;
        }

        if (isModifier && !down)
        {
            // 修飾キーが離れたらホットキーの組み合わせは終わり。
            // 本体キーの keyup を取りこぼしていた場合でも、次の押下が
            // 「オートリピート」と誤判定されて無視されないようにする。
            _hotkeyKeyDown = false;
        }
    }

    private bool IsHotkey(int vkCode)
    {
        if (vkCode != Hotkey.Key)
        {
            return false;
        }

        // 修飾キーの状態の見方:
        // - キーを握りつぶしていない間(解除中など)は、OS の状態
        //   (GetAsyncKeyState)が正しい。自分で追った状態は、Ctrl+Alt+Del や
        //   UAC のセキュアデスクトップ、スリープ復帰などで keyup を
        //   取りこぼすと「押されたまま」に固まることがあるため、ここでは
        //   使わない(固まると Ctrl+X だけでホットキーが成立してしまう)。
        // - ロック中でキーを握りつぶしている間は、OS には修飾キーの
        //   keydown が届かず「押されていない」と返るため、自分で追った
        //   状態を主とし、OS の状態を補助にする。
        bool swallowing = IsLocked && LockKeyboard;
        bool ctrlDown = swallowing
            ? _ctrlDown || NativeMethods.GetAsyncKeyState(VK_CONTROL) < 0
            : NativeMethods.GetAsyncKeyState(VK_CONTROL) < 0;
        bool altDown = swallowing
            ? _altDown || NativeMethods.GetAsyncKeyState(VK_MENU) < 0
            : NativeMethods.GetAsyncKeyState(VK_MENU) < 0;
        bool shiftDown = swallowing
            ? _shiftDown || NativeMethods.GetAsyncKeyState(VK_SHIFT) < 0
            : NativeMethods.GetAsyncKeyState(VK_SHIFT) < 0;
        bool winDown = swallowing
            ? _winDown
                || NativeMethods.GetAsyncKeyState(VK_LWIN) < 0
                || NativeMethods.GetAsyncKeyState(VK_RWIN) < 0
            : NativeMethods.GetAsyncKeyState(VK_LWIN) < 0
                || NativeMethods.GetAsyncKeyState(VK_RWIN) < 0;

        if (Hotkey.Ctrl && !ctrlDown)
        {
            return false;
        }

        if (Hotkey.Alt && !altDown)
        {
            return false;
        }

        if (Hotkey.Shift && !shiftDown)
        {
            return false;
        }

        if (Hotkey.Win && !winDown)
        {
            return false;
        }

        return true;
    }

    private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int message = wParam.ToInt32();
            bool isDown = message == WM_KEYDOWN || message == WM_SYSKEYDOWN;
            bool isUp = message == WM_KEYUP || message == WM_SYSKEYUP;
            if (isDown || isUp)
            {
                var info = Marshal.PtrToStructure<KbdLlHookStruct>(lParam);
                int vkCode = (int)info.VkCode;

                // 修飾キーの状態は、握りつぶす前に必ず自分で更新する。
                // これをしないとロック中の Ctrl/Alt が OS に届かず、
                // 解除キーが検知できなくなる(v1.0.2 までの不具合)。
                UpdateModifierState(vkCode, isDown);

                if (isUp)
                {
                    if (vkCode == Hotkey.Key)
                    {
                        _hotkeyKeyDown = false;
                    }

                    // ロック中のキーの keyup も握りつぶす(押下と対にする)。
                    // ただし修飾キーの keyup は OS にも通し、OS 側の状態も
                    // きちんと離す。追った状態は上で更新済み。
                    if (vkCode is VK_CONTROL or VK_LCONTROL or VK_RCONTROL
                        or VK_MENU or VK_LMENU or VK_RMENU
                        or VK_SHIFT or VK_LSHIFT or VK_RSHIFT
                        or VK_LWIN or VK_RWIN)
                    {
                        return NativeMethods.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
                    }

                    if (IsLocked && LockKeyboard)
                    {
                        return (IntPtr)1;
                    }

                    return NativeMethods.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
                }

                // keydown / syskeydown
                if (vkCode == Hotkey.Key)
                {
                    // 長押しのオートリピートでは2回目以降を無視する。
                    // しないと、少し長く押しただけでロック→解除→ロックと
                    // 切り替わり続け、「解除できない」ように見える。
                    if (_hotkeyKeyDown)
                    {
                        return (IntPtr)1;
                    }

                    if (IsHotkey(vkCode))
                    {
                        // 実際にホットキーが成立したときだけ「押下中」にする。
                        // 修飾キーが揃う前に本体キーを押してしまった場合
                        // (XがAltより一瞬早い等)にまで押下中にすると、その後
                        // 修飾キーを揃えてもオートリピートが全部無視され、
                        // 一度離して押し直さないと反応しなくなる。
                        // 成立したときだけ押下中にすれば、押し順が少し
                        // ずれても、全部そろった時点でオートリピートで成立する。
                        _hotkeyKeyDown = true;
                        HotkeyPressed?.Invoke();
                        return (IntPtr)1;
                    }
                }

                if (IsLocked && LockKeyboard)
                {
                    Stats.AddKeyboard();
                    return (IntPtr)1;
                }
            }
        }

        return NativeMethods.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
    }

    private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int message = wParam.ToInt32();
            switch (message)
            {
                case WM_MOUSEMOVE:
                    if (IsLocked)
                    {
                        // 1回の移動で数千イベント来るため、100ms ごとに1回として数える
                        DateTime now = DateTime.UtcNow;
                        if ((now - _lastMoveCounted).TotalMilliseconds >= 100)
                        {
                            _lastMoveCounted = now;
                            Stats.AddMove();
                        }

                        if (BlockMouseMovement)
                        {
                            return (IntPtr)1;
                        }
                    }

                    break;

                case WM_LBUTTONDOWN:
                case WM_RBUTTONDOWN:
                case WM_MBUTTONDOWN:
                case WM_XBUTTONDOWN:
                    if (IsLocked && LockMouseButtons)
                    {
                        Stats.AddClick();
                        return (IntPtr)1;
                    }

                    break;

                case WM_MOUSEWHEEL:
                case WM_MOUSEHWHEEL:
                    if (IsLocked && LockMouseButtons)
                    {
                        Stats.AddWheel();
                        return (IntPtr)1;
                    }

                    break;
            }
        }

        return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Uninstall();
    }
}
