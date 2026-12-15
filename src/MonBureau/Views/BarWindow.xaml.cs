using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using MonBureau.Services;
using static MonBureau.Native.NativeMethods;

namespace MonBureau.Views;

/// <summary>Notre barre des tâches : une « AppBar » Windows en bas de l'écran.</summary>
public partial class BarWindow : Window
{
    public const double BarHeight = 68;

    private readonly ObservableCollection<OpenWindow> _windows = new();
    private readonly DispatcherTimer _fast = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private readonly DispatcherTimer _slow = new() { Interval = TimeSpan.FromSeconds(1) };
    private IntPtr _hwnd;
    private int _callbackMsg;
    private bool _registered;
    private IntPtr _lastForeground;

    public BarWindow()
    {
        InitializeComponent();
        // Sur écran ultra-large, la barre reste dans la zone centrale (tout est dans le champ de vision).
        BarBorder.MaxWidth = SafeArea.Width;
        WindowsList.ItemsSource = _windows;
        TrayList.ItemsSource = App.Current.Tray.Icons;
        SourceInitialized += OnSourceInitialized;
        _fast.Tick += (_, _) => RefreshWindows();
        _slow.Tick += (_, _) => RefreshClockAndStatus();
        RefreshClockAndStatus();
        _fast.Start();
        _slow.Start();
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        var ex = GetWindowLongPtr(_hwnd, GWL_EXSTYLE).ToInt64();
        SetWindowLongPtr(_hwnd, GWL_EXSTYLE, new IntPtr((ex | WS_EX_TOOLWINDOW) & ~WS_EX_APPWINDOW));
        HwndSource.FromHwnd(_hwnd).AddHook(WndProc);
        RegisterAppBar();
    }

    // ------------------------------------------------------------ AppBar

    private void RegisterAppBar()
    {
        _callbackMsg = RegisterWindowMessage("MonBureau.AppBar");
        var abd = NewAbd();
        abd.uCallbackMessage = _callbackMsg;
        SHAppBarMessage(ABM_NEW, ref abd);
        _registered = true;
        SetAppBarPos();
    }

    private APPBARDATA NewAbd() => new() { cbSize = Marshal.SizeOf<APPBARDATA>(), hWnd = _hwnd };

    private void SetAppBarPos()
    {
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleY;
        int h = (int)Math.Round(BarHeight * scale);
        int sw = GetSystemMetrics(SM_CXSCREEN), sh = GetSystemMetrics(SM_CYSCREEN);
        var abd = NewAbd();
        abd.uEdge = ABE_BOTTOM;
        abd.rc = new RECT { Left = 0, Top = sh - h, Right = sw, Bottom = sh };
        SHAppBarMessage(ABM_QUERYPOS, ref abd);
        abd.rc.Top = abd.rc.Bottom - h;
        SHAppBarMessage(ABM_SETPOS, ref abd);
        MoveWindow(_hwnd, abd.rc.Left, abd.rc.Top, abd.rc.Right - abd.rc.Left, h, true);
    }

    public void RemoveAppBar()
    {
        if (!_registered) return;
        var abd = NewAbd();
        SHAppBarMessage(ABM_REMOVE, ref abd);
        _registered = false;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == _callbackMsg && _callbackMsg != 0)
        {
            switch (wParam.ToInt32())
            {
                case ABN_POSCHANGED:
                    SetAppBarPos();
                    break;
                case ABN_FULLSCREENAPP:
                    // Un jeu ou une vidéo passe en plein écran : la barre passe derrière.
                    bool full = lParam != IntPtr.Zero;
                    // Notre propre bureau (plein écran lui aussi) ne doit pas faire disparaître la barre.
                    if (full && GetWindowThreadProcessId(GetForegroundWindow(), out uint pid) != 0 && pid == Environment.ProcessId) break;
                    Topmost = !full;
                    if (full) SetWindowPos(_hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                    break;
            }
        }
        return IntPtr.Zero;
    }

    // ------------------------------------------------------------ fenêtres ouvertes

    private void RefreshWindows()
    {
        var fg = GetForegroundWindow();
        GetWindowThreadProcessId(fg, out uint pid);
        if (pid != (uint)Environment.ProcessId) _lastForeground = fg;

        var current = WindowTracker.Enumerate();
        var handles = current.Select(c => c.hwnd).ToHashSet();
        for (int i = _windows.Count - 1; i >= 0; i--)
            if (!handles.Contains(_windows[i].Handle))
            {
                WindowTracker.Forget(_windows[i].Handle);
                _windows.RemoveAt(i);
            }

        foreach (var (h, title) in current)
        {
            var w = _windows.FirstOrDefault(x => x.Handle == h);
            if (w == null)
            {
                w = new OpenWindow { Handle = h, Title = title, Icon = WindowTracker.GetIcon(h) };
                _windows.Add(w);
            }
            w.Title = title;
            w.IsActive = h == _lastForeground;
        }
    }

    private void Window_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is OpenWindow w)
            WindowTracker.Toggle(w.Handle, _lastForeground);
    }

    // ------------------------------------------------------------ clic molette : fermer

    private OpenWindow? _middleDown;

    private void Window_MiddleDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.ChangedButton != System.Windows.Input.MouseButton.Middle) return;
        _middleDown = (sender as FrameworkElement)?.DataContext as OpenWindow;
        e.Handled = true;
    }

    private void Window_MiddleUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.ChangedButton != System.Windows.Input.MouseButton.Middle) return;
        // On ferme seulement si le bouton est relâché sur la même icône (comme Windows)
        if ((sender as FrameworkElement)?.DataContext is OpenWindow w && w == _middleDown)
            WindowTracker.Close(w.Handle);
        _middleDown = null;
        e.Handled = true;
    }

    // ------------------------------------------------------------ clic droit : menu complet

    private void Window_MenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (sender is not FrameworkElement el || el.DataContext is not OpenWindow w || el.ContextMenu is not ContextMenu menu) return;
        menu.Items.Clear();
        var h = w.Handle;
        var exe = WindowTracker.ProcessPath(h);
        var aumid = WindowTracker.AppUserModelId(h);
        var lib = App.Current.Library;
        var app = lib.FindApp(exe, aumid);
        var appName = app?.Name ?? (exe != null ? FileVersionInfo.GetVersionInfo(exe).FileDescription : null);
        if (string.IsNullOrWhiteSpace(appName)) appName = exe != null ? System.IO.Path.GetFileNameWithoutExtension(exe) : w.Title;

        MenuItem Item(string header, string glyph, Action action, bool enabled = true)
        {
            var m = new MenuItem
            {
                Header = header, IsEnabled = enabled,
                Icon = new TextBlock { Text = glyph, FontFamily = (FontFamily)FindResource("IconFont"), FontSize = 14, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center },
            };
            m.Click += (_, _) =>
            {
                try { action(); }
                catch (Exception ex) { App.Log(ex); }
            };
            menu.Items.Add(m);
            return m;
        }

        // L'appli : nouvelle fenêtre, dock, Mes applis
        if (exe != null || aumid != null || app != null)
            Item($"Nouvelle fenêtre de {appName}", "", () => LaunchNew(app, exe, aumid));
        if (app != null)
        {
            bool docked = lib.InDock(app);
            Item(docked ? "Retirer du dock" : "Épingler au dock", docked ? "" : "", () => lib.SetInDock(app, !docked));
            Item(app.IsHome ? "Retirer de Mes applis" : "Ajouter à Mes applis", app.IsHome ? "" : "", () => lib.SetHome(app, !app.IsHome));
        }
        if (exe != null)
            Item("Ouvrir l'emplacement du fichier", "", () => Process.Start("explorer.exe", $"/select,\"{exe}\""));
        menu.Items.Add(new Separator());

        // La fenêtre
        bool min = WindowTracker.IsMinimized(h), max = WindowTracker.IsMaximized(h);
        Item("Restaurer", "", () => WindowTracker.Restore(h), min || max);
        Item("Réduire", "", () => WindowTracker.Minimize(h), !min);
        Item("Agrandir", "", () => WindowTracker.Maximize(h), !max);
        menu.Items.Add(new Separator());

        // Fermer : cette fenêtre, ou toutes celles de l'appli
        var siblings = exe == null ? new List<OpenWindow>() : _windows.Where(o => string.Equals(WindowTracker.ProcessPath(o.Handle), exe, StringComparison.OrdinalIgnoreCase)).ToList();
        Item("Fermer la fenêtre", "", () => WindowTracker.Close(h));
        if (siblings.Count > 1)
            Item($"Fermer les {siblings.Count} fenêtres", "", () => { foreach (var s in siblings) WindowTracker.Close(s.Handle); });
    }

    /// <summary>Ouvre une nouvelle fenêtre de l'appli (comme Maj+clic dans la barre Windows).</summary>
    private static void LaunchNew(Models.AppItem? app, string? exe, string? aumid)
    {
        if (app != null) { App.Current.Library.Launch(app); return; }
        if (!string.IsNullOrEmpty(aumid)) { Process.Start("explorer.exe", @"shell:AppsFolder\" + aumid); return; }
        if (exe != null) Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = System.IO.Path.GetDirectoryName(exe) });
    }

    // ------------------------------------------------------------ horloge, réseau, batterie

    private void RefreshClockAndStatus()
    {
        var now = DateTime.Now;
        TimeText.Text = now.ToString("HH:mm");
        DateText.Text = now.ToString("dd/MM/yyyy");

        bool online = NetworkInterface.GetIsNetworkAvailable();
        bool wifi = online && NetworkInterface.GetAllNetworkInterfaces().Any(n =>
            n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211);
        NetIcon.Text = wifi ? "" : "";
        NetIcon.Opacity = online ? 1 : 0.35;

        if (GetSystemPowerStatus(out var ps) && (ps.BatteryFlag & 128) == 0 && ps.BatteryLifePercent <= 100)
        {
            BatteryPanel.Visibility = Visibility.Visible;
            BatteryText.Text = ps.BatteryLifePercent + " %";
            int level = Math.Clamp(ps.BatteryLifePercent / 10, 0, 10);
            BatteryIcon.Text = ps.ACLineStatus == 1 ? ((char)(0xE85A + level)).ToString() : ((char)(0xE850 + level)).ToString();
        }
        else BatteryPanel.Visibility = Visibility.Collapsed;
    }

    // ------------------------------------------------------------ boutons

    private void Start_Click(object sender, RoutedEventArgs e) => SendWinKey();
    private void Search_Click(object sender, RoutedEventArgs e) => SendWinKey('S');
    private void QuickSettings_Click(object sender, RoutedEventArgs e) => SendWinKey('A');
    private void Clock_Click(object sender, RoutedEventArgs e) => SendWinKey('N');
    private void Desktop_Click(object sender, RoutedEventArgs e) => WindowTracker.MinimizeAll();
    private void Games_Click(object sender, RoutedEventArgs e) => App.Current.OpenGameMenu();

    private void Menu_Click(object sender, RoutedEventArgs e)
    {
        MainMenu.PlacementTarget = MenuButton;
        MainMenu.IsOpen = true;
    }

    private void Settings_Click(object sender, RoutedEventArgs e) => App.Current.OpenSettings();
    private void Refresh_Click(object sender, RoutedEventArgs e) => _ = App.Current.Library.LoadAsync();
    private void WinSettings_Click(object sender, RoutedEventArgs e) => Process.Start(new ProcessStartInfo("ms-settings:") { UseShellExecute = true });
    private void TaskMgr_Click(object sender, RoutedEventArgs e) => Process.Start(new ProcessStartInfo("taskmgr.exe") { UseShellExecute = true });
    private void Quit_Click(object sender, RoutedEventArgs e) => App.Current.Quit();
}

public partial class BarWindow
{
    /// <summary>Pour le mode test : le menu clic droit de chaque fenêtre ouverte, en texte.</summary>
    internal IEnumerable<string> TestWindowMenus()
    {
        foreach (var w in _windows.Take(4))
        {
            var holder = new Button { DataContext = w, ContextMenu = new ContextMenu() };
            Window_MenuOpening(holder, null!);
            var items = holder.ContextMenu.Items.OfType<MenuItem>().Select(m => (m.IsEnabled ? "" : "(grisé) ") + m.Header);
            yield return $"[{w.Title}] " + string.Join(" | ", items);
        }
    }
}

public partial class BarWindow
{
    // ------------------------------------------------------------ icônes cachées

    private void Tray_Click(object sender, RoutedEventArgs e)
    {
        if (TrayPopup.IsOpen) { TrayPopup.IsOpen = false; return; }
        TrayEmpty.Visibility = App.Current.Tray.Icons.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        TrayEmpty.Text = App.Current.Tray.Started ? "Aucune icône cachée" : "Zone de notification indisponible";
        TrayPopup.IsOpen = true;

        // Ouverture avec un petit rebond, depuis le bouton
        var spring = new System.Windows.Media.Animation.DoubleAnimation(0.86, 1, TimeSpan.FromMilliseconds(460))
        { EasingFunction = new SpringEase { Damping = 7.5, Frequency = 12 } };
        TrayScale.BeginAnimation(ScaleTransform.ScaleXProperty, spring);
        TrayScale.BeginAnimation(ScaleTransform.ScaleYProperty, spring);
        TrayCard.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
        TrayChevron.BeginAnimation(RotateTransform.AngleProperty, new System.Windows.Media.Animation.DoubleAnimation(180, TimeSpan.FromMilliseconds(220)));
    }

    private void TrayPopup_Closed(object? sender, EventArgs e) =>
        TrayChevron.BeginAnimation(RotateTransform.AngleProperty, new System.Windows.Media.Animation.DoubleAnimation(0, TimeSpan.FromMilliseconds(220)));

    private static ManagedShell.WindowsTray.NotifyIcon? TrayIconOf(object sender) =>
        (sender as FrameworkElement)?.DataContext as ManagedShell.WindowsTray.NotifyIcon;

    private void TrayIcon_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (TrayIconOf(sender) is not { } icon || sender is not FrameworkElement el) return;
        // L'appli place sa bulle ou son menu par rapport à l'icône
        var topLeft = el.PointToScreen(new Point(0, 0));
        var bottomRight = el.PointToScreen(new Point(el.ActualWidth, el.ActualHeight));
        TrayHost.SetPlacement(icon, new Rect(topLeft, bottomRight));
        TrayHost.MouseEnter(icon);
    }

    private void TrayIcon_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (TrayIconOf(sender) is { } icon) TrayHost.MouseLeave(icon);
    }

    private void TrayIcon_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (TrayIconOf(sender) is { } icon) TrayHost.MouseMove(icon);
    }

    private void TrayIcon_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (TrayIconOf(sender) is { } icon) TrayHost.MouseDown(icon, e.ChangedButton);
        e.Handled = true;
    }

    private void TrayIcon_MouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (TrayIconOf(sender) is not { } icon) return;
        // Comme Windows : le menu se ferme pour laisser la place à l'appli ou à son menu
        TrayPopup.IsOpen = false;
        TrayHost.MouseUp(icon, e.ChangedButton);
        e.Handled = true;
    }
}
