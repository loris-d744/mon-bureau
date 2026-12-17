using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Nacre.Services;

namespace Nacre.Views;

/// <summary>
/// Aperçu en direct des fenêtres d'une appli, au-dessus de son icône du dock (survol de la souris) :
/// juste l'image de chaque fenêtre, aux coins arrondis, sans cadre ni texte.
/// Jusqu'à 3 fenêtres : de grands aperçus côte à côte ; au-delà, de petits volets rangés en grille.
/// Les images viennent de Windows (vignettes DWM, comme celles de la barre des tâches) et bougent en direct.
/// Clic : la fenêtre passe devant. Clic molette : elle se ferme.
/// </summary>
public sealed class DockPreview
{
    private const double Gap = 10;
    private readonly List<ThumbWindow> _windows = new();
    private readonly DispatcherTimer _showTimer = new() { Interval = TimeSpan.FromMilliseconds(380) };
    private readonly DispatcherTimer _hideTimer = new() { Interval = TimeSpan.FromMilliseconds(260) };
    private List<IntPtr> _pending = new();
    private Rect _anchor;

    /// <summary>L'aperçu est affiché (le dock reste alors sorti).</summary>
    public bool IsOpen => _windows.Count > 0;

    public DockPreview()
    {
        _showTimer.Tick += (_, _) => { _showTimer.Stop(); Open(); };
        _hideTimer.Tick += (_, _) => { _hideTimer.Stop(); if (!_windows.Any(w => w.IsMouseOver)) Close_(); };
    }

    /// <summary>La souris arrive sur une icône : l'aperçu sort après un court instant. anchor : l'icône à l'écran, en pixels.</summary>
    public void Hover(IReadOnlyList<IntPtr> windows, Rect anchor)
    {
        _hideTimer.Stop();
        if (windows.Count == 0) { Leave(); return; }
        bool same = IsOpen && windows.SequenceEqual(_pending);
        _pending = windows.ToList();
        _anchor = anchor;
        if (same) return;
        if (IsOpen) Open(); // d'une icône à l'autre : tout de suite
        else { _showTimer.Stop(); _showTimer.Start(); }
    }

    /// <summary>La souris quitte l'icône : l'aperçu part, sauf si elle va dessus.</summary>
    public void Leave()
    {
        _showTimer.Stop();
        if (IsOpen) _hideTimer.Start();
    }

    public void Close_()
    {
        _showTimer.Stop();
        _hideTimer.Stop();
        foreach (var w in _windows) w.Close();
        _windows.Clear();
    }

    private void Open()
    {
        Close_();
        var wins = _pending.Where(WindowTracker.IsAlive).ToList();
        if (wins.Count == 0) return;
        bool small = wins.Count > 3;
        double maxW = small ? 168 : 280, maxH = small ? 105 : 175;
        int perRow = small ? 4 : 3;

        // Tailles en gardant les proportions de chaque fenêtre, puis rangées en lignes (la première en haut)
        var sizes = wins.Select(h =>
        {
            var s = SourceSize(h);
            double k = Math.Min(maxW / s.Width, maxH / s.Height);
            return new Size(Math.Round(Math.Max(48, s.Width * k)), Math.Round(Math.Max(32, s.Height * k)));
        }).ToList();
        var rows = new List<List<int>>();
        for (int i = 0; i < wins.Count; i += perRow) rows.Add(Enumerable.Range(i, Math.Min(perRow, wins.Count - i)).ToList());

        double scale = App.Current.Bar is Window bar ? VisualTreeHelper.GetDpi(bar).DpiScaleX : 1;
        double sw = SystemParameters.PrimaryScreenWidth;
        double cx = (_anchor.Left + _anchor.Right) / 2 / scale;
        double bottom = _anchor.Top / scale - 12;
        // Barre en haut de l'écran : les aperçus s'ouvrent dessous (la première ligne juste sous l'icône)
        bool below = _anchor.Top / scale < SystemParameters.PrimaryScreenHeight / 2;
        double topY = _anchor.Bottom / scale + 12;
        for (int k = 0; k < rows.Count; k++)
        {
            int r = below ? k : rows.Count - 1 - k;
            var row = rows[r];
            double rowW = row.Sum(i => sizes[i].Width) + Gap * (row.Count - 1);
            double rowH = row.Max(i => sizes[i].Height);
            double x = Math.Clamp(cx - rowW / 2, 8, sw - rowW - 8);
            double y = below ? topY : bottom - rowH;
            foreach (int i in row)
            {
                var tw = new ThumbWindow(wins[i]) { Left = x, Top = y + (rowH - sizes[i].Height), Width = sizes[i].Width, Height = sizes[i].Height };
                tw.MouseEnter += (_, _) => _hideTimer.Stop();
                tw.MouseLeave += (_, _) => _hideTimer.Start();
                tw.Picked += Close_;
                tw.Shut += () => Later(250, () => { _pending.Remove(tw.Source); if (_pending.Count > 0) Open(); else Close_(); });
                _windows.Add(tw);
                tw.Show();
                x += sizes[i].Width + Gap;
            }
            bottom = y - Gap;
            topY = y + rowH + Gap;
        }
    }

    private static void Later(int ms, Action a)
    {
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
        t.Tick += (_, _) => { t.Stop(); a(); };
        t.Start();
    }

    /// <summary>Taille de la fenêtre (pour garder ses proportions) ; une fenêtre réduite donne sa taille d'avant.</summary>
    private static Size SourceSize(IntPtr h)
    {
        var wp = new WINDOWPLACEMENT { length = Marshal.SizeOf<WINDOWPLACEMENT>() };
        if (WindowTracker.IsMinimized(h) && GetWindowPlacement(h, ref wp))
            return new Size(Math.Max(1, wp.rcNormalPosition.Right - wp.rcNormalPosition.Left), Math.Max(1, wp.rcNormalPosition.Bottom - wp.rcNormalPosition.Top));
        if (GetWindowRect(h, out var r) && r.Right > r.Left) return new Size(r.Right - r.Left, r.Bottom - r.Top);
        return new Size(16, 10);
    }

    /// <summary>
    /// Une petite fenêtre qui montre l'image d'une seule fenêtre. Windows arrondit lui-même ses coins
    /// (ce qui arrondit aussi l'image), sans liseré.
    /// </summary>
    private sealed class ThumbWindow : Window
    {
        public IntPtr Source { get; }
        public event Action? Picked;
        public event Action? Shut;
        private IntPtr _hwnd, _thumb;
        private readonly DispatcherTimer _fade = new() { Interval = TimeSpan.FromMilliseconds(16) };
        private int _alpha;

        private double Scale => PresentationSource.FromVisual(this)?.CompositionTarget.TransformToDevice.M11 ?? 1;

        public ThumbWindow(IntPtr source)
        {
            Source = source;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            ShowActivated = false;
            Background = new SolidColorBrush(Color.FromRgb(0x16, 0x16, 0x1A));
            Cursor = Cursors.Hand;
            Title = T("Nacre — aperçu");
            SourceInitialized += (_, _) =>
            {
                _hwnd = new WindowInteropHelper(this).Handle;
                long ex = GetWindowLongPtr(_hwnd, -20).ToInt64();
                SetWindowLongPtr(_hwnd, -20, new IntPtr(ex | 0x80 /* TOOLWINDOW */ | 0x08000000 /* NOACTIVATE */));
                int dark = 1, round = 2 /* coins arrondis */, noBorder = unchecked((int)0xFFFFFFFE);
                DwmSetWindowAttribute(_hwnd, 20, ref dark, 4);
                DwmSetWindowAttribute(_hwnd, 33, ref round, 4);
                DwmSetWindowAttribute(_hwnd, 34, ref noBorder, 4);
                if (DwmRegisterThumbnail(_hwnd, Source, out _thumb) == 0) { Update(); _fade.Start(); }
            };
            // Apparition en douceur (l'image passe de transparente à opaque)
            _fade.Tick += (_, _) => { _alpha = Math.Min(255, _alpha + (Nacre.Services.Theme.NoAnimation ? 255 : 40)); Update(); if (_alpha >= 255) _fade.Stop(); };
            SizeChanged += (_, _) => Update();
            MouseLeftButtonUp += (_, _) => { WindowTracker.Restore(Source); Picked?.Invoke(); };
            MouseDown += (_, e) => { if (e.ChangedButton == MouseButton.Middle) { WindowTracker.Close(Source); Shut?.Invoke(); } };
            Closed += (_, _) => { _fade.Stop(); if (_thumb != IntPtr.Zero) DwmUnregisterThumbnail(_thumb); _thumb = IntPtr.Zero; };
        }

        private void Update()
        {
            if (_thumb == IntPtr.Zero || ActualWidth <= 0) return;
            double s = Scale;
            var props = new DWM_THUMBNAIL_PROPERTIES
            {
                dwFlags = 0x1 | 0x4 | 0x8 | 0x10, // place, opacité, visible, toute la fenêtre
                rcDestination = new RECT { Left = 0, Top = 0, Right = (int)Math.Round(ActualWidth * s), Bottom = (int)Math.Round(ActualHeight * s) },
                opacity = (byte)_alpha, fVisible = true, fSourceClientAreaOnly = false,
            };
            DwmUpdateThumbnailProperties(_thumb, ref props);
        }
    }

    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)]
    private struct WINDOWPLACEMENT { public int length, flags, showCmd; public POINT min, max; public RECT rcNormalPosition; }
    [StructLayout(LayoutKind.Sequential)]
    private struct DWM_THUMBNAIL_PROPERTIES
    {
        public int dwFlags;
        public RECT rcDestination, rcSource;
        public byte opacity;
        [MarshalAs(UnmanagedType.Bool)] public bool fVisible;
        [MarshalAs(UnmanagedType.Bool)] public bool fSourceClientAreaOnly;
    }

    [DllImport("dwmapi.dll")] private static extern int DwmRegisterThumbnail(IntPtr dest, IntPtr src, out IntPtr thumb);
    [DllImport("dwmapi.dll")] private static extern int DwmUnregisterThumbnail(IntPtr thumb);
    [DllImport("dwmapi.dll")] private static extern int DwmUpdateThumbnailProperties(IntPtr thumb, ref DWM_THUMBNAIL_PROPERTIES props);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] private static extern bool GetWindowPlacement(IntPtr h, ref WINDOWPLACEMENT wp);
    [DllImport("user32.dll")] private static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [DllImport("user32.dll")] private static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
}
