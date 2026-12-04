using System;
using System.IO;

namespace KeyboardMouseLocker;

/// <summary>exe と同じフォルダの lock-notify.log に追記する。失敗してもアプリは落とさない。</summary>
public static class Logger
{
    private static readonly object Sync = new();
    private static string _logPath = Path.Combine(AppContext.BaseDirectory, "lock-notify.log");
    private static bool _enabled = true;

    public static string LogPath => _logPath;

    public static void SetPath(string path)
    {
        _logPath = path;
    }

    // ログを残すかどうかの設定。OFF のときはファイルを作らない。
    // 既にある lock-notify.log は自動では消さない。
    public static void SetEnabled(bool enabled)
    {
        _enabled = enabled;
    }

    public static void Log(string message)
    {
        if (!_enabled)
        {
            return;
        }

        try
        {
            string line = $"[{JstClock.Now:yyyy-MM-dd HH:mm:ss} JST] {message}";
            lock (Sync)
            {
                File.AppendAllText(_logPath, line + Environment.NewLine);
            }
        }
        catch
        {
            // ログ書き込み失敗でアプリを落とさない
        }
    }
}
