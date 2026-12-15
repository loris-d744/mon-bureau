using System.Collections.ObjectModel;
using System.Windows.Input;
using ManagedShell;
using ManagedShell.WindowsTray;
using MsNotifyIcon = ManagedShell.WindowsTray.NotifyIcon;

namespace MonBureau.Services;

/// <summary>
/// Zone de notification (icônes près de l'heure : Discord, Steam…), grâce à ManagedShell.
/// Les applis y déclarent leurs icônes comme avec la barre Windows, avec leurs vrais clics et menus.
/// </summary>
public sealed class TrayHost : IDisposable
{
    private ShellManager? _shell;

    /// <summary>Icônes affichées dans le menu (sans réseau / son / batterie, déjà dans la barre).</summary>
    public ObservableCollection<MsNotifyIcon> Icons { get; } = new();

    private static readonly HashSet<Guid> SystemIcons = new[]
    {
        NotificationArea.NETWORK_GUID, NotificationArea.VOLUME_GUID, NotificationArea.POWER_GUID,
        NotificationArea.MICROPHONE_GUID, NotificationArea.LOCATION_GUID, NotificationArea.MEETNOW_GUID,
    }.Select(g => Guid.Parse(g)).ToHashSet();

    public bool Started => _shell != null;

    public void Start()
    {
        if (_shell != null) return;
        try
        {
            var cfg = ShellManager.DefaultShellConfig;
            cfg.EnableTasksService = false;
            cfg.AutoStartTasksService = false;
            cfg.EnableTrayService = true;
            cfg.AutoStartTrayService = true;
            cfg.PinnedNotifyIcons = Array.Empty<string>();
            _shell = new ShellManager(cfg);
            var all = _shell.NotificationArea.TrayIcons;
            all.CollectionChanged += (_, _) => Sync();
            Sync();
        }
        catch (Exception ex)
        {
            App.Log(ex);
            _shell = null;
        }
    }

    private void Sync()
    {
        var all = _shell?.NotificationArea.TrayIcons;
        if (all == null) return;
        var wanted = all.Where(i => !SystemIcons.Contains(i.GUID)).ToList();
        foreach (var gone in Icons.Except(wanted).ToList()) Icons.Remove(gone);
        foreach (var i in wanted)
        {
            if (Icons.Contains(i)) continue;
            i.PropertyChanged -= OnIconChanged;
            i.PropertyChanged += OnIconChanged;
            Icons.Add(i);
        }
    }

    private void OnIconChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MsNotifyIcon.IsHidden)) App.Current.Dispatcher.BeginInvoke(Sync);
    }

    // ------------------------------------------------------------ souris : on transmet à l'appli

    private static uint CursorParam()
    {
        Native.NativeMethods.GetCursorPos(out var p);
        return (uint)((p.Y << 16) | (p.X & 0xFFFF));
    }

    private static int DoubleClickTime => (int)Native.NativeMethods.GetDoubleClickTime();

    /// <summary>Position de l'icône à l'écran (en pixels) : l'appli s'en sert pour placer son menu.</summary>
    public static void SetPlacement(MsNotifyIcon icon, System.Windows.Rect screen)
    {
        icon.Placement = new ManagedShell.Interop.NativeMethods.Rect
        {
            Left = (int)screen.Left, Top = (int)screen.Top, Right = (int)screen.Right, Bottom = (int)screen.Bottom,
        };
    }

    public static void MouseEnter(MsNotifyIcon icon) => Try(() => icon.IconMouseEnter(CursorParam()));
    public static void MouseLeave(MsNotifyIcon icon) => Try(() => icon.IconMouseLeave(CursorParam()));
    public static void MouseMove(MsNotifyIcon icon) => Try(() => icon.IconMouseMove(CursorParam()));
    public static void MouseDown(MsNotifyIcon icon, MouseButton b) => Try(() => icon.IconMouseDown(b, CursorParam(), DoubleClickTime));
    public static void MouseUp(MsNotifyIcon icon, MouseButton b) => Try(() => icon.IconMouseUp(b, CursorParam(), DoubleClickTime));

    private static void Try(Action a)
    {
        try { a(); }
        catch (Exception ex) { App.Log(ex); }
    }

    public void Dispose()
    {
        // Rend les icônes à la barre Windows
        try { _shell?.Dispose(); } catch (Exception ex) { App.Log(ex); }
        _shell = null;
        Icons.Clear();
    }
}
