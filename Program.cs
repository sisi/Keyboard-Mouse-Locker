using System;
using System.Drawing;
using System.Windows.Forms;

namespace KeyboardMouseLocker;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

/// <summary>
/// アプリのアイコン。exe に埋め込んだアイコン(ApplicationIcon)を
/// 実行ファイルから取り出して、設定画面などのウィンドウにも使う。
/// 呼び出すたびに新しい Icon を返すので、受け取った側が所有する。
/// </summary>
internal static class AppIcon
{
    public static Icon? Load()
    {
        try
        {
            return Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        }
        catch
        {
            // アイコンが取れなくても動作には影響させない(既定アイコンになる)
            return null;
        }
    }
}
