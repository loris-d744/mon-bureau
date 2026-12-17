using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace Nacre.Services;

/// <summary>Un haut-parleur, un casque, un micro…</summary>
public sealed record AudioDevice(string Id, string Name, bool IsDefault);

/// <summary>Une appli qui joue du son (toutes ses sessions audio regroupées), pour le mélangeur.</summary>
public sealed class AudioApp
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public string? ExePath { get; init; }
    public bool IsSystem { get; init; }
    public float Volume { get; internal set; }
    public bool Muted { get; internal set; }
    internal List<object> Sessions { get; } = new();
}

/// <summary>Sorties et entrées audio (volume, sourdine, appareil par défaut) et volume de chaque appli, via Windows Core Audio.</summary>
public static class CoreAudio
{
    public const int Output = 0, Input = 1;
    private static Guid _ctx = Guid.Empty;

    /// <summary>La sortie par défaut : volume (0 à 1), sourdine et nom. Null s'il n'y a aucune sortie.</summary>
    public static (float volume, bool muted, string name)? Read() => Read(Output);

    /// <summary>Le périphérique par défaut (sortie ou entrée) : volume, sourdine et nom.</summary>
    public static (float volume, bool muted, string name)? Read(int flow)
    {
        try
        {
            var (vol, dev) = Endpoint(flow);
            if (vol == null) return null;
            Marshal.ThrowExceptionForHR(vol.GetMasterVolumeLevelScalar(out float v));
            Marshal.ThrowExceptionForHR(vol.GetMute(out bool m));
            _names2 ??= new string?[2];
            // Le nom n'est relu que quand l'appareil change
            if (!ReferenceEquals(_nameOf?[flow], dev)) { _names2[flow] = NameOf(dev!); (_nameOf ??= new IMMDevice?[2])[flow] = dev; }
            return (v, m, _names2[flow] ?? (flow == Output ? "Sortie audio" : "Micro"));
        }
        catch { ForgetEndpoints(); return null; }
    }

    public static void SetVolume(float v) => SetVolume(Output, v);

    public static void SetVolume(int flow, float v)
    {
        try
        {
            var (vol, _) = Endpoint(flow);
            if (vol == null) return;
            vol.SetMasterVolumeLevelScalar(Math.Clamp(v, 0f, 1f), ref _ctx);
            if (v > 0) vol.SetMute(false, ref _ctx);
        }
        catch (Exception ex) { App.Log(ex); }
    }

    public static void SetMute(bool mute) => SetMute(Output, mute);

    public static void SetMute(int flow, bool mute)
    {
        try { Endpoint(flow).vol?.SetMute(mute, ref _ctx); }
        catch (Exception ex) { App.Log(ex); }
    }

    // ------------------------------------------------------------ appareils

    /// <summary>Les appareils branchés et actifs, sortie ou entrée.</summary>
    public static List<AudioDevice> Devices(int flow)
    {
        var list = new List<AudioDevice>();
        try
        {
            var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
            string? def = null;
            if (en.GetDefaultAudioEndpoint(flow, 0, out var d) == 0 && d != null && d.GetId(out var did) == 0) def = did;
            if (en.EnumAudioEndpoints(flow, 1 /* actifs */, out var all) != 0 || all == null) return list;
            all.GetCount(out uint n);
            for (uint i = 0; i < n; i++)
            {
                if (all.Item(i, out var dev) != 0 || dev == null || dev.GetId(out var id) != 0) continue;
                list.Add(new AudioDevice(id, NameOf(dev) ?? "Appareil audio", id == def));
            }
        }
        catch (Exception ex) { App.Log(ex); }
        return list;
    }

    /// <summary>Fait de cet appareil celui par défaut (pour la musique, les jeux et les appels), comme les paramètres son.</summary>
    public static bool SetDefault(string id)
    {
        try
        {
            var policy = (IPolicyConfig)new PolicyConfigCom();
            for (int role = 0; role < 3; role++) Marshal.ThrowExceptionForHR(policy.SetDefaultEndpoint(id, role));
            ForgetEndpoints();
            return true;
        }
        catch (Exception ex) { App.Log(ex); return false; }
    }

    // ------------------------------------------------------------ mélangeur

    /// <summary>Les applis qui ont du son sur la sortie par défaut, une ligne par appli.</summary>
    public static List<AudioApp> Apps()
    {
        var apps = new Dictionary<string, AudioApp>();
        try
        {
            var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
            if (en.GetDefaultAudioEndpoint(Output, 1, out var dev) != 0 || dev == null) return new();
            var iid = typeof(IAudioSessionManager2).GUID;
            if (dev.Activate(ref iid, 23, IntPtr.Zero, out object o) != 0) return new();
            var mgr = (IAudioSessionManager2)o;
            if (mgr.GetSessionEnumerator(out var sessions) != 0 || sessions == null) return new();
            sessions.GetCount(out int count);
            for (int i = 0; i < count; i++)
            {
                if (sessions.GetSession(i, out var s) != 0 || s == null) continue;
                if (s.GetState(out int state) != 0 || state == 2 /* terminée */) continue;
                bool system = s.IsSystemSoundsSession() == 0;
                s.GetProcessId(out uint pid);
                string? path = system ? null : Native.NativeMethods.GetProcessPath(pid);
                if (!system && path == null) continue; // processus disparu
                string key = system ? "system" : path!.ToLowerInvariant();
                if (!apps.TryGetValue(key, out var app))
                {
                    s.GetDisplayName(out var display);
                    app = new AudioApp { Key = key, Name = system ? "Sons système" : AppName(path!, display), ExePath = path, IsSystem = system };
                    apps[key] = app;
                }
                var vol = (ISimpleAudioVolume)s;
                vol.GetMasterVolume(out float v);
                vol.GetMute(out bool m);
                if (app.Sessions.Count == 0) { app.Volume = v; app.Muted = m; }
                else { app.Volume = Math.Max(app.Volume, v); app.Muted &= m; }
                app.Sessions.Add(vol);
            }
        }
        catch (Exception ex) { App.Log(ex); }
        // Les sons système en dernier, les autres par ordre alphabétique
        return apps.Values.OrderBy(a => a.IsSystem).ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public static void SetAppVolume(AudioApp app, float v)
    {
        v = Math.Clamp(v, 0f, 1f);
        foreach (ISimpleAudioVolume s in app.Sessions)
            try { s.SetMasterVolume(v, ref _ctx); if (v > 0) s.SetMute(false, ref _ctx); } catch { }
        app.Volume = v;
        if (v > 0) app.Muted = false;
    }

    public static void SetAppMute(AudioApp app, bool mute)
    {
        foreach (ISimpleAudioVolume s in app.Sessions)
            try { s.SetMute(mute, ref _ctx); } catch { }
        app.Muted = mute;
    }

    private static readonly Dictionary<string, string> _names = new();

    /// <summary>Le nom lisible d'une appli : la description de son exe (« Google Chrome »), sinon le nom du fichier.</summary>
    private static string AppName(string path, string? display)
    {
        if (!string.IsNullOrWhiteSpace(display) && !display.StartsWith('@')) return display;
        if (_names.TryGetValue(path, out var known)) return known;
        string name;
        try { name = FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim() ?? ""; }
        catch { name = ""; }
        if (name.Length == 0) name = Path.GetFileNameWithoutExtension(path);
        return _names[path] = name;
    }

    // ------------------------------------------------------------ COM

    // Économie : la sortie par défaut est gardée quelques secondes au lieu d'être recherchée à chaque lecture
    // (le petit dock du son lit le volume plusieurs fois par seconde). Une par fil, les objets COM y sont liés.
    [ThreadStatic] private static IMMDeviceEnumerator? _enumerator;
    [ThreadStatic] private static (IAudioEndpointVolume? vol, IMMDevice? dev, long at)[]? _endpoints;
    private const long EndpointKeepMs = 3000;

    // Le nom de chaque appareil, relu seulement quand l'appareil change
    [ThreadStatic] private static string?[]? _names2;
    [ThreadStatic] private static IMMDevice?[]? _nameOf;

    /// <summary>Oublie les sorties gardées (changement d'appareil par défaut).</summary>
    private static void ForgetEndpoints() => _endpoints = null;

    private static (IAudioEndpointVolume? vol, IMMDevice? dev) Endpoint(int flow)
    {
        _endpoints ??= new (IAudioEndpointVolume?, IMMDevice?, long)[2];
        long now = Environment.TickCount64;
        var kept = _endpoints[flow];
        if (kept.vol != null && now - kept.at < EndpointKeepMs) return (kept.vol, kept.dev);
        _endpoints[flow] = default;
        _enumerator ??= (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
        if (_enumerator.GetDefaultAudioEndpoint(flow, flow == Output ? 1 /* multimédia */ : 0 /* console */, out var dev) != 0 || dev == null) return (null, null);
        // Même appareil qu'avant : on garde l'objet du volume déjà ouvert
        if (kept.vol != null && kept.dev != null && kept.dev.GetId(out var oldId) == 0 && dev.GetId(out var newId) == 0 && oldId == newId)
        {
            _endpoints[flow] = (kept.vol, kept.dev, now);
            return (kept.vol, kept.dev);
        }
        var iid = typeof(IAudioEndpointVolume).GUID;
        if (dev.Activate(ref iid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out object o) != 0) return (null, null);
        _endpoints[flow] = ((IAudioEndpointVolume)o, dev, now);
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

    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
    private class PolicyConfigCom { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int Item(uint index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
        [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetState(out int state);
    }

    /// <summary>Interface non documentée qu'utilisent les paramètres son de Windows pour changer l'appareil par défaut.</summary>
    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPolicyConfig
    {
        [PreserveSig] int GetMixFormat(IntPtr a, IntPtr b);
        [PreserveSig] int GetDeviceFormat(IntPtr a, int b, IntPtr c);
        [PreserveSig] int ResetDeviceFormat(IntPtr a);
        [PreserveSig] int SetDeviceFormat(IntPtr a, IntPtr b, IntPtr c);
        [PreserveSig] int GetProcessingPeriod(IntPtr a, int b, IntPtr c, IntPtr d);
        [PreserveSig] int SetProcessingPeriod(IntPtr a, IntPtr b);
        [PreserveSig] int GetShareMode(IntPtr a, IntPtr b);
        [PreserveSig] int SetShareMode(IntPtr a, IntPtr b);
        [PreserveSig] int GetPropertyValue(IntPtr a, IntPtr b, IntPtr c);
        [PreserveSig] int SetPropertyValue(IntPtr a, IntPtr b, IntPtr c);
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
        [PreserveSig] int SetEndpointVisibility(IntPtr a, int b);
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

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionManager2
    {
        [PreserveSig] int GetAudioSessionControl(IntPtr guid, int flags, out IntPtr control);
        [PreserveSig] int GetSimpleAudioVolume(IntPtr guid, int flags, out IntPtr volume);
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator sessions);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetSession(int index, out IAudioSessionControl2 session);
    }

    [ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionControl2
    {
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string name);
        [PreserveSig] int SetDisplayName(IntPtr a, IntPtr b);
        [PreserveSig] int GetIconPath(IntPtr a);
        [PreserveSig] int SetIconPath(IntPtr a, IntPtr b);
        [PreserveSig] int GetGroupingParam(IntPtr a);
        [PreserveSig] int SetGroupingParam(IntPtr a, IntPtr b);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr a);
        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr a);
        [PreserveSig] int GetSessionIdentifier(IntPtr a);
        [PreserveSig] int GetSessionInstanceIdentifier(IntPtr a);
        [PreserveSig] int GetProcessId(out uint pid);
        [PreserveSig] int IsSystemSoundsSession();
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISimpleAudioVolume
    {
        [PreserveSig] int SetMasterVolume(float level, ref Guid ctx);
        [PreserveSig] int GetMasterVolume(out float level);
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
