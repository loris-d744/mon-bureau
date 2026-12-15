using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using MonBureau.Models;
using MonBureau.Services;

namespace MonBureau.Views;

/// <summary>Le dock « verre liquide » et son dépliage en panneau (applis, jeux, recherche).</summary>
public partial class DesktopWindow
{
    private const double DockHeight = 96, DockSlot = 76;
    private bool _expanded;
    private readonly DispatcherTimer _runningTimer = new() { Interval = TimeSpan.FromSeconds(1.5) };
    private readonly Dictionary<IntPtr, string?> _windowApps = new();

    private static readonly Duration ExpandTime = TimeSpan.FromMilliseconds(680);
    private static readonly Duration CollapseTime = TimeSpan.FromMilliseconds(560);

    private void InitDock()
    {
        Glass.Backdrop = Wallpaper;
        _runningTimer.Tick += (_, _) => RefreshRunning();
        _runningTimer.Start();
    }

    // ------------------------------------------------------------ contenu du dock

    private List<AppItem> _dockShown = new();

    private void RefreshDock()
    {
        var dock = Lib.Dock;
        if (!dock.SequenceEqual(_dockShown))
        {
            _dockShown = dock.ToList();
            DockList.ItemsSource = _dockShown;
            RefreshRunning();
        }
        if (!_expanded) SetShellSize(DockWidth(), DockHeight, animate: IsLoaded);
    }

    private double DockWidth() => _dockShown.Count * DockSlot + 17 + DockSlot + 24;

    /// <summary>Rectangle du dock replié, dans les coordonnées de la couche des widgets.</summary>
    private Rect DockRect()
    {
        var body = Body.TransformToVisual(WidgetLayer).Transform(new Point(0, 0));
        double w = DockWidth();
        return new Rect(body.X + (Body.ActualWidth - w) / 2, body.Y + Body.ActualHeight - DockHeight, w, DockHeight);
    }

    /// <summary>Point sous l'icône des applis qui ont une fenêtre ouverte.</summary>
    private void RefreshRunning()
    {
        var open = new HashSet<string>();
        var alive = new HashSet<IntPtr>();
        foreach (var (h, _) in WindowTracker.Enumerate())
        {
            alive.Add(h);
            if (!_windowApps.TryGetValue(h, out var id))
                _windowApps[h] = id = Lib.FindApp(WindowTracker.ProcessPath(h), WindowTracker.AppUserModelId(h))?.Id;
            if (id != null) open.Add(id);
        }
        foreach (var h in _windowApps.Keys.Where(k => !alive.Contains(k)).ToList()) _windowApps.Remove(h);
        foreach (var a in _dockShown) a.IsRunning = open.Contains(a.Id);
    }

    // ------------------------------------------------------------ icônes : survol, clic, rebond

    private static T? Find<T>(DependencyObject root, string name) where T : FrameworkElement
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var c = VisualTreeHelper.GetChild(root, i);
            if (c is T t && t.Name == name) return t;
            if (Find<T>(c, name) is T found) return found;
        }
        return null;
    }

    private static (ScaleTransform scale, TranslateTransform move)? Transforms(object sender)
    {
        if (sender is not DependencyObject d || Find<Grid>(d, "art") is not Grid art) return null;
        // Les transformations venues du modèle XAML sont gelées : on en met des neuves, animables
        if (art.RenderTransform is not TransformGroup g || g.IsFrozen || g.Children.Count < 2)
            art.RenderTransform = g = new TransformGroup { Children = { new ScaleTransform(), new TranslateTransform() } };
        return ((ScaleTransform)g.Children[0], (TranslateTransform)g.Children[1]);
    }

    private void DockIcon_MouseEnter(object sender, MouseEventArgs e) => Magnify(sender, 1.18);
    private void DockIcon_MouseLeave(object sender, MouseEventArgs e) => Magnify(sender, 1.0);

    private static void Magnify(object sender, double to)
    {
        if (Transforms(sender) is not var (scale, _)) return;
        var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(420)) { EasingFunction = new SpringEase { Damping = 8, Frequency = 13 } };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, a);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, a);
    }

    /// <summary>L'icône saute deux fois au lancement, comme sur macOS.</summary>
    private static void Bounce(object sender)
    {
        if (Transforms(sender) is not var (_, move)) return;
        var k = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(900) };
        var up = new QuadraticEase { EasingMode = EasingMode.EaseOut };
        var down = new QuadraticEase { EasingMode = EasingMode.EaseIn };
        k.KeyFrames.Add(new EasingDoubleKeyFrame(-24, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(200)), up));
        k.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(420)), down));
        k.KeyFrames.Add(new EasingDoubleKeyFrame(-12, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(600)), up));
        k.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(780)), down));
        move.BeginAnimation(TranslateTransform.YProperty, k);
    }

    private static Button? OwnerButton(object sender) => sender switch
    {
        Button b => b,
        MenuItem m => (m.Parent as ContextMenu)?.PlacementTarget as Button,
        _ => null,
    };

    private void DockIcon_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not AppItem a) return;
        if (OwnerButton(sender) is Button b) Bounce(b);
        Lib.Launch(a);
    }

    private void DockLeft_Click(object sender, RoutedEventArgs e) { if ((sender as FrameworkElement)?.DataContext is AppItem a) Lib.MoveInDock(a, -1); }
    private void DockRight_Click(object sender, RoutedEventArgs e) { if ((sender as FrameworkElement)?.DataContext is AppItem a) Lib.MoveInDock(a, 1); }
    private void DockRemove_Click(object sender, RoutedEventArgs e) { if ((sender as FrameworkElement)?.DataContext is AppItem a) Lib.SetInDock(a, false); }

    private void AppDock_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is AppItem a) Lib.SetInDock(a, !Lib.InDock(a));
    }

    // ------------------------------------------------------------ dépliage / repliage

    private void Expand_Click(object sender, RoutedEventArgs e) => Expand(focusSearch: false);
    private void Collapse_Click(object sender, RoutedEventArgs e) => Collapse();
    private void Scrim_Click(object sender, MouseButtonEventArgs e) { Collapse(); e.Handled = true; }

    public bool IsExpanded => _expanded;

    public void Expand(bool focusSearch)
    {
        if (_expanded)
        {
            if (focusSearch) SearchBox.Focus();
            return;
        }
        _expanded = true;
        if (_editing) StopEditing();

        // Taille finale : toute la largeur utile, de sous l'heure jusqu'en bas
        double top = ClockPanel.TranslatePoint(new Point(0, ClockPanel.ActualHeight), Body).Y + 28;
        double w = Math.Min(1780, Body.ActualWidth);
        double h = Math.Max(420, Body.ActualHeight - top);
        PanelContent.Width = w;
        PanelContent.Height = h;
        PanelContent.Visibility = Visibility.Visible;
        PanelContent.IsHitTestVisible = true;
        Fade(PanelContent, 1, 260, delay: 140);
        Fade(DockContent, 0, 120);
        DockContent.IsHitTestVisible = false;

        Scrim.Visibility = Visibility.Visible;
        Fade(Scrim, 1, 300);
        Fade(WidgetLayer, 0.25, 300);
        WidgetLayer.IsHitTestVisible = false;

        SetShellSize(w, h, animate: true, expanding: true);
        Refresh();
        if (focusSearch) Dispatcher.BeginInvoke(DispatcherPriority.Input, () => { SearchBox.Focus(); SearchBox.CaretIndex = SearchBox.Text.Length; });
    }

    public void Collapse()
    {
        if (!_expanded) return;
        _expanded = false;
        Fade(PanelContent, 0, 110, then: () => { if (!_expanded) PanelContent.Visibility = Visibility.Collapsed; });
        PanelContent.IsHitTestVisible = false;
        Fade(DockContent, 1, 240, delay: 200);
        DockContent.IsHitTestVisible = true;
        Fade(Scrim, 0, 260, then: () => { if (!_expanded) Scrim.Visibility = Visibility.Collapsed; });
        Fade(WidgetLayer, 1, 300);
        WidgetLayer.IsHitTestVisible = true;
        SetShellSize(DockWidth(), DockHeight, animate: true, expanding: false);
        if (SearchBox.Text.Length > 0) SearchBox.Clear();
        Keyboard.Focus(this);
    }

    private void SetShellSize(double w, double h, bool animate, bool expanding = false)
    {
        if (!animate)
        {
            Shell.BeginAnimation(WidthProperty, null);
            Shell.BeginAnimation(HeightProperty, null);
            Shell.Width = w;
            Shell.Height = h;
            return;
        }
        // Le ressort : la largeur part un peu avant la hauteur, ce qui donne un mouvement plus organique.
        var ease = expanding ? new SpringEase { Damping = 6.5, Frequency = 9 } : new SpringEase { Damping = 8, Frequency = 10.5 };
        var time = expanding ? ExpandTime : CollapseTime;
        Shell.BeginAnimation(WidthProperty, new DoubleAnimation(w, time) { EasingFunction = ease });
        Shell.BeginAnimation(HeightProperty, new DoubleAnimation(h, time)
        {
            EasingFunction = ease,
            BeginTime = TimeSpan.FromMilliseconds(expanding ? 40 : 0),
        });
    }

    private static void Fade(UIElement el, double to, int ms, int delay = 0, Action? then = null)
    {
        var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)) { BeginTime = TimeSpan.FromMilliseconds(delay) };
        if (then != null) a.Completed += (_, _) => then();
        el.BeginAnimation(OpacityProperty, a);
    }
}

public partial class DesktopWindow
{
    /// <summary>Pour le mode test : survol et rebond de la première icône du dock.</summary>
    internal void TestHoverDock()
    {
        var container = DockList.ItemContainerGenerator.ContainerFromIndex(0) as DependencyObject;
        var button = container == null ? null : FindButton(container);
        if (button == null) throw new InvalidOperationException("Aucune icône dans le dock");
        Magnify(button, 1.18);
        Bounce(button);

        static Button? FindButton(DependencyObject d)
        {
            if (d is Button b) return b;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
                if (FindButton(VisualTreeHelper.GetChild(d, i)) is Button f) return f;
            return null;
        }
    }
}
