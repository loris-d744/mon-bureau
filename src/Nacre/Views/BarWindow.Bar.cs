using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Nacre.Models;
using Nacre.Services;
using static Nacre.Native.NativeMethods;

namespace Nacre.Views;

/// <summary>
/// Le mode Barre : une barre façon Windows, en bas ou en haut de l'écran, à la place du dock et des petits docks.
/// Tout son contenu est posé sur une grille invisible : une case = la moitié de la hauteur utile de la barre,
/// chaque élément a une ancre (gauche, centre, droite), un écart et une largeur en cases entières
/// (<see cref="BarLayout"/>, <see cref="BarGrid"/>). Les fenêtres ouvertes en trop se rangent derrière un bouton « plus ».
/// </summary>
public partial class BarWindow
{
    /// <summary>Le style choisi est la barre façon Windows (sinon le dock).</summary>
    public static bool IsBarMode => Theme.Current.BarMode == "bar";
    private static bool BarOnTop => Theme.Current.BarPosition == "top";
    private static bool BarFloating => Theme.Current.BarShape == "floating";
    /// <summary>Taille d'une case de la grille : la moitié de la hauteur utile de la barre (4 px de marge en haut et en bas).</summary>
    public static double Cell => (Theme.Current.BarHeight - 8) / 2;
    /// <summary>La barre et sa marge (barre flottante) : la place qu'elle prend au bord de l'écran.</summary>
    private static double BarBand => Theme.Current.BarHeight + (BarFloating ? Theme.Current.BarMargin : 0);
    /// <summary>Place gardée dans la fenêtre pour l'ombre de la barre.</summary>
    private const double BarShadowRoom = 30;
    /// <summary>Largeur d'une fenêtre ouverte affichée avec son nom, en cases (environ 160 px).</summary>
    private static int LabelCells => Math.Clamp((int)Math.Round(160 / Cell), 5, 10);
    /// <summary>Taille d'une icône dans la barre.</summary>
    private static double BarIcon => Math.Round(Cell * 2 * 0.6);

    /// <summary>Un élément posé sur la barre : son réglage, sa case (<c>host</c>) et le bouton partagé qu'elle contient.</summary>
    private sealed record BarPart(BarItem Item, Border Host, FrameworkElement? Element);

    private readonly List<BarPart> _barParts = new();
    /// <summary>Les boutons partagés (BarElements) posés sur la barre : à libérer quand on la démonte.</summary>
    private readonly HashSet<FrameworkElement> _barElements = new();
    /// <summary>Les fenêtres ouvertes montrées dans la barre (les autres sont derrière « plus »).</summary>
    private readonly ObservableCollection<DockEntry> _barRunning = new();
    /// <summary>Fenêtres non regroupées : une entrée par fenêtre, gardée tant qu'elle vit (pas de clignotement).</summary>
    private readonly Dictionary<IntPtr, DockEntry> _barSingles = new();
    private List<DockEntry> _barHidden = new();
    private List<BarItem> _barItems = new();
    private Button? _barMore;
    private bool? _barShown;
    private double _barScale = 1;
    /// <summary>Dernier calcul : nombre de cases de la barre et largeur de chaque élément (pour le mode disposition).</summary>
    private int _barCells;
    private Func<BarItem, int> _barSpanOf = _ => 0;

    // ------------------------------------------------------------ pour le mode disposition (BarEditor)

    /// <summary>
    /// Disposition en cours de modification (mode disposition) : la barre l'affiche telle quelle, à la place de
    /// <c>Settings.BarItems</c>, sans rien enregistrer. null = la disposition enregistrée.
    /// </summary>
    internal List<BarItem>? EditingItems { get; set; }
    /// <summary>Le mode disposition est ouvert sur cette barre.</summary>
    internal bool Editing => EditingItems != null;
    /// <summary>La toile de la barre : ses coordonnées sont celles de la grille (une case = <see cref="Cell"/>).</summary>
    internal Canvas BarSurface => BarCanvas;
    /// <summary>Nombre de cases de la barre au dernier placement.</summary>
    internal int BarCells => _barCells;
    /// <summary>Largeur en cases de chaque élément, telle que le dernier placement l'a comptée.</summary>
    internal Func<BarItem, int> BarSpanOf => _barSpanOf;
    /// <summary>Les éléments posés et leur case sur la toile.</summary>
    internal IEnumerable<(BarItem Item, FrameworkElement Host)> BarHosts => _barParts.Select(p => (p.Item, (FrameworkElement)p.Host));
    /// <summary>La barre vient d'être replacée (le mode disposition redessine ses repères).</summary>
    internal event Action? BarLaidOut;

    // ------------------------------------------------------------ dock ou barre

    /// <summary>Applique le style (dock ou barre) et l'apparence de la barre. Appelé à chaque changement de thème.</summary>
    private void ApplyBarTheme()
    {
        bool bar = IsBarMode;
        if (bar != _barShown)
        {
            // Au démarrage, rien ne bouge (le dock garde son petit temps d'affichage avant de se ranger)
            bool switching = _barShown != null;
            _barShown = bar;
            var dockSide = bar ? Visibility.Collapsed : Visibility.Visible;
            Shell.Visibility = LeftDock.Visibility = RightDock.Visibility = dockSide;
            BarRoot.Visibility = bar ? Visibility.Visible : Visibility.Collapsed;
            CloseFlyout();
            // La barre glisse comme le dock (même masquage automatique)
            BarRoot.RenderTransform = _slide;
            if (switching) Reveal(instant: true);
            // Les petits docks ne sont plus là : rien à surveiller pour eux
            _leftState.Covered = _rightState.Covered = false;
            if (bar) RebuildBar();
            else ClearBar();
        }
        if (!bar) return;

        bool top = BarOnTop, floating = BarFloating, labels = Theme.Current.BarLabels;
        double cell = Cell, h = 2 * cell, m = floating ? Theme.Current.BarMargin : 0;
        var res = BarRoot.Resources;
        res["BarSlot"] = h;
        res["BarSlotInner"] = h;
        res["BarButtonHeight"] = h;
        res["BarIconSize"] = BarIcon;
        res["BarLabelSlot"] = labels ? LabelCells * cell : h;
        res["BarLabelInner"] = labels ? LabelCells * cell : h;
        res["BarLabelMax"] = Math.Max(20, LabelCells * cell - BarIcon - 24);
        res["BarLabelVisibility"] = labels ? Visibility.Visible : Visibility.Collapsed;
        res["BarRunAlign"] = labels ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        res["BarRunMargin"] = labels ? new Thickness(8, 0, 0, 0) : new Thickness(0);
        res["BarTipPlacement"] = top ? System.Windows.Controls.Primitives.PlacementMode.Bottom : System.Windows.Controls.Primitives.PlacementMode.Top;

        BarRoot.Height = Theme.Current.BarHeight;
        BarRoot.VerticalAlignment = top ? VerticalAlignment.Top : VerticalAlignment.Bottom;
        BarRoot.Margin = new Thickness(m, top ? m : 0, m, top ? 0 : m);
        // Collée au bord : coins carrés, sans ombre (elle attraperait les clics juste au-dessus) ; flottante : arrondie et ombrée
        BarGlass.CornerRadius = floating ? Math.Min(Theme.Current.BarHeight / 2, 16) : 0;
        BarShadow.CornerRadius = new CornerRadius(BarGlass.CornerRadius * Glass.Roundness);
        BarShadow.Visibility = floating ? Visibility.Visible : Visibility.Collapsed;
        // Rien de peint ne dépasse le bord intérieur de la barre : l'ombre ne déborde que vers le bord de l'écran et sur les côtés,
        // dans la bande réservée (sinon ses pixels, même presque transparents, prendraient les clics des fenêtres agrandies)
        double hb = Theme.Current.BarHeight;
        BarRoot.Clip = new RectangleGeometry(top ? new Rect(-2000, -(m + 2000), 100000, m + 2000 + hb) : new Rect(-2000, 0, 100000, hb + m + 2000));
        _clockKey = null;

        _elements.ApplySize(BarIcon, Glass.Roundness, _barElements.Contains);
        foreach (var p in _barParts) FitPart(p);
        if (_barMore != null) { _barMore.Width = cell; _barMore.Height = h; ToolTipService.SetPlacement(_barMore, (System.Windows.Controls.Primitives.PlacementMode)res["BarTipPlacement"]); }
        LayoutBar();
    }

    // ------------------------------------------------------------ construction

    /// <summary>Reconstruit la barre à partir de la disposition enregistrée (à appeler quand <c>Settings.BarItems</c> change).</summary>
    public void RebuildBar()
    {
        ClearBar();
        if (!IsBarMode) return;
        _barItems = EditingItems ?? BarLayout.Sanitize(App.Current.Settings?.BarItems);
        foreach (var item in _barItems)
        {
            var host = new Border { VerticalAlignment = VerticalAlignment.Top };
            FrameworkElement? el = null;
            try
            {
                switch (item.Type)
                {
                    case BarTypes.Pinned:
                        host.Child = BarList(_pinned);
                        break;
                    case BarTypes.Running:
                        _barMore = MakeMoreButton();
                        host.Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { BarList(_barRunning), _barMore } };
                        break;
                    case BarTypes.Flex:
                    case BarTypes.Widget: // les mini-widgets arrivent plus tard : leur place reste vide
                        break;
                    case BarTypes.Search when item.Data.GetValueOrDefault("style") == "field":
                        el = MakeSearchField();
                        el.HorizontalAlignment = HorizontalAlignment.Center;
                        el.VerticalAlignment = VerticalAlignment.Center;
                        host.Child = el;
                        break;
                    default:
                        el = _elements.Create(item.Type, BarIcon);
                        _barElements.Add(el);
                        el.HorizontalAlignment = HorizontalAlignment.Center;
                        el.VerticalAlignment = VerticalAlignment.Center;
                        if (item.Type == BarTypes.Clock) SetClockLines(el, item.Data.GetValueOrDefault("lines") == "1");
                        host.Child = el;
                        break;
                }
            }
            catch (Exception ex) { App.Log(ex); }
            var part = new BarPart(item, host, el);
            _barParts.Add(part);
            BarCanvas.Children.Add(host);
            FitPart(part);
        }
        LayoutBar();
    }

    /// <summary>Démonte la barre : les boutons partagés ne sont plus rafraîchis (ceux des petits docks, si.)</summary>
    private void ClearBar()
    {
        _elements.ReleaseAll(_barElements.Contains);
        _barElements.Clear();
        foreach (var p in _barParts)
            if (p.Host.Child is ItemsControl ic) ic.ItemsSource = null;
            else if (p.Host.Child is StackPanel sp) foreach (var list in sp.Children.OfType<ItemsControl>()) list.ItemsSource = null;
        _barParts.Clear();
        BarCanvas.Children.Clear();
        _barRunning.Clear();
        _barSingles.Clear();
        _barHidden.Clear();
        _barMore = null;
    }

    /// <summary>La recherche en forme de champ (réglage de l'élément « Recherche ») : un clic ouvre la recherche.</summary>
    private Button MakeSearchField()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) };
        row.Children.Add(GlyphText("", 14));
        row.Children.Add(new TextBlock
        {
            Text = "Rechercher", FontSize = 13, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
            Foreground = new SolidColorBrush(Color.FromArgb(0xB3, 255, 255, 255)), TextTrimming = TextTrimming.CharacterEllipsis,
        });
        var field = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(0x1F, 255, 255, 255)), BorderBrush = new SolidColorBrush(Color.FromArgb(0x30, 255, 255, 255)),
            BorderThickness = new Thickness(1), Child = row, HorizontalAlignment = HorizontalAlignment.Left,
        };
        var b = new Button { Style = (Style)FindResource("Flat"), Content = field, Focusable = false, ToolTip = "Rechercher" };
        ToolTipService.SetInitialShowDelay(b, 250);
        var lit = new SolidColorBrush(Color.FromArgb(0x2E, 255, 255, 255));
        var rest = field.Background;
        b.MouseEnter += (_, _) => field.Background = lit;
        b.MouseLeave += (_, _) => field.Background = rest;
        b.Click += (_, _) => App.Current.ToggleSearch();
        return b;
    }

    /// <summary>L'heure sur une ligne (heure et date côte à côte) ou sur deux (date dessous).</summary>
    private static void SetClockLines(FrameworkElement clock, bool oneLine)
    {
        if (clock is not Button { Content: Border { Child: StackPanel p } }) return;
        p.Orientation = oneLine ? Orientation.Horizontal : Orientation.Vertical;
        foreach (var t in p.Children.OfType<TextBlock>().Skip(1))
        {
            t.Margin = oneLine ? new Thickness(8, 0, 0, 0) : new Thickness(0);
            t.VerticalAlignment = VerticalAlignment.Center;
        }
    }

    private ItemsControl BarList(ObservableCollection<DockEntry> source) => new()
    {
        ItemTemplate = (DataTemplate)FindResource("BarIcon"),
        ItemsPanel = (ItemsPanelTemplate)FindResource("Row"),
        ItemsSource = source,
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>
    /// Met un bouton partagé à la taille de ses cases : toute la hauteur utile, sa largeur en cases.
    /// L'heure garde sa largeur naturelle (réduite si la barre est basse).
    /// </summary>
    private static void FitPart(BarPart p)
    {
        double cell = Cell, h = 2 * cell;
        p.Host.Height = h;
        var el = p.Element;
        if (el == null) return;
        // Barre en haut : bulles d'aide sous les boutons
        ToolTipService.SetPlacement(el, BarOnTop ? System.Windows.Controls.Primitives.PlacementMode.Bottom : System.Windows.Controls.Primitives.PlacementMode.Top);
        switch (p.Item.Type)
        {
            case BarTypes.Clock:
                el.LayoutTransform = null;
                el.Height = double.NaN;
                el.Width = double.NaN;
                if (el is Button { Content: Border hv }) hv.Height = double.NaN;
                el.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                double k = el.DesiredSize.Height > h - 2 ? (h - 2) / el.DesiredSize.Height : 1;
                if (k < 1) el.LayoutTransform = new ScaleTransform(k, k);
                break;
            case BarTypes.Separator:
                el.Width = Math.Max(1, p.Item.Span) * cell;
                el.Height = h;
                if (el is Border { Child: Border line }) line.Height = h * 0.6;
                break;
            default:
                el.Width = Math.Max(1, p.Item.Span) * cell;
                el.Height = h;
                if (el is Button { Content: Border hover })
                {
                    hover.Width = Math.Max(1, el.Width - 4);
                    hover.Height = h - 4;
                    hover.CornerRadius = new CornerRadius(6 * Glass.Roundness);
                    if (p.Item.Type == BarTypes.ShowDesktop) hover.CornerRadius = new CornerRadius(0);
                    // Le champ de recherche : une pilule un peu moins haute que la barre
                    if (p.Item.Type == BarTypes.Search && p.Item.Data.GetValueOrDefault("style") == "field")
                    {
                        hover.Width = Math.Max(1, el.Width - 8);
                        hover.Height = h - 10;
                        hover.CornerRadius = new CornerRadius((h - 10) / 2 * Glass.Roundness);
                    }
                }
                break;
        }
    }

    // ------------------------------------------------------------ placement sur la grille

    /// <summary>Les fenêtres ouvertes à montrer, regroupées par appli ou une par fenêtre (réglage « BarGroupWindows »).</summary>
    private List<DockEntry> BarRunningEntries()
    {
        var list = new List<DockEntry>();
        bool group = Theme.Current.BarGroupWindows;
        var alive = new HashSet<IntPtr>();
        foreach (var r in _running)
        {
            if (_removing.Contains(r)) continue;
            if (group || r.Windows.Count <= 1) { list.Add(r); continue; }
            foreach (var hw in r.Windows)
            {
                alive.Add(hw);
                if (!_barSingles.TryGetValue(hw, out var s))
                    _barSingles[hw] = s = new DockEntry { Key = r.Key + "#" + hw, IsNew = _ready };
                s.App = r.App;
                s.Icon = r.Icon;
                s.ExePath = r.ExePath;
                s.Aumid = r.Aumid;
                var title = WindowTracker.TitleOf(hw);
                s.Name = string.IsNullOrWhiteSpace(title) ? r.Name : title;
                if (s.Windows.Count != 1 || s.Windows[0] != hw) { s.Windows.Clear(); s.Windows.Add(hw); }
                s.IsRunning = true;
                s.IsActive = hw == _lastForeground && !WindowTracker.IsMinimized(hw);
                list.Add(s);
            }
        }
        foreach (var gone in _barSingles.Keys.Where(k => !alive.Contains(k)).ToList()) _barSingles.Remove(gone);
        return list;
    }

    /// <summary>Largeur en cases de chaque élément. Les fenêtres ouvertes : <paramref name="perWindow"/> cases chacune.</summary>
    private int BarSpan(BarItem i, int windows, int perWindow)
    {
        switch (i.Type)
        {
            case BarTypes.Pinned:
                bool labels = Theme.Current.BarLabels;
                int pinned = _pinned.Sum(p => labels && p.IsRunning ? perWindow : 2);
                // Mode disposition : même vide, la liste garde une place pour qu'on puisse la saisir
                return Editing ? Math.Max(2, pinned) : pinned;
            case BarTypes.Running:
                return Editing ? Math.Max(2, windows * perWindow) : windows * perWindow;
            case BarTypes.Flex:
                return 0;
            case BarTypes.Widget:
                // Les mini-widgets ne s'affichent pas encore (tâche 6) : seul le mode disposition leur donne leur place
                return Editing ? Math.Clamp(i.Span, 3, 8) : 0;
            case BarTypes.Clock:
                var part = _barParts.FirstOrDefault(p => p.Item == i);
                if (part?.Element is not FrameworkElement el) return i.Span;
                // On ne remesure que si le texte de l'heure ou la taille des cases a changé (pas à chaque tour de 400 ms)
                string key = ClockKey(el) + "|" + Cell + "|" + i.Span;
                if (key == _clockKey) return _clockSpan;
                el.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                _clockKey = key;
                return _clockSpan = Math.Max(i.Span, (int)Math.Ceiling((el.DesiredSize.Width + 4) / Cell));
            default:
                // Un bouton masqué (la cloche quand elle est désactivée) ne prend pas de place
                var own = _barParts.FirstOrDefault(p => p.Item == i)?.Element;
                return own?.Visibility == Visibility.Collapsed ? 0 : Math.Max(1, i.Span);
        }
    }

    private string? _clockKey;
    private int _clockSpan;

    /// <summary>Les textes affichés par l'heure (heure, date et si la date se voit) et sa disposition (une ou deux lignes).</summary>
    private static string ClockKey(FrameworkElement el) =>
        el is Button { Content: Border { Child: Panel p } } ? string.Join("|", p.Children.OfType<TextBlock>().Select(t => t.Text + t.Visibility)) + "|" + (p as StackPanel)?.Orientation : "";

    /// <summary>
    /// Pose chaque élément à sa case (<see cref="BarGrid.Arrange"/>). Appelé quand les fenêtres ouvertes changent
    /// (<c>RefreshDock</c>), quand la taille change et quand le thème change.
    /// </summary>
    private void LayoutBar()
    {
        if (!IsBarMode || _barParts.Count == 0) return;
        double cell = Cell, h = 2 * cell;
        bool labels = Theme.Current.BarLabels;
        int per = labels ? LabelCells : 2;
        var runAll = BarRunningEntries();

        double screen = ActualWidth > 0 ? ActualWidth : SystemParameters.PrimaryScreenWidth;
        double avail = screen - 2 * (BarFloating ? Theme.Current.BarMargin : 0);
        int total = Math.Max(6, (int)Math.Floor((avail - 8) / cell));
        int Span(BarItem i) => BarSpan(i, runAll.Count, per);
        // En mode disposition, toute la largeur est offerte (sinon on ne pourrait rien poser dans le vide)
        bool fit = Theme.Current.BarWidth == "fit" && !Editing;
        if (fit)
        {
            // Ajustée au contenu : juste la place des éléments, avec une case entre deux groupes
            int groups = _barItems.Select(i => i.Anchor).Distinct().Count(a => _barItems.Any(i => i.Anchor == a && i.Type != BarTypes.Flex && i.Gap + Span(i) > 0));
            int natural = _barItems.Where(i => i.Type != BarTypes.Flex).Sum(i => Math.Max(0, i.Gap) + Span(i)) + Math.Max(0, groups - 1) * 2;
            total = Math.Min(total, Math.Max(4, natural));
        }

        var arr = BarGrid.Arrange(_barItems, Span, total, per);
        _barCells = total;
        _barSpanOf = Span;
        var at = arr.Places.ToDictionary(p => p.Id);

        // Fenêtres ouvertes : celles qui tiennent, puis le bouton « plus » pour les autres
        int shown = Math.Min(arr.RunningShown, runAll.Count);
        SyncRunning(runAll.Take(shown).ToList());
        _barHidden = runAll.Skip(shown).ToList();
        if (_barMore != null)
        {
            _barMore.Visibility = _barHidden.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            _barMore.ToolTip = _barHidden.Count > 1 ? T("{0} autres fenêtres", _barHidden.Count) : T("{0} autre fenêtre", _barHidden.Count);
        }

        int cells = Math.Max(total, arr.Places.Count == 0 ? 0 : arr.Places.Max(p => p.Start + p.Span));
        foreach (var p in _barParts)
        {
            if (!at.TryGetValue(p.Item.Id, out var place)) { p.Host.Visibility = Visibility.Collapsed; continue; }
            p.Host.Visibility = place.Span > 0 ? Visibility.Visible : Visibility.Collapsed;
            p.Host.Width = place.Span * cell;
            p.Host.Height = h;
            Canvas.SetLeft(p.Host, place.Start * cell);
            Canvas.SetTop(p.Host, 0);
        }
        BarCanvas.Width = cells * cell;
        BarCanvas.Height = h;
        BarCanvas.HorizontalAlignment = HorizontalAlignment.Center;
        BarCanvas.VerticalAlignment = VerticalAlignment.Center;
        // Même ainsi trop large : toute la barre se réduit d'un bloc
        if (Math.Abs(arr.Scale - _barScale) > 0.001)
        {
            _barScale = arr.Scale;
            BarCanvas.LayoutTransform = arr.Scale < 1 ? new ScaleTransform(arr.Scale, arr.Scale) : null;
        }
        BarRoot.HorizontalAlignment = fit ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
        BarRoot.Width = fit ? cells * cell * Math.Min(1, arr.Scale) + cell : double.NaN;
        BarLaidOut?.Invoke();
    }

    /// <summary>Met la liste affichée à jour sans tout recréer (les icônes déjà là ne clignotent pas).</summary>
    private void SyncRunning(List<DockEntry> target)
    {
        for (int i = _barRunning.Count - 1; i >= 0; i--)
            if (!target.Contains(_barRunning[i])) _barRunning.RemoveAt(i);
        for (int i = 0; i < target.Count; i++)
        {
            int idx = _barRunning.IndexOf(target[i]);
            if (idx == i) continue;
            if (idx >= 0) _barRunning.Move(idx, i);
            else _barRunning.Insert(i, target[i]);
        }
    }

    // ------------------------------------------------------------ bouton « plus »

    private Button MakeMoreButton()
    {
        var b = new Button
        {
            Style = (Style)FindResource("Flat"), Focusable = false, Visibility = Visibility.Collapsed,
            Content = GlyphText("", 14), VerticalAlignment = VerticalAlignment.Center,
        };
        ToolTipService.SetInitialShowDelay(b, 250);
        ToolTipService.SetPlacement(b, BarOnTop ? System.Windows.Controls.Primitives.PlacementMode.Bottom : System.Windows.Controls.Primitives.PlacementMode.Top);
        b.Click += (_, _) => ToggleFlyout("more", () => (MoreBody(), null), b);
        return b;
    }

    /// <summary>Le volet du bouton « plus » : les fenêtres ouvertes qui n'ont pas de place dans la barre.</summary>
    private FrameworkElement MoreBody()
    {
        var panel = new StackPanel { Width = 300, Margin = new Thickness(14) };
        panel.Children.Add(new TextBlock { Text = T("Autres fenêtres ouvertes"), FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromArgb(0xB3, 255, 255, 255)), Margin = new Thickness(6, 0, 0, 8) });
        var scroll = new ScrollViewer { MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = new StackPanel() };
        var list = (StackPanel)scroll.Content;
        foreach (var d in _barHidden)
        {
            var row = new DockPanel { Margin = new Thickness(10, 0, 10, 0) };
            var icon = new Image { Source = d.Icon, Width = 22, Height = 22, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.Fant);
            DockPanel.SetDock(icon, Dock.Left);
            row.Children.Add(icon);
            row.Children.Add(new TextBlock { Text = d.Name, FontSize = 14, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            var b = new Button
            {
                Style = (Style)FindResource("Flat"), Height = 40, Margin = new Thickness(0, 0, 0, 2),
                Content = new Border { Width = 300, Height = 40, CornerRadius = new CornerRadius(12), Background = d.IsActive ? (Brush)FindResource("AccentSoft") : Brushes.Transparent, Child = row },
            };
            var entry = d;
            b.Click += (_, _) => { CloseFlyout(); Activate(entry); };
            list.Children.Add(b);
        }
        panel.Children.Add(scroll);
        return panel;
    }

    /// <summary>Met les fenêtres d'une entrée au premier plan (ou lance l'appli si elle n'en a pas).</summary>
    private void Activate(DockEntry d)
    {
        if (d.Windows.Count == 0) { LaunchNew(d); return; }
        foreach (var hw in d.Windows.Where(WindowTracker.IsMinimized)) ShowWindow(hw, SW_RESTORE);
        SetForegroundWindow(d.Windows[^1]);
        _lastForeground = d.Windows[^1];
    }

    // ------------------------------------------------------------ à l'écran

    /// <summary>Rectangle de la barre à l'écran, en pixels (pour l'éditeur et le masquage automatique).</summary>
    public Rect BarScreenRect()
    {
        var tl = BarRoot.PointToScreen(new Point(0, 0));
        var br = BarRoot.PointToScreen(new Point(BarRoot.ActualWidth, BarRoot.ActualHeight));
        return new Rect(tl, br);
    }

    /// <summary>
    /// Mode Barre : là d'où le panneau des applis se déplie, en pixels. Au-dessus de la barre si elle est en bas,
    /// en bas de l'écran si elle est en haut (le panneau ne passe jamais sous la barre).
    /// </summary>
    private Rect PanelOrigin()
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        double sw = GetSystemMetrics(SM_CXSCREEN), sh = GetSystemMetrics(SM_CYSCREEN);
        double w = 460 * dpi.DpiScaleX, h = Theme.Current.BarHeight * dpi.DpiScaleY;
        double bottom = sh - 12 * dpi.DpiScaleY;
        if (!BarOnTop && IsLoaded && BarRoot.ActualWidth > 0)
        {
            var bar = BarScreenRect();
            bar.Offset(0, -_slide.Y * dpi.DpiScaleY);
            bottom = bar.Top - 10 * dpi.DpiScaleY;
        }
        return new Rect((sw - w) / 2, bottom - h, w, h);
    }

    // ------------------------------------------------------------ mode test

    /// <summary>Résumé de la barre (pour vérifier les places et le bouton « plus »).</summary>
    internal string TestBar()
    {
        if (!IsBarMode) return "mode dock";
        var parts = _barParts.Select(p => $"{p.Item.Type}@{(p.Host.Visibility == Visibility.Visible ? Canvas.GetLeft(p.Host) / Cell : -1):0}+{p.Host.Width / Cell:0}");
        return $"case {Cell:0.#} px, échelle {_barScale:0.##}, ouvertes {_barRunning.Count} (+{_barHidden.Count} derrière « plus ») ; " + string.Join(" ", parts);
    }
}
