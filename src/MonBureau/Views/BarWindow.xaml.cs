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

    private void CloseWindow_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is OpenWindow w)
            PostMessage(w.Handle, 0x0010 /* WM_CLOSE */, IntPtr.Zero, IntPtr.Zero);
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
