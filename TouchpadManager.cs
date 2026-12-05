using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.Json;

namespace KeyboardMouseLocker;

/// <summary>
/// タッチパッドのデバイスを無効化/有効化する(SetupAPI)。
///
/// 精密タッチパッドの2本指スクロールは、Edge/Chrome などが
/// Direct Manipulation で処理するため、低レベルフック(WH_MOUSE_LL)
/// には届かず、フックだけでは止められないことがある。デバイス自体を
/// 無効化すれば、どの経路の入力も止まる。
///
/// 管理者権限が必要。無効化したデバイスはロック解除・終了時に必ず戻す。
/// アプリが落ちて戻せなかった場合に備え、無効化したデバイスの一覧を
/// touchpad-disabled.json に残し、次回起動時に戻す。
/// </summary>
public static class TouchpadManager
{
    private static readonly Guid HidClassGuid = new("745A17A0-74D3-11D0-B6FE-00A0C90F57DA");
    private static readonly Guid MouseClassGuid = new("4D36E96F-E325-11CE-BFC1-08002BE10318");

    private const uint DIGCF_PRESENT = 0x00000002;
    private const uint DIF_PROPERTYCHANGE = 0x12;
    private const uint DICS_ENABLE = 1;
    private const uint DICS_DISABLE = 2;
    private const uint DICS_FLAG_CONFIGSPECIFIC = 2;
    private const uint SPDRP_DEVICEDESC = 0;
    private const uint SPDRP_HARDWAREID = 1;
    private const uint SPDRP_FRIENDLYNAME = 13;
    private static readonly IntPtr InvalidHandle = new(-1);

    [StructLayout(LayoutKind.Sequential)]
    private struct SpDevinfoData
    {
        public int CbSize;
        public Guid ClassGuid;
        public uint DevInst;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SpClassinstallHeader
    {
        public int CbSize;
        public uint InstallFunction;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SpPropchangeParams
    {
        public SpClassinstallHeader Header;
        public uint StateChange;
        public uint Scope;
        public uint HwProfile;
    }

    // v1.0.1 の教訓と同じく DllImport(CharSet.Unicode) を使う。
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, string? enumerator, IntPtr hwndParent, uint flags);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiEnumDeviceInfo(IntPtr deviceInfoSet, uint memberIndex, ref SpDevinfoData deviceInfoData);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiGetDeviceRegistryProperty(IntPtr deviceInfoSet, ref SpDevinfoData deviceInfoData, uint property, out uint propertyRegDataType, byte[] propertyBuffer, uint propertyBufferSize, out uint requiredSize);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiGetDeviceInstanceId(IntPtr deviceInfoSet, ref SpDevinfoData deviceInfoData, StringBuilder deviceInstanceId, int deviceInstanceIdSize, out int requiredSize);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiSetClassInstallParams(IntPtr deviceInfoSet, ref SpDevinfoData deviceInfoData, ref SpPropchangeParams classInstallParams, int classInstallParamsSize);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiCallClassInstaller(uint installFunction, IntPtr deviceInfoSet, ref SpDevinfoData deviceInfoData);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

    public static bool IsAdministrator
    {
        get
        {
            try
            {
                using var identity = WindowsIdentity.GetCurrent();
                return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }
    }

    private static string FailsafePath => Path.Combine(AppContext.BaseDirectory, "touchpad-disabled.json");

    private static string? GetStringProperty(IntPtr hDevInfo, ref SpDevinfoData devInfo, uint property)
    {
        byte[] buffer = new byte[4096];
        if (!SetupDiGetDeviceRegistryProperty(hDevInfo, ref devInfo, property, out _, buffer, (uint)buffer.Length, out uint required))
        {
            return null;
        }

        int length = (int)Math.Min(required, (uint)buffer.Length);
        string text = Encoding.Unicode.GetString(buffer, 0, length);
        int nul = text.IndexOf('\0');
        return nul >= 0 ? text[..nul] : text;
    }

    private static string[] GetMultiStringProperty(IntPtr hDevInfo, ref SpDevinfoData devInfo, uint property)
    {
        byte[] buffer = new byte[8192];
        if (!SetupDiGetDeviceRegistryProperty(hDevInfo, ref devInfo, property, out _, buffer, (uint)buffer.Length, out uint required))
        {
            return Array.Empty<string>();
        }

        int length = (int)Math.Min(required, (uint)buffer.Length);
        string text = Encoding.Unicode.GetString(buffer, 0, length);
        return text.Split('\0', StringSplitOptions.RemoveEmptyEntries);
    }

    private static bool IsTouchpad(string? name, string[] hardwareIds)
    {
        if (!string.IsNullOrEmpty(name) && name.Contains("touch", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        foreach (string id in hardwareIds)
        {
            // PS/2 接続のタッチパッド。名前は「PS/2 Compatible Mouse」になる。
            if (id.Contains("PNP0F03", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static List<(string InstanceId, string Name)> FindTouchpads()
    {
        var found = new List<(string, string)>();
        foreach (Guid classGuid in new[] { HidClassGuid, MouseClassGuid })
        {
            Guid guid = classGuid;
            IntPtr hDevInfo = SetupDiGetClassDevs(ref guid, null, IntPtr.Zero, DIGCF_PRESENT);
            if (hDevInfo == InvalidHandle)
            {
                continue;
            }

            try
            {
                uint index = 0;
                while (true)
                {
                    var devInfo = new SpDevinfoData { CbSize = Marshal.SizeOf<SpDevinfoData>() };
                    if (!SetupDiEnumDeviceInfo(hDevInfo, index++, ref devInfo))
                    {
                        break;
                    }

                    string? name = GetStringProperty(hDevInfo, ref devInfo, SPDRP_FRIENDLYNAME)
                        ?? GetStringProperty(hDevInfo, ref devInfo, SPDRP_DEVICEDESC);
                    string[] hardwareIds = GetMultiStringProperty(hDevInfo, ref devInfo, SPDRP_HARDWAREID);
                    if (!IsTouchpad(name, hardwareIds))
                    {
                        continue;
                    }

                    var sb = new StringBuilder(256);
                    if (!SetupDiGetDeviceInstanceId(hDevInfo, ref devInfo, sb, sb.Capacity, out _))
                    {
                        continue;
                    }

                    found.Add((sb.ToString(), name ?? "(名前なし)"));
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(hDevInfo);
            }
        }

        return found;
    }

    private static bool SetDeviceEnabled(string instanceId, bool enable)
    {
        foreach (Guid classGuid in new[] { HidClassGuid, MouseClassGuid })
        {
            Guid guid = classGuid;
            IntPtr hDevInfo = SetupDiGetClassDevs(ref guid, null, IntPtr.Zero, DIGCF_PRESENT);
            if (hDevInfo == InvalidHandle)
            {
                continue;
            }

            try
            {
                uint index = 0;
                while (true)
                {
                    var devInfo = new SpDevinfoData { CbSize = Marshal.SizeOf<SpDevinfoData>() };
                    if (!SetupDiEnumDeviceInfo(hDevInfo, index++, ref devInfo))
                    {
                        break;
                    }

                    var sb = new StringBuilder(256);
                    if (!SetupDiGetDeviceInstanceId(hDevInfo, ref devInfo, sb, sb.Capacity, out _)
                        || !string.Equals(sb.ToString(), instanceId, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var param = new SpPropchangeParams
                    {
                        Header = new SpClassinstallHeader
                        {
                            CbSize = Marshal.SizeOf<SpClassinstallHeader>(),
                            InstallFunction = DIF_PROPERTYCHANGE,
                        },
                        StateChange = enable ? DICS_ENABLE : DICS_DISABLE,
                        Scope = DICS_FLAG_CONFIGSPECIFIC,
                        HwProfile = 0,
                    };
                    if (!SetupDiSetClassInstallParams(hDevInfo, ref devInfo, ref param, Marshal.SizeOf(param)))
                    {
                        return false;
                    }

                    return SetupDiCallClassInstaller(DIF_PROPERTYCHANGE, hDevInfo, ref devInfo);
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(hDevInfo);
            }
        }

        return false;
    }

    /// <summary>タッチパッドを無効化する。成功したデバイスのインスタンスIDを返す。</summary>
    public static List<string> DisableTouchpads()
    {
        var disabled = new List<string>();
        if (!IsAdministrator)
        {
            Logger.Log("タッチパッドの無効化には管理者権限が必要です。管理者として実行してください。");
            return disabled;
        }

        foreach (var (instanceId, name) in FindTouchpads())
        {
            if (SetDeviceEnabled(instanceId, enable: false))
            {
                disabled.Add(instanceId);
                Logger.Log($"タッチパッドを無効化しました: {name}");
            }
            else
            {
                Logger.Log($"タッチパッドの無効化に失敗しました: {name}");
            }
        }

        if (disabled.Count == 0)
        {
            Logger.Log("無効化できるタッチパッドが見つかりませんでした。");
        }
        else
        {
            SaveFailsafe(disabled);
        }

        return disabled;
    }

    public static void EnableTouchpads(IEnumerable<string> instanceIds)
    {
        bool allOk = true;
        bool any = false;
        foreach (string instanceId in instanceIds)
        {
            any = true;
            if (SetDeviceEnabled(instanceId, enable: true))
            {
                Logger.Log($"タッチパッドを有効化しました: {instanceId}");
            }
            else
            {
                allOk = false;
                Logger.Log($"タッチパッドの有効化に失敗しました: {instanceId}");
            }
        }

        // 全部戻せたときだけフェイルセーフを消す。失敗が残っている場合は
        // 次回起動時にまた戻すのを試す。
        if (any && allOk)
        {
            ClearFailsafe();
        }
    }

    private static void SaveFailsafe(List<string> instanceIds)
    {
        try
        {
            File.WriteAllText(FailsafePath, JsonSerializer.Serialize(instanceIds));
        }
        catch
        {
            // フェイルセーフが書けなくても無効化自体は続ける
        }
    }

    private static void ClearFailsafe()
    {
        try
        {
            if (File.Exists(FailsafePath))
            {
                File.Delete(FailsafePath);
            }
        }
        catch
        {
        }
    }

    /// <summary>前回アプリが落ちてタッチパッドが無効化されたままの場合に戻す。起動時に呼ぶ。</summary>
    public static void RecoverOnStartup()
    {
        try
        {
            if (!File.Exists(FailsafePath))
            {
                return;
            }

            string json = File.ReadAllText(FailsafePath);
            var ids = JsonSerializer.Deserialize<List<string>>(json);
            if (ids is null || ids.Count == 0)
            {
                ClearFailsafe();
                return;
            }

            Logger.Log("前回タッチパッドが無効化されたままだったため、有効化します。");
            EnableTouchpads(ids);
        }
        catch (Exception ex)
        {
            Logger.Log("タッチパッドの復旧に失敗しました: " + ex.Message);
        }
    }
}
