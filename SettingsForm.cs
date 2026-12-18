using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace KeyboardMouseLocker;

/// <summary>
/// 画像の「Keyboard Mouse Locker」風の、カード＋トグル式のモダンな設定画面。
/// Webhook URL・ロック対象・ホットキー・音・まとめ間隔・切断シャットダウンを設定する。
/// 設定は config.json に保存する。
/// </summary>
public sealed class SettingsForm : Form
{
    private static readonly Color BgColor = Color.FromArgb(0xF2, 0xF2, 0xF7);
    private static readonly Color CardBorder = Color.FromArgb(0xE5, 0xE5, 0xEA);
    private static readonly Color TextColor = Color.FromArgb(0x1C, 0x1C, 0x1E);
    private static readonly Color SubTextColor = Color.FromArgb(0x8E, 0x8E, 0x93);
    private static readonly Color Accent = Color.FromArgb(0x0A, 0x84, 0xFF);

    private readonly AppConfig _config;
    private readonly TextBox _txtWebhook = new() { Width = 444, UseSystemPasswordChar = true, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.FromArgb(0xF5, 0xF5, 0xF7) };
    private readonly CheckBox _chkShowWebhook = new() { Text = "表示する", AutoSize = true, BackColor = Color.White };
    private readonly TextBox _txtDiscord = new() { Width = 444, UseSystemPasswordChar = true, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.FromArgb(0xF5, 0xF5, 0xF7) };
    private readonly CheckBox _chkShowDiscord = new() { Text = "表示する", AutoSize = true, BackColor = Color.White };
    private readonly ToggleSwitch _tglEnableSlack = new();
    private readonly ToggleSwitch _tglEnableDiscord = new();
    private readonly ToggleSwitch _tglLockKeyboard = new();
    private readonly ToggleSwitch _tglLockMouseButtons = new();
    private readonly ToggleSwitch _tglAllowMouseMovement = new();
    private readonly ToggleSwitch _tglHidePointer = new();
    private readonly ToggleSwitch _tglHideTrayIcon = new();
    private readonly ToggleSwitch _tglPlaySound = new();
    private readonly ToggleSwitch _tglEnableLogging = new();
    private readonly ToggleSwitch _tglShowToast = new();
    private readonly ToggleSwitch _tglShutdownWifi = new();
    private readonly ToggleSwitch _tglShutdownPower = new();
    private readonly ToggleSwitch _tglShutdownTestMode = new();
    private readonly ToggleSwitch _tglDetectUsb = new();
    private readonly ToggleSwitch _tglShutdownUsb = new();
    private readonly ToggleSwitch _tglDetectDisplay = new();
    private readonly ToggleSwitch _tglShutdownDisplay = new();
    private readonly ToggleSwitch _tglDisableTouchpad = new();
    private readonly ToggleSwitch _tglAutoLock = new();
    private readonly ToggleSwitch _tglLockCommand = new();
    private readonly TextBox _txtLockCommand = new() { Width = 444, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.FromArgb(0xF5, 0xF5, 0xF7) };
    private readonly TextBox _txtUnlockCommand = new() { Width = 444, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.FromArgb(0xF5, 0xF5, 0xF7) };
    private readonly RoundedButton _btnTestLockCommand = new() { Text = "ロック時をテスト", FillColor = Color.FromArgb(0xE5, 0xE5, 0xEA), ForeColor = TextColor };
    private readonly RoundedButton _btnTestUnlockCommand = new() { Text = "解除時をテスト", FillColor = Color.FromArgb(0xE5, 0xE5, 0xEA), ForeColor = TextColor };
    private readonly TextBox _txtHotkey = new() { Width = 200, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.FromArgb(0xF5, 0xF5, 0xF7) };
    private readonly NumericUpDown _numAggregate = new() { Minimum = 1, Maximum = 60, Width = 70 };
    private readonly NumericUpDown _numVolume = new() { Minimum = 0, Maximum = 100, Width = 70 };
    private readonly NumericUpDown _numShutdownDelay = new() { Minimum = 0, Maximum = 120, Width = 70 };
    private readonly NumericUpDown _numAutoLockMinutes = new() { Minimum = 1, Maximum = 1440, Width = 70 };
    private readonly NumericUpDown _numAutoLockVolume = new() { Minimum = 0, Maximum = 100, Width = 70 };
    private readonly RoundedButton _btnTest = new() { Text = "Slackテスト送信", FillColor = Color.FromArgb(0xE5, 0xE5, 0xEA), ForeColor = TextColor };
    private readonly RoundedButton _btnTestDiscord = new() { Text = "Discordテスト送信", FillColor = Color.FromArgb(0xE5, 0xE5, 0xEA), ForeColor = TextColor };
    private readonly RoundedButton _btnSave = new() { Text = "保存", DialogResult = DialogResult.OK, FillColor = Accent, ForeColor = Color.White };
    private readonly RoundedButton _btnCancel = new() { Text = "キャンセル", DialogResult = DialogResult.Cancel, FillColor = Color.FromArgb(0xE5, 0xE5, 0xEA), ForeColor = TextColor };
    private readonly Label _lblStatus = new() { AutoSize = true, ForeColor = SubTextColor, BackColor = BgColor };

    public SettingsForm(AppConfig config)
    {
        _config = config;
        // DPI対応：この画面のレイアウトは96 DPIを基準にピクセルで組んである。
        // AutoScaleMode.Dpi + 基準96 DPIを明示することで、150%などの画面では
        // 起動時に1.5倍に拡大され、別のDPIの画面へ移動したときも
        // WM_DPICHANGEDで自動的に伸縮される。指定しないと、DPIの違う画面で
        // Windowsがビットマップを縮小表示して小さく・ぼやけて見える。
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Text = "Keyboard Mouse Locker 設定";
        // タスクバーや Alt+Tab で見分けられるよう、アプリのアイコンを付ける
        Icon = AppIcon.Load();
        Font = new Font("Segoe UI", 9F);
        BackColor = BgColor;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScroll = true;
        ClientSize = new Size(500, 760);
        AcceptButton = _btnSave;
        CancelButton = _btnCancel;

        _txtWebhook.Text = _config.SlackWebhookUrl;
        _txtDiscord.Text = _config.DiscordWebhookUrl;
        _tglEnableSlack.Checked = _config.EnableSlackNotifications;
        _tglEnableDiscord.Checked = _config.EnableDiscordNotifications;
        _tglLockKeyboard.Checked = _config.LockKeyboard;
        _tglLockMouseButtons.Checked = _config.LockMouseButtons;
        _tglAllowMouseMovement.Checked = _config.AllowMouseMovement;
        _tglHidePointer.Checked = _config.HideMousePointer;
        _tglHideTrayIcon.Checked = _config.HideTrayIconWhenLocked;
        _tglPlaySound.Checked = _config.PlaySound;
        _tglEnableLogging.Checked = _config.EnableLogging;
        _tglShowToast.Checked = _config.ShowToastNotifications;
        _tglShutdownWifi.Checked = _config.ShutdownOnWifiDisconnect;
        _tglShutdownPower.Checked = _config.ShutdownOnPowerDisconnect;
        _tglShutdownTestMode.Checked = _config.ShutdownTestMode;
        _tglDetectUsb.Checked = _config.DetectUsbDevices;
        _tglShutdownUsb.Checked = _config.ShutdownOnUsbDeviceChange;
        _tglDetectDisplay.Checked = _config.DetectDisplayChange;
        _tglShutdownDisplay.Checked = _config.ShutdownOnDisplayChange;
        _tglDisableTouchpad.Checked = _config.DisableTouchpadWhenLocked;
        _tglAutoLock.Checked = _config.EnableAutoLock;
        _tglLockCommand.Checked = _config.EnableLockCommand;
        _txtLockCommand.Text = _config.LockCommand ?? string.Empty;
        _txtUnlockCommand.Text = _config.UnlockCommand ?? string.Empty;
        _txtHotkey.Text = _config.Hotkey;
        _numAggregate.Value = _config.AggregateMinutes;
        _numVolume.Value = _config.SoundVolumePercent;
        _numShutdownDelay.Value = _config.ShutdownDelaySeconds;
        _numAutoLockMinutes.Value = _config.AutoLockIdleMinutes;
        _numAutoLockVolume.Value = _config.AutoLockSoundVolumePercent;

        int y = 16;

        var title = new Label
        {
            Text = "Keyboard Mouse Locker",
            Font = new Font("Segoe UI", 14F, FontStyle.Bold),
            ForeColor = TextColor,
            Location = new Point(16, y),
            AutoSize = true,
        };
        Controls.Add(title);
        y += 30;
        var subtitle = new Label
        {
            Text = "ロックと通知の設定",
            Font = new Font("Segoe UI", 9F),
            ForeColor = SubTextColor,
            Location = new Point(16, y),
            AutoSize = true,
        };
        Controls.Add(subtitle);
        y += 28;

        // ---- 通知 ----
        var cardNotify = CreateCard("通知", y, 300);
        int cy = 40;
        cy = AddLabel(cardNotify, "Slack Incoming Webhook URL", cy);
        _txtWebhook.Location = new Point(16, cy);
        cardNotify.Controls.Add(_txtWebhook);
        cy += 32;
        _chkShowWebhook.Location = new Point(16, cy);
        _chkShowWebhook.CheckedChanged += (_, _) => _txtWebhook.UseSystemPasswordChar = !_chkShowWebhook.Checked;
        cardNotify.Controls.Add(_chkShowWebhook);
        cy += 26;
        cy = AddToggleRow(cardNotify, "Slack通知を送る", _tglEnableSlack, cy);
        cy = AddLabel(cardNotify, "Discord Webhook URL", cy);
        _txtDiscord.Location = new Point(16, cy);
        cardNotify.Controls.Add(_txtDiscord);
        cy += 32;
        _chkShowDiscord.Location = new Point(16, cy);
        _chkShowDiscord.CheckedChanged += (_, _) => _txtDiscord.UseSystemPasswordChar = !_chkShowDiscord.Checked;
        cardNotify.Controls.Add(_chkShowDiscord);
        cy += 26;
        cy = AddToggleRow(cardNotify, "Discord通知を送る", _tglEnableDiscord, cy);
        _btnTest.Size = new Size(150, 34);
        _btnTest.Location = new Point(16, cy);
        _btnTest.Click += async (_, _) => await TestSlackAsync();
        cardNotify.Controls.Add(_btnTest);
        _btnTestDiscord.Size = new Size(170, 34);
        _btnTestDiscord.Location = new Point(176, cy);
        _btnTestDiscord.Click += async (_, _) => await TestDiscordAsync();
        cardNotify.Controls.Add(_btnTestDiscord);
        cy += 46;
        cardNotify.Height = cy + 12;
        y += cardNotify.Height + 12;

        // ---- ロック対象 ----
        var cardLock = CreateCard("ロック対象", y, 200);
        cy = 40;
        cy = AddToggleRow(cardLock, "キーボードキーをロック", _tglLockKeyboard, cy);
        cy = AddToggleRow(cardLock, "マウスキーをロック（クリック・ホイール）", _tglLockMouseButtons, cy);
        cy = AddToggleRow(cardLock, "マウスの動きを許可（検知は続ける）", _tglAllowMouseMovement, cy);
        cy = AddToggleRow(cardLock, "マウスポインタを非表示", _tglHidePointer, cy);
        cy = AddToggleRow(cardLock, "ロック中はトレイアイコンを非表示", _tglHideTrayIcon, cy);
        cy = AddToggleRow(cardLock, "ロック中にタッチパッドを無効化する（管理者権限が必要）", _tglDisableTouchpad, cy);
        cardLock.Height = cy + 12;
        y += cardLock.Height + 12;

        // ---- 音と表示 ----
        var cardSound = CreateCard("音と表示", y, 180);
        cy = 40;
        cy = AddToggleRow(cardSound, "ロック／解除時に音を鳴らす", _tglPlaySound, cy);
        cy = AddNumericRow(cardSound, "音の大きさ（%・既定40）", _numVolume, cy);
        cy = AddToggleRow(cardSound, "ログを残す（log.txt）", _tglEnableLogging, cy);
        cy = AddToggleRow(cardSound, "Windowsトースト通知を出す", _tglShowToast, cy);
        cardSound.Height = cy + 12;
        y += cardSound.Height + 12;

        // ---- ショートカット ----
        var cardHotkey = CreateCard("ショートカット", y, 110);
        cy = 40;
        cy = AddLabel(cardHotkey, "ロック／解除ホットキー（例: Ctrl+Alt+X）", cy);
        _txtHotkey.Location = new Point(16, cy);
        cardHotkey.Controls.Add(_txtHotkey);
        cy += 36;
        cardHotkey.Height = cy + 12;
        y += cardHotkey.Height + 12;

        // ---- まとめ通知 ----
        var cardAggregate = CreateCard("まとめ通知", y, 90);
        cy = 40;
        cy = AddNumericRow(cardAggregate, "まとめ通知の間隔（分）", _numAggregate, cy);
        cardAggregate.Height = cy + 12;
        y += cardAggregate.Height + 12;

        // ---- 切断でシャットダウン ----
        var cardShutdown = CreateCard("ロック中の切断でシャットダウン（既定OFF）", y, 200);
        cy = 40;
        cy = AddToggleRow(cardShutdown, "Wi-Fiが切れたらシャットダウンする", _tglShutdownWifi, cy);
        cy = AddToggleRow(cardShutdown, "充電器が外れたらシャットダウンする", _tglShutdownPower, cy);
        cy = AddToggleRow(cardShutdown, "動作確認モード（通知だけ送る）", _tglShutdownTestMode, cy);
        cy = AddNumericRow(cardShutdown, "切断からの猶予（秒・既定10）", _numShutdownDelay, cy);
        cardShutdown.Height = cy + 12;
        y += cardShutdown.Height + 12;

        // ---- 盗難検知（ロック中） ----
        var cardTheft = CreateCard("盗難検知（ロック中・既定OFF）", y, 200);
        cy = 40;
        cy = AddToggleRow(cardTheft, "USB機器の抜き差しを検知する", _tglDetectUsb, cy);
        cy = AddToggleRow(cardTheft, "USB機器の抜き差しでシャットダウンする", _tglShutdownUsb, cy);
        cy = AddToggleRow(cardTheft, "外部モニターの抜き差しを検知する", _tglDetectDisplay, cy);
        cy = AddToggleRow(cardTheft, "外部モニターの抜き差しでシャットダウンする", _tglShutdownDisplay, cy);
        cardTheft.Height = cy + 12;
        y += cardTheft.Height + 12;

        // ---- 自動ロック ----
        var cardAutoLock = CreateCard("自動ロック", y, 200);
        cy = 40;
        cy = AddToggleRow(cardAutoLock, "無操作が続いたら自動でロックする", _tglAutoLock, cy);
        cy = AddNumericRow(cardAutoLock, "無操作時間（分・既定60）", _numAutoLockMinutes, cy);
        cy = AddNumericRow(cardAutoLock, "自動ロック時の音量（%・既定20）", _numAutoLockVolume, cy);
        cardAutoLock.Height = cy + 12;
        y += cardAutoLock.Height + 12;

        // ---- ロック／解除時のコマンド ----
        var cardCommand = CreateCard("ロック／解除時のコマンド", y, 200);
        cy = 40;
        cy = AddToggleRow(cardCommand, "ロック／解除時にコマンドを実行する", _tglLockCommand, cy);
        cy = AddLabel(cardCommand, "ロック時に実行するコマンド（空欄なら実行しない）", cy);
        _txtLockCommand.Location = new Point(16, cy);
        cardCommand.Controls.Add(_txtLockCommand);
        cy += 32;
        cy = AddLabel(cardCommand, "解除時に実行するコマンド（空欄なら実行しない）", cy);
        _txtUnlockCommand.Location = new Point(16, cy);
        cardCommand.Controls.Add(_txtUnlockCommand);
        cy += 32;
        _btnTestLockCommand.Size = new Size(150, 34);
        _btnTestLockCommand.Location = new Point(16, cy);
        _btnTestLockCommand.Click += async (_, _) =>
            await TestCommandAsync(_txtLockCommand, _btnTestLockCommand, "ロック時");
        cardCommand.Controls.Add(_btnTestLockCommand);
        _btnTestUnlockCommand.Size = new Size(150, 34);
        _btnTestUnlockCommand.Location = new Point(176, cy);
        _btnTestUnlockCommand.Click += async (_, _) =>
            await TestCommandAsync(_txtUnlockCommand, _btnTestUnlockCommand, "解除時");
        cardCommand.Controls.Add(_btnTestUnlockCommand);
        cy += 46;
        cardCommand.Height = cy + 12;
        y += cardCommand.Height + 12;

        // ---- 保存 / キャンセル ----
        _btnSave.Size = new Size(120, 38);
        _btnSave.Location = new Point(240, y);
        _btnSave.Click += Save_Click;
        Controls.Add(_btnSave);
        _btnCancel.Size = new Size(110, 38);
        _btnCancel.Location = new Point(370, y);
        Controls.Add(_btnCancel);
        y += 48;

        _lblStatus.Location = new Point(16, y);
        Controls.Add(_lblStatus);
    }

    private RoundedPanel CreateCard(string title, int y, int height)
    {
        var card = new RoundedPanel
        {
            Location = new Point(12, y),
            Size = new Size(476, height),
        };
        var label = new Label
        {
            Text = title,
            Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
            ForeColor = TextColor,
            BackColor = Color.White,
            Location = new Point(16, 12),
            AutoSize = true,
        };
        card.Controls.Add(label);
        Controls.Add(card);
        return card;
    }

    private static int AddLabel(Panel card, string text, int y)
    {
        var label = new Label
        {
            Text = text,
            Font = new Font("Segoe UI", 9F),
            ForeColor = SubTextColor,
            BackColor = Color.White,
            Location = new Point(16, y),
            AutoSize = true,
        };
        card.Controls.Add(label);
        return y + 18;
    }

    private static int AddToggleRow(Panel card, string text, ToggleSwitch toggle, int y)
    {
        var label = new Label
        {
            Text = text,
            Font = new Font("Segoe UI", 9F),
            ForeColor = TextColor,
            BackColor = Color.White,
            Location = new Point(16, y + 5),
            AutoSize = true,
        };
        card.Controls.Add(label);
        toggle.Location = new Point(card.Width - 16 - toggle.Width, y);
        card.Controls.Add(toggle);
        return y + 32;
    }

    private static int AddNumericRow(Panel card, string text, NumericUpDown num, int y)
    {
        var label = new Label
        {
            Text = text,
            Font = new Font("Segoe UI", 9F),
            ForeColor = TextColor,
            BackColor = Color.White,
            Location = new Point(16, y + 4),
            AutoSize = true,
        };
        card.Controls.Add(label);
        num.Location = new Point(card.Width - 16 - num.Width, y);
        card.Controls.Add(num);
        return y + 32;
    }

    private static GraphicsPath RoundedRect(Rectangle rect, int radius)
    {
        var path = new GraphicsPath();
        int d = radius * 2;
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    // 角丸の半径を今の画面のDPIに合わせる。96 DPI基準の値を渡す。
    // DPIが変わるとコントロールの大きさは自動で伸縮されるが、
    // 描画で使う半径は固定値のままだと相対的に小さくなるため。
    private static int DpiRadius(Control control, int baseRadius)
    {
        return (int)Math.Round(baseRadius * control.DeviceDpi / 96.0);
    }

    // 角丸の白いカード
    private sealed class RoundedPanel : Panel
    {
        public RoundedPanel()
        {
            DoubleBuffered = true;
            BackColor = Color.White;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using var path = RoundedRect(rect, DpiRadius(this, 14));
            using var brush = new SolidBrush(BackColor);
            e.Graphics.FillPath(brush, path);
            using var pen = new Pen(CardBorder);
            e.Graphics.DrawPath(pen, path);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Width > 0 && Height > 0)
            {
                using var path = RoundedRect(new Rectangle(0, 0, Width, Height), DpiRadius(this, 14));
                Region = new Region(path);
            }
        }
    }

    // 画像のような丸いスイッチ。青＝ON、グレー＝OFF。
    private sealed class ToggleSwitch : Control
    {
        private bool _checked;

        public bool Checked
        {
            get => _checked;
            set
            {
                if (_checked != value)
                {
                    _checked = value;
                    Invalidate();
                }
            }
        }

        public event EventHandler? CheckedChanged;

        public ToggleSwitch()
        {
            Size = new Size(52, 28);
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            // 四隅を切り取って丸いスイッチの形だけにする。
            // Region を付けないと、塗っていない四隅が黒く残る。
            if (Width > 0 && Height > 0)
            {
                using var path = RoundedRect(new Rectangle(2, 2, Width - 4, Height - 4), (Height - 4) / 2);
                Region = new Region(path);
            }
        }

        protected override void OnClick(EventArgs e)
        {
            Checked = !Checked;
            CheckedChanged?.Invoke(this, EventArgs.Empty);
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var track = new Rectangle(2, 2, Width - 4, Height - 4);
            using var path = RoundedRect(track, (Height - 4) / 2);
            Color trackColor = _checked ? Accent : Color.FromArgb(0xD1, 0xD1, 0xD6);
            using var brush = new SolidBrush(trackColor);
            e.Graphics.FillPath(brush, path);
            int knobSize = Height - 8;
            int knobX = _checked ? Width - 2 - knobSize - 2 : 4;
            using var knobBrush = new SolidBrush(Color.White);
            e.Graphics.FillEllipse(knobBrush, new Rectangle(knobX, 4, knobSize, knobSize));
        }
    }

    // 角丸ボタン
    private sealed class RoundedButton : Button
    {
        public Color FillColor { get; set; } = Accent;

        public RoundedButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            // 四隅を切り取って角丸の形だけにする。
            // Region を付けないと、OnPaint で塗っていない四隅が
            // 黒く残る(ボタンは四角いウィンドウのため)。
            if (Width > 0 && Height > 0)
            {
                using var path = RoundedRect(new Rectangle(0, 0, Width, Height), DpiRadius(this, 10));
                Region = new Region(path);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using var path = RoundedRect(rect, DpiRadius(this, 10));
            Color fill = Enabled ? FillColor : Color.FromArgb(0xC7, 0xC7, 0xCC);
            using var brush = new SolidBrush(fill);
            e.Graphics.FillPath(brush, path);
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    private static bool CheckWebhookUrl(string url, string label, out string error)
    {
        error = string.Empty;
        if (url.Length == 0)
        {
            return true;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || uri.Scheme != "https")
        {
            error = $"{label}は https:// から始まるURLを入力してください。";
            return false;
        }

        return true;
    }

    private void Save_Click(object? sender, EventArgs e)
    {
        if (!Hotkey.TryParse(_txtHotkey.Text, out _, out string error))
        {
            MessageBox.Show("ホットキーが正しくありません。\n" + error,
                "Keyboard Mouse Locker", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            DialogResult = DialogResult.None;
            return;
        }

        string slackUrl = _txtWebhook.Text.Trim();
        if (!CheckWebhookUrl(slackUrl, "Slack Webhook URL", out error))
        {
            MessageBox.Show(error, "Keyboard Mouse Locker", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            DialogResult = DialogResult.None;
            return;
        }

        if (slackUrl.Length > 0 && !new Uri(slackUrl).Host.EndsWith("hooks.slack.com", StringComparison.OrdinalIgnoreCase))
        {
            DialogResult result = MessageBox.Show(
                "SlackのWebhook URLは通常 hooks.slack.com です。\nこのURLで保存しますか？",
                "Keyboard Mouse Locker", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (result == DialogResult.No)
            {
                DialogResult = DialogResult.None;
                return;
            }
        }

        string discordUrl = _txtDiscord.Text.Trim();
        if (discordUrl.Length > 0)
        {
            if (!Uri.TryCreate(discordUrl, UriKind.Absolute, out Uri? uri) || uri.Scheme != "https"
                || (!uri.Host.EndsWith("discord.com", StringComparison.OrdinalIgnoreCase)
                    && !uri.Host.EndsWith("discordapp.com", StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show("Discord Webhook URLは https://discord.com/api/webhooks/... の形で入力してください。",
                    "Keyboard Mouse Locker", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                DialogResult = DialogResult.None;
                return;
            }
        }

        _config.SlackWebhookUrl = slackUrl;
        _config.DiscordWebhookUrl = discordUrl;
        _config.EnableSlackNotifications = _tglEnableSlack.Checked;
        _config.EnableDiscordNotifications = _tglEnableDiscord.Checked;
        _config.LockKeyboard = _tglLockKeyboard.Checked;
        _config.LockMouseButtons = _tglLockMouseButtons.Checked;
        _config.AllowMouseMovement = _tglAllowMouseMovement.Checked;
        _config.HideMousePointer = _tglHidePointer.Checked;
        _config.HideTrayIconWhenLocked = _tglHideTrayIcon.Checked;
        _config.PlaySound = _tglPlaySound.Checked;
        _config.EnableLogging = _tglEnableLogging.Checked;
        _config.ShowToastNotifications = _tglShowToast.Checked;
        _config.ShutdownOnWifiDisconnect = _tglShutdownWifi.Checked;
        _config.ShutdownOnPowerDisconnect = _tglShutdownPower.Checked;
        _config.ShutdownTestMode = _tglShutdownTestMode.Checked;
        _config.DetectUsbDevices = _tglDetectUsb.Checked;
        _config.ShutdownOnUsbDeviceChange = _tglShutdownUsb.Checked;
        _config.DetectDisplayChange = _tglDetectDisplay.Checked;
        _config.ShutdownOnDisplayChange = _tglShutdownDisplay.Checked;
        _config.DisableTouchpadWhenLocked = _tglDisableTouchpad.Checked;
        _config.EnableAutoLock = _tglAutoLock.Checked;
        _config.EnableLockCommand = _tglLockCommand.Checked;
        _config.LockCommand = _txtLockCommand.Text.Trim();
        _config.UnlockCommand = _txtUnlockCommand.Text.Trim();
        _config.Hotkey = _txtHotkey.Text.Trim();
        _config.AggregateMinutes = (int)_numAggregate.Value;
        _config.SoundVolumePercent = (int)_numVolume.Value;
        _config.ShutdownDelaySeconds = (int)_numShutdownDelay.Value;
        _config.AutoLockIdleMinutes = (int)_numAutoLockMinutes.Value;
        _config.AutoLockSoundVolumePercent = (int)_numAutoLockVolume.Value;
    }

    private async Task TestSlackAsync()
    {
        _btnTest.Enabled = false;
        _lblStatus.Text = "テスト送信中...";
        try
        {
            var notifier = new SlackNotifier(_txtWebhook.Text.Trim());
            var (ok, detail) = await notifier.SendAsync(
                $"🧪 Keyboard Mouse Locker テスト通知です\n" +
                $"{JstClock.TimeText}");
            _lblStatus.Text = ok
                ? $"Slackテスト送信に成功しました（{detail}）"
                : $"Slackテスト送信に失敗しました（{detail}）";
            Logger.Log(_lblStatus.Text);
            MessageBox.Show(_lblStatus.Text, "Keyboard Mouse Locker", MessageBoxButtons.OK,
                ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }
        finally
        {
            _btnTest.Enabled = true;
        }
    }

    private async Task TestDiscordAsync()
    {
        _btnTestDiscord.Enabled = false;
        _lblStatus.Text = "テスト送信中...";
        try
        {
            var notifier = new DiscordNotifier(_txtDiscord.Text.Trim());
            var (ok, detail) = await notifier.SendAsync(
                $"🧪 Keyboard Mouse Locker テスト通知です\n" +
                $"{JstClock.TimeText}");
            _lblStatus.Text = ok
                ? $"Discordテスト送信に成功しました（{detail}）"
                : $"Discordテスト送信に失敗しました（{detail}）";
            Logger.Log(_lblStatus.Text);
            MessageBox.Show(_lblStatus.Text, "Keyboard Mouse Locker", MessageBoxButtons.OK,
                ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }
        finally
        {
            _btnTestDiscord.Enabled = true;
        }
    }

    // 入力中のコマンドをその場で実際に実行して確かめる。
    // 保存前でも、トグルが OFF でも、テストとして実行する。
    private async Task TestCommandAsync(TextBox textBox, RoundedButton button, string timing)
    {
        string command = textBox.Text.Trim();
        if (command.Length == 0)
        {
            MessageBox.Show($"{timing}コマンドが入力されていません。",
                "Keyboard Mouse Locker", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        button.Enabled = false;
        _lblStatus.Text = $"{timing}コマンドを実行中...";
        try
        {
            string result = await MainForm.RunCommandAsync(command, timeoutSeconds: 10);
            _lblStatus.Text = $"{timing}コマンド: {result}";
            Logger.Log(_lblStatus.Text);
            MessageBox.Show(_lblStatus.Text, "Keyboard Mouse Locker", MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        finally
        {
            button.Enabled = true;
        }
    }
}
