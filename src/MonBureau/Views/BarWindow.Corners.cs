using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using MonBureau.Services;
using static MonBureau.Native.NativeMethods;

namespace MonBureau.Views;

/// <summary>
/// Les deux petits docks de part et d'autre du dock principal :
/// à gauche la corbeille et l'alimentation, à droite les icônes cachées, la langue du clavier, le réseau et le son
/// (comme le coin en bas à droite de Windows). Un clic ouvre un petit volet en verre au-dessus.
/// </summary>
public partial class BarWindow
{
    private const double CornerSlot = 54;

    private SoundWidget? _sound;
    private NetworkWidget? _network;
    private TextBlock? _langText, _netGlyph, _soundGlyph;
    private Button? _langButton, _netButton, _soundButton, _binButton;
    private Image? _binImage;
    private bool? _binFull;
    private long _binCount;
    private readonly DispatcherTimer _cornerTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private int _cornerTick;

    private Popup? _flyout;
    private string? _flyoutKind, _closedKind;
    private DateTime _closedAt;

    /// <summary>Largeur prise par un petit dock et sa marge (le dock principal ne déborde pas dessus).</summary>
    /// <summary>Les petits docks sont 25 % plus petits que le dock principal.</summary>
    private const double CornerScale = 0.75;

    /// <summary>Écart entre le bord de l'écran et un petit dock : un peu en dehors de la zone centrale.</summary>
    private static double CornerMargin => Math.Max(12, SafeArea.Side() - 140);

    private double CornerReserve => Math.Max(LeftDock.ActualWidth, RightDock.ActualWidth) * CornerScale + CornerMargin + 12;

    private void BuildCorners()
    {
        // --- À droite ---
        _sound = new SoundWidget(new WidgetConfig { Type = "sound", Size = "m" });
        _network = new NetworkWidget(new WidgetConfig { Type = "network", Size = "m" });

        var chevron = CornerButton(GlyphText("", 17), "Afficher les icônes cachées");
        chevron.Click += (_, _) => ToggleFlyout("tray", () =>
        {
            var tray = new TrayWidget(new WidgetConfig { Type = "tray", Size = "m" }) { Compact = true };
            return (WidgetBody(tray, double.NaN, double.NaN, 16), tray.Dispose);
        });

        _langText = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        _langButton = CornerButton(_langText, "Langue du clavier");
        _langButton.Click += (_, _) => ToggleFlyout("lang", () => (LanguageBody(), null));

        _netGlyph = GlyphText("", 20);
        _netButton = CornerButton(_netGlyph, "Réseau et réglages rapides");
        // Comme les réglages rapides de Windows (Windows + A) : connexion, tuiles et volume
        _netButton.Click += (_, _) => ToggleFlyout("net", () => (QuickSettings.Build(_network!, _sound!,
            () => { if (_flyout != null) _flyout.IsOpen = false; }, w => WidgetBody(w, double.NaN, double.NaN, 0)), null));

        _soundGlyph = GlyphText("", 20);
        _soundButton = CornerButton(_soundGlyph, "Son");
        // Volume, choix de la sortie et du micro, mélangeur par appli
        _soundButton.Click += (_, _) => ToggleFlyout("sound", () => (SoundPanel.Build(_sound!,
            () => { if (_flyout != null) _flyout.IsOpen = false; }, w => WidgetBody(w, double.NaN, double.NaN, 0)), null));
        // Comme sur Windows : la molette sur le haut-parleur règle le volume
        _soundButton.MouseWheel += (_, e) =>
        {
            if (CoreAudio.Read() is var (v, _, _))
            {
                CoreAudio.SetVolume(Math.Clamp(v + (e.Delta > 0 ? 0.02f : -0.02f), 0, 1));
                CoreAudio.SetMute(false);
            }
            e.Handled = true;
        };

        foreach (var b in new[] { chevron, _langButton, _netButton, _soundButton }) RightContent.Children.Add(b);

        // Cloche des notifications (tout à droite, comme le centre de notifications de Windows)
        _bellBadge = new Border
        {
            MinWidth = 17, Height = 17, CornerRadius = new CornerRadius(8.5), Background = (Brush)FindResource("Accent"),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 6, 4, 0),
            Padding = new Thickness(4, 0, 4, 0), Visibility = Visibility.Collapsed, IsHitTestVisible = false,
            Child = _bellCount = new TextBlock { FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        _bellButton = CornerButton(new Grid { Children = { GlyphText("", 19), _bellBadge } }, "Notifications");
        _bellButton.Click += (_, _) => App.Current.ToggleNotifications();
        RightContent.Children.Add(_bellButton);
        Notifications.Changed += () => Dispatcher.BeginInvoke(UpdateBell);
        Theme.Changed += UpdateBell;
        UpdateBell();

        // --- À gauche ---
        _binImage = new Image { Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapScalingMode(_binImage, BitmapScalingMode.Fant);
        _binButton = CornerButton(_binImage, "Corbeille", square: true);
        _binButton.Click += (_, _) => ShellUi.Open("shell:RecycleBinFolder");
        _binButton.ContextMenu = new ContextMenu { Placement = PlacementMode.Top };
        _binButton.ContextMenuOpening += (_, _) =>
        {
            var m = _binButton.ContextMenu!;
            m.Items.Clear();
            m.Items.Add(MenuEntry("Ouvrir la corbeille", "", () => ShellUi.Open("shell:RecycleBinFolder")));
            m.Items.Add(MenuEntry("Vider la corbeille", "", EmptyBin, _binCount > 0));
        };

        var power = CornerButton(GlyphText("", 21), "Arrêter ou redémarrer", square: true);
        power.ContextMenu = new ContextMenu { Placement = PlacementMode.Top, PlacementTarget = power };
        foreach (var item in PowerItems()) power.ContextMenu.Items.Add(item);
        power.Click += (_, _) => power.ContextMenu.IsOpen = true;

        LeftContent.Children.Add(_binButton);
        LeftContent.Children.Add(power);

        UpdateCorners();
        _cornerTimer.Tick += (_, _) => UpdateCorners();
        _cornerTimer.Start();
        // La taille des petits docks change le dock principal (il ne doit pas déborder dessus)
        LeftDock.SizeChanged += (_, _) => { _targetWidth = -1; if (IsLoaded) ResizeShell(); };
        RightDock.SizeChanged += (_, _) => { _targetWidth = -1; if (IsLoaded) ResizeShell(); };
    }

    /// <summary>Taille et arrondi selon l'onglet « Personnaliser ».</summary>
    private void ApplyCornerTheme()
    {
        foreach (var g in new[] { LeftDock, RightDock }) g.Height = DockHeight;
        LeftDock.Margin = new Thickness(CornerMargin, 0, 0, DockBottom);
        RightDock.Margin = new Thickness(0, 0, CornerMargin, DockBottom);
        LeftShadow.CornerRadius = RightShadow.CornerRadius = new CornerRadius(30 * Glass.Roundness);
        foreach (var panel in new[] { LeftContent, RightContent })
            foreach (var b in panel.Children.OfType<Button>())
            {
                bool square = b.Tag as string == "square";
                b.Width = square ? DockSlot : CornerSlot;
                b.Height = IconSize + 26;
                if (b.Content is Border hover) { hover.Height = IconSize; hover.Width = square ? IconSize : CornerSlot - 6; hover.CornerRadius = new CornerRadius(16 * Glass.Roundness); }
            }
        if (_binImage != null) _binImage.Width = _binImage.Height = IconSize;
    }

    private Button? _bellButton;
    private Border? _bellBadge;
    private TextBlock? _bellCount;

    /// <summary>Pastille avec le nombre de notifications non lues ; la cloche se cache si on l'a désactivée.</summary>
    private void UpdateBell()
    {
        if (_bellButton == null) return;
        _bellButton.Visibility = Theme.Current.NotifBell ? Visibility.Visible : Visibility.Collapsed;
        int n = Notifications.Unread;
        _bellCount!.Text = n > 9 ? "9+" : n.ToString();
        _bellBadge!.Background = (Brush)FindResource("Accent");
        _bellBadge.Visibility = n > 0 ? Visibility.Visible : Visibility.Collapsed;
        _bellButton.ToolTip = n > 0 ? (n > 1 ? T("Notifications : {0} nouvelles", n) : T("Notifications : {0} nouvelle", n)) : T("Notifications");
    }

    // ------------------------------------------------------------ mise à jour (toutes les 0,5 s)

    private void UpdateCorners()
    {
        if (_soundGlyph != null && _sound != null)
        {
            _soundGlyph.Text = _sound.VolumeGlyph;
            _soundButton!.ToolTip = T("Son : ") + _sound.Level;
        }
        if (_netGlyph != null && _network != null)
        {
            _netGlyph.Text = _network.StateGlyph;
            _netGlyph.Opacity = _network.Online ? 1 : 0.55;
            _netButton!.ToolTip = _network.Summary;
        }
        if (_langText != null)
        {
            var hkl = CurrentLayout();
            _langText.Text = LangCode(hkl);
            _langButton!.ToolTip = T("Clavier : ") + LangName(hkl) + "\n" + T("Windows + Espace pour changer");
        }
        // La corbeille : pas besoin de la regarder deux fois par seconde
        if (_cornerTick++ % 4 == 0) UpdateBin();
        // Le flou de Windows reste juste sous le dock (une fenêtre a pu se glisser entre les deux)
        if (_cornerTick % 4 == 1) Glass.SyncFloating(restack: true);
    }

    // ------------------------------------------------------------ petits boutons

    private static TextBlock GlyphText(string glyph, double size) => new()
    {
        Text = glyph, FontFamily = (FontFamily)Application.Current.Resources["IconFont"], FontSize = size, Foreground = Brushes.White,
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>Un bouton du petit dock : s'éclaire au survol, comme les icônes du coin de Windows.</summary>
    private Button CornerButton(UIElement content, string tip, bool square = false)
    {
        var hover = new Border { Background = Brushes.Transparent, Child = content };
        var b = new Button
        {
            Style = (Style)FindResource("Flat"), Content = hover, Tag = square ? "square" : null, VerticalAlignment = VerticalAlignment.Center,
            ToolTip = tip, Focusable = false,
        };
        ToolTipService.SetPlacement(b, PlacementMode.Top);
        ToolTipService.SetInitialShowDelay(b, 250);
        var lit = new SolidColorBrush(Color.FromArgb(0x26, 255, 255, 255));
        b.MouseEnter += (_, _) => hover.Background = lit;
        b.MouseLeave += (_, _) => hover.Background = Brushes.Transparent;
        return b;
    }

    private MenuItem MenuEntry(string header, string glyph, Action action, bool enabled = true)
    {
        var m = new MenuItem { Header = header, IsEnabled = enabled, Icon = GlyphText(glyph, 14) };
        m.Click += (_, _) => { try { action(); } catch (Exception ex) { App.Log(ex); } };
        return m;
    }

    // ------------------------------------------------------------ volets en verre au-dessus du petit dock

    /// <summary>Ouvre (ou referme) un volet. <paramref name="make"/> donne le contenu et ce qu'il faut faire à la fermeture.</summary>
    private void ToggleFlyout(string kind, Func<(FrameworkElement body, Action? closed)> make)
    {
        if (_flyout?.IsOpen == true)
        {
            bool same = _flyoutKind == kind;
            _flyout.IsOpen = false;
            if (same) return;
        }
        // Le clic qui vient de refermer ce volet (clic en dehors) ne doit pas le rouvrir aussitôt
        if (_closedKind == kind && (DateTime.Now - _closedAt).TotalMilliseconds < 350) return;
        OpenFlyout(kind, make);
    }

    private Popup OpenFlyout(string kind, Func<(FrameworkElement body, Action? closed)> make)
    {
        var (body, closed) = make();
        var glass = new Glass { CornerRadius = 26, Body = body };
        var shadow = new Border
        {
            CornerRadius = new CornerRadius(26 * Glass.Roundness), Background = new SolidColorBrush(Color.FromArgb(0xC0, 0, 0, 0)),
            Effect = new DropShadowEffect { BlurRadius = 30, ShadowDepth = 8, Direction = 270, Opacity = 0.35 },
        };
        const double pad = 30; // place pour l'ombre autour du verre
        var frame = new Grid { Margin = new Thickness(pad), Children = { shadow, glass } };
        Glass.HollowShadow(shadow);
        frame.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

        var dock = kind is "power" ? LeftDock : RightDock;
        var p = new Popup
        {
            AllowsTransparency = true, StaysOpen = false, PopupAnimation = PopupAnimation.Fade,
            // Position calculée à l'écran : le petit dock est réduit, un décalage relatif serait réduit avec lui
            Placement = PlacementMode.Absolute, Child = frame,
        };
        // Aligné sur le bord extérieur du petit dock, 14 px au-dessus (recalculé si le contenu change de taille)
        void Position()
        {
            var dpi = VisualTreeHelper.GetDpi(this);
            var tl = dock.PointToScreen(new Point(0, 0));
            var br = dock.PointToScreen(new Point(dock.ActualWidth, dock.ActualHeight));
            double left = tl.X / dpi.DpiScaleX, right = br.X / dpi.DpiScaleX, top = tl.Y / dpi.DpiScaleY;
            p.HorizontalOffset = dock == RightDock ? right - frame.DesiredSize.Width + 2 * pad : left;
            p.VerticalOffset = top - frame.DesiredSize.Height + 2 * pad - 14;
        }
        Position();
        frame.SizeChanged += (_, _) => Position();
        p.Closed += (_, _) =>
        {
            _closedKind = kind;
            _closedAt = DateTime.Now;
            if (_flyout == p) { _flyout = null; _flyoutKind = null; }
            closed?.Invoke();
        };
        _flyout = p;
        _flyoutKind = kind;
        p.IsOpen = true;
        return p;
    }

    /// <summary>Le contenu d'un widget (son, réseau, icônes cachées) dans un volet, tenu à jour.</summary>
    private static FrameworkElement WidgetBody(Widget w, double width, double height, double padding = 20)
    {
        // Largeur ou hauteur « NaN » : le volet prend la taille de son contenu
        var box = new Border { Width = width, Height = height, Padding = new Thickness(padding) };
        void Fill() { try { box.Child = w.Build(); } catch (Exception ex) { App.Log(ex); } }
        Fill();
        Action refill = Fill;
        w.ContentChanged += refill;
        box.Unloaded += (_, _) => w.ContentChanged -= refill;
        box.Loaded += (_, _) => { w.ContentChanged -= refill; w.ContentChanged += refill; };
        return box;
    }

    // ------------------------------------------------------------ langue du clavier

    [DllImport("user32.dll")] private static extern IntPtr GetKeyboardLayout(uint thread);
    [DllImport("user32.dll")] private static extern int GetKeyboardLayoutList(int count, [Out] IntPtr[]? list);
    private const int WM_INPUTLANGCHANGEREQUEST = 0x0050;

    /// <summary>La disposition du clavier de la fenêtre où l'on tape (pas celle de MonBureau).</summary>
    private IntPtr CurrentLayout()
    {
        var target = _lastForeground != IntPtr.Zero && IsWindow(_lastForeground) ? _lastForeground : GetForegroundWindow();
        uint thread = target == IntPtr.Zero ? 0 : GetWindowThreadProcessId(target, out _);
        return GetKeyboardLayout(thread);
    }

    private static CultureInfo? CultureOf(IntPtr hkl)
    {
        try { return new CultureInfo((int)((long)hkl & 0xFFFF)); } catch { return null; }
    }

    private static string LangCode(IntPtr hkl) => CultureOf(hkl)?.ThreeLetterWindowsLanguageName is { Length: > 0 } c ? c.ToUpperInvariant() : "?";

    private static string LangName(IntPtr hkl)
    {
        var n = CultureOf(hkl)?.NativeName ?? "Inconnue";
        return n.Length > 0 ? char.ToUpper(n[0]) + n[1..] : n;
    }

    private static IntPtr[] Layouts()
    {
        int n = GetKeyboardLayoutList(0, null);
        var list = new IntPtr[Math.Max(0, n)];
        if (n > 0) GetKeyboardLayoutList(n, list);
        return list;
    }

    private FrameworkElement LanguageBody()
    {
        var current = CurrentLayout();
        var panel = new StackPanel { Width = 300, Margin = new Thickness(14) };
        panel.Children.Add(new TextBlock { Text = T("Langue du clavier"), FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromArgb(0xB3, 255, 255, 255)), Margin = new Thickness(6, 0, 0, 8) });
        foreach (var hkl in Layouts())
        {
            bool on = hkl == current;
            var row = new DockPanel { Margin = new Thickness(12, 0, 12, 0) };
            var code = new TextBlock { Text = LangCode(hkl), FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, Width = 44, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(code, Dock.Left);
            row.Children.Add(code);
            row.Children.Add(new TextBlock { Text = LangName(hkl), FontSize = 14, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            var b = new Button
            {
                Style = (Style)FindResource("Flat"), Height = 40, HorizontalContentAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 0, 0, 2),
                Content = new Border { Width = 300, Height = 40, CornerRadius = new CornerRadius(12), Background = on ? (Brush)FindResource("AccentSoft") : Brushes.Transparent, Child = row },
            };
            var target = hkl;
            b.Click += (_, _) =>
            {
                // On demande à la fenêtre où l'on tape de changer de clavier, puis on lui rend la main
                if (_lastForeground != IntPtr.Zero && IsWindow(_lastForeground))
                {
                    PostMessage(_lastForeground, WM_INPUTLANGCHANGEREQUEST, IntPtr.Zero, target);
                    SetForegroundWindow(_lastForeground);
                }
                if (_flyout != null) _flyout.IsOpen = false;
                UpdateCorners();
            };
            panel.Children.Add(b);
        }
        var more = ShellUi.Pill("", "Langues et claviers…", () => { if (_flyout != null) _flyout.IsOpen = false; ShellUi.Open("ms-settings:regionlanguage"); });
        more.Margin = new Thickness(6, 10, 0, 0);
        more.HorizontalAlignment = HorizontalAlignment.Left;
        panel.Children.Add(more);
        return panel;
    }

    // ------------------------------------------------------------ corbeille

    [StructLayout(LayoutKind.Sequential)]
    private struct SHQUERYRBINFO { public int cbSize; public long i64Size; public long i64NumItems; }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHQueryRecycleBin(string? root, ref SHQUERYRBINFO info);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHEmptyRecycleBin(IntPtr hwnd, string? root, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint PrivateExtractIcons(string file, int index, int cx, int cy, IntPtr[] icons, uint[]? ids, uint count, uint flags);

    private void UpdateBin()
    {
        var info = new SHQUERYRBINFO { cbSize = Marshal.SizeOf<SHQUERYRBINFO>() };
        if (SHQueryRecycleBin(null, ref info) == 0) _binCount = info.i64NumItems;
        bool full = _binCount > 0;
        if (_binButton != null)
            _binButton.ToolTip = full ? (_binCount > 1 ? T("Corbeille : {0} éléments", _binCount) : T("Corbeille : {0} élément", _binCount)) : T("Corbeille (vide)");
        if (_binFull == full && _binImage?.Source != null) return;
        _binFull = full;
        if (_binImage != null) _binImage.Source = BinIcon(full);
    }

    /// <summary>
    /// L'icône de la corbeille (pleine ou vide) en grand format : celle que Windows utilise,
    /// y compris une icône personnalisée par l'utilisateur.
    /// </summary>
    public static ImageSource? BinIcon(bool full)
    {
        string spec = @"%SystemRoot%\System32\imageres.dll," + (full ? "-54" : "-55");
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\CLSID\{645FF040-5081-101B-9F08-00AA002F954E}\DefaultIcon");
            if (k?.GetValue(full ? "full" : "empty") is string s && s.Contains(',')) spec = s;
        }
        catch { }
        int comma = spec.LastIndexOf(',');
        string file = Environment.ExpandEnvironmentVariables(spec[..comma].Trim('"', ' '));
        if (!int.TryParse(spec[(comma + 1)..], out int index)) index = 0;

        var icons = new IntPtr[1];
        if (PrivateExtractIcons(file, index, 256, 256, icons, null, 1, 0) == 0 || icons[0] == IntPtr.Zero) return null;
        try { return Native.ShellIcons.Shrink(Native.ShellIcons.FromHIcon(icons[0]) as BitmapSource, Native.ShellIcons.KeepSize); }
        finally { DestroyIcon(icons[0]); }
    }

    /// <summary>Windows demande lui-même confirmation avant de vider.</summary>
    private void EmptyBin()
    {
        SHEmptyRecycleBin(_hwnd, null, 0);
        _binFull = null;
        UpdateBin();
    }

    // ------------------------------------------------------------ alimentation

    [DllImport("powrprof.dll")] private static extern bool SetSuspendState(bool hibernate, bool force, bool wakeupEventsDisabled);
    [DllImport("user32.dll")] private static extern bool LockWorkStation();

    private IEnumerable<object> PowerItems()
    {
        yield return MenuEntry("Verrouiller", "", () => LockWorkStation());
        yield return MenuEntry("Mettre en veille", "", () => SetSuspendState(false, false, false));
        yield return MenuEntry("Se déconnecter", "", () => Run("shutdown", "/l"));
        yield return new Separator();
        yield return MenuEntry("Redémarrer", "", () => Run("shutdown", "/r /t 0"));
        yield return MenuEntry("Arrêter", "", () => Run("shutdown", "/s /t 0"));
        yield return new Separator();
        yield return MenuEntry("Quitter MonBureau", "\uE711", () => App.Current.Quit());
    }

    private static void Run(string exe, string args) =>
        Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true });

    // ------------------------------------------------------------ mode test

    /// <summary>Ouvre un volet du petit dock et renvoie son contenu (pour la capture d'écran du mode test).</summary>
    public FrameworkElement? TestOpenFlyout(string kind)
    {
        Button? b = kind switch { "lang" => _langButton, "net" => _netButton, "sound" => _soundButton, _ => RightContent.Children.OfType<Button>().FirstOrDefault() };
        b?.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        return _flyout?.Child as FrameworkElement;
    }

    public void TestCloseFlyout() { if (_flyout != null) _flyout.IsOpen = false; }

    public string TestCornerState()
    {
        var hkl = CurrentLayout();
        return $"langue {LangCode(hkl)} ({LangName(hkl)}), claviers installés {Layouts().Length} ; " +
               $"réseau « {_network?.Summary} » ; son {_sound?.Level} ; corbeille {_binCount} élément(s), icône {(_binImage?.Source as BitmapSource)?.PixelWidth ?? 0} px ; " +
               $"petits docks {LeftDock.ActualWidth:0}×{LeftDock.ActualHeight:0} et {RightDock.ActualWidth:0}×{RightDock.ActualHeight:0}, menu alimentation {PowerItems().Count()} entrées";
    }
}
