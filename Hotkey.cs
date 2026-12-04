using System;

namespace KeyboardMouseLocker;

/// <summary>「Ctrl+Alt+X」のようなロック／解除ホットキー。修飾キー + A-Z / 0-9 / F1-F12。</summary>
public sealed class Hotkey
{
    public bool Ctrl { get; set; }
    public bool Alt { get; set; }
    public bool Shift { get; set; }
    public bool Win { get; set; }
    public int Key { get; set; }
    public string KeyName { get; set; } = "F";

    public static bool TryParse(string? text, out Hotkey hotkey, out string error)
    {
        hotkey = new Hotkey();
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(text))
        {
            error = "ホットキーが空です。";
            return false;
        }

        string[] parts = text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
        {
            error = "「Ctrl+Alt+X」のように、修飾キー＋キーを + でつないでください。";
            return false;
        }

        string keyPart = parts[^1];
        foreach (string part in parts[..^1])
        {
            switch (part.ToUpperInvariant())
            {
                case "CTRL":
                case "CONTROL":
                    hotkey.Ctrl = true;
                    break;
                case "ALT":
                    hotkey.Alt = true;
                    break;
                case "SHIFT":
                    hotkey.Shift = true;
                    break;
                case "WIN":
                case "WINDOWS":
                    hotkey.Win = true;
                    break;
                default:
                    error = $"修飾キー「{part}」には対応していません。(Ctrl / Alt / Shift / Win)";
                    return false;
            }
        }

        if (!hotkey.Ctrl && !hotkey.Alt && !hotkey.Shift && !hotkey.Win)
        {
            error = "修飾キーを1つ以上指定してください。";
            return false;
        }

        if (keyPart.Length == 1)
        {
            char c = char.ToUpperInvariant(keyPart[0]);
            if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
            {
                hotkey.Key = c;
                hotkey.KeyName = c.ToString();
                return true;
            }

            error = $"キー「{keyPart}」には対応していません。(A-Z / 0-9 / F1-F12)";
            return false;
        }

        if (keyPart.Length >= 2 && keyPart.Length <= 3
            && (keyPart[0] == 'F' || keyPart[0] == 'f')
            && int.TryParse(keyPart.AsSpan(1), out int f) && f >= 1 && f <= 12)
        {
            hotkey.Key = 0x70 + f - 1;
            hotkey.KeyName = "F" + f;
            return true;
        }

        error = $"キー「{keyPart}」には対応していません。(A-Z / 0-9 / F1-F12)";
        return false;
    }

    public override string ToString()
    {
        string s = string.Empty;
        if (Ctrl)
        {
            s += "Ctrl+";
        }

        if (Alt)
        {
            s += "Alt+";
        }

        if (Shift)
        {
            s += "Shift+";
        }

        if (Win)
        {
            s += "Win+";
        }

        return s + KeyName;
    }
}
