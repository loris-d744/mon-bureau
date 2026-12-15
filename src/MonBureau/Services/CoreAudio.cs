using System.Runtime.InteropServices;

namespace MonBureau.Services;

/// <summary>Volume et sourdine de la sortie audio par défaut (haut-parleurs, casque…), via Windows Core Audio.</summary>
public static class CoreAudio
{
    private static Guid _ctx = Guid.Empty;

    /// <summary>La sortie par défaut : volume (0 à 1), sourdine et nom. Null s'il n'y a aucune sortie.</summary>
    public static (float volume, bool muted, string name)? Read()
    {
        try
        {
            var (vol, dev) = Endpoint();
            if (vol == null) return null;
            Marshal.ThrowExceptionForHR(vol.GetMasterVolumeLevelScalar(out float v));
            Marshal.ThrowExceptionForHR(vol.GetMute(out bool m));
            return (v, m, NameOf(dev!) ?? "Sortie audio");
        }
        catch { return null; }
    }

    public static void SetVolume(float v)
    {
        try
        {
            var (vol, _) = Endpoint();
            if (vol == null) return;
            vol.SetMasterVolumeLevelScalar(Math.Clamp(v, 0f, 1f), ref _ctx);
            if (v > 0) vol.SetMute(false, ref _ctx);
        }
        catch (Exception ex) { App.Log(ex); }
    }

    public static void SetMute(bool mute)
    {
        try { Endpoint().vol?.SetMute(mute, ref _ctx); }
        catch (Exception ex) { App.Log(ex); }
    }

    // ------------------------------------------------------------ COM

    private static (IAudioEndpointVolume? vol, IMMDevice? dev) Endpoint()
    {
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
        if (enumerator.GetDefaultAudioEndpoint(0 /* sortie */, 1 /* multimédia */, out var dev) != 0 || dev == null) return (null, null);
        var iid = typeof(IAudioEndpointVolume).GUID;
        if (dev.Activate(ref iid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out object o) != 0) return (null, null);
        return ((IAudioEndpointVolume)o, dev);
    }

    private static string? NameOf(IMMDevice dev)
    {
        if (dev.OpenPropertyStore(0 /* lecture */, out var store) != 0 || store == null) return null;
        var key = new PropertyKey { fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), pid = 14 }; // nom convivial
        if (store.GetValue(ref key, out var pv) != 0) return null;
        try { return pv.vt == 31 /* VT_LPWSTR */ ? Marshal.PtrToStringUni(pv.pointer) : null; }
        finally { PropVariantClear(ref pv); }
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumeratorCom { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
        [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore store);
    }

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index, out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr notify);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr notify);
        [PreserveSig] int GetChannelCount(out uint count);
        [PreserveSig] int SetMasterVolumeLevel(float level, ref Guid ctx);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid ctx);
        [PreserveSig] int GetMasterVolumeLevel(out float level);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(uint channel, float level, ref Guid ctx);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid ctx);
        [PreserveSig] int GetChannelVolumeLevel(uint channel, out float level);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey { public Guid fmtid; public int pid; }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct PropVariant
    {
        [FieldOffset(0)] public ushort vt;
        [FieldOffset(8)] public IntPtr pointer;
    }

    [DllImport("ole32.dll")] private static extern int PropVariantClear(ref PropVariant pv);
}
