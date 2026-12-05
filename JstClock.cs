using System;

namespace KeyboardMouseLocker;

/// <summary>日本時間 (JST) を返す。Windows では "Tokyo Standard Time"、それ以外では "Asia/Tokyo" を使う。</summary>
public static class JstClock
{
    private static TimeZoneInfo? _timeZone;

    public static DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZone);

    // 通知用の時刻表記。年月日や「時刻:」は付けず、時と分だけ。
    // 例: 「13時58分」
    public static string TimeText => Now.ToString("HH時mm分");

    public static TimeZoneInfo TimeZone
    {
        get
        {
            if (_timeZone is not null)
            {
                return _timeZone;
            }

            foreach (string id in new[] { "Tokyo Standard Time", "Asia/Tokyo" })
            {
                try
                {
                    _timeZone = TimeZoneInfo.FindSystemTimeZoneById(id);
                    return _timeZone;
                }
                catch (TimeZoneNotFoundException)
                {
                }
                catch (InvalidTimeZoneException)
                {
                }
            }

            _timeZone = TimeZoneInfo.Local;
            return _timeZone;
        }
    }
}
