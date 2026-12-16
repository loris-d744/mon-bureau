using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using MonBureau.Services;

namespace MonBureau.Views;

/// <summary>Le cadre « verre » d'un widget posé sur le bureau, avec ses commandes de mise en place.</summary>
public sealed class WidgetHost : Grid
{
    public Widget Widget { get; }
    public WidgetConfig Config => Widget.Config;

    private readonly Glass _glass;
    private readonly Border _content;
    private readonly Border _outline, _shadow;
    private readonly Button _remove;
    private readonly Border _grip;
    private readonly System.Windows.Controls.Viewbox _zoom;

    /// <summary>On tire le coin : nouvelle échelle voulue (l'hôte vérifie la place), puis fin du geste.</summary>
    public event Action<WidgetHost, double>? Resizing;
    public event Action<WidgetHost>? Resized;

    public event Action<WidgetHost>? RemoveRequested;

    public WidgetHost(Widget widget)
    {
        Widget = widget;
        // Ombre sur un calque à part : posée sur le widget entier, elle flouterait son contenu
        _shadow = new Border
        {
            CornerRadius = new CornerRadius(26), Background = new SolidColorBrush(Color.FromArgb(0xC0, 0, 0, 0)), IsHitTestVisible = false,
            Effect = new DropShadowEffect { BlurRadius = 30, ShadowDepth = 8, Direction = 270, Opacity = 0.32 },
        };
        Children.Add(_shadow);
        _content = new Border { Padding = new Thickness(18) };
        // Le contenu est dessiné à sa taille normale puis agrandi ou réduit d'un bloc (texte net à toute taille)
        _zoom = new System.Windows.Controls.Viewbox { Stretch = Stretch.Uniform, Child = _content };
        _glass = new Glass { CornerRadius = 26, Body = _zoom };
        Children.Add(_glass);
        Loaded += (_, _) => { Services.Theme.Changed += OnTheme; OnTheme(); };
        Unloaded += (_, _) => Services.Theme.Changed -= OnTheme;

        _outline = new Border
        {
            CornerRadius = new CornerRadius(26), BorderThickness = new Thickness(2.5),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0xCC, 255, 255, 255)), Visibility = Visibility.Collapsed, IsHitTestVisible = false,
        };
        Children.Add(_outline);

        _remove = new Button
        {
            Style = (Style)Application.Current.Resources["Flat"], Width = 30, Height = 30, Margin = new Thickness(-9, -9, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, ToolTip = "Retirer le widget",
            Visibility = Visibility.Collapsed,
            Content = new Border
            {
                Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Background = new SolidColorBrush(Color.FromRgb(0x3A, 0x3D, 0x48)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x80, 255, 255, 255)), BorderThickness = new Thickness(1),
                Child = new TextBlock { Text = "", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 12, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            },
        };
        _remove.Click += (_, _) => RemoveRequested?.Invoke(this);
        Children.Add(_remove);

        // Poignée en bas à droite (mode disposition) : on la tire pour agrandir ou réduire le widget
        _grip = new Border
        {
            Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Margin = new Thickness(0, 0, -9, -9),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
            Background = new SolidColorBrush(Color.FromRgb(0x3A, 0x3D, 0x48)), BorderBrush = new SolidColorBrush(Color.FromArgb(0x80, 255, 255, 255)), BorderThickness = new Thickness(1),
            Cursor = System.Windows.Input.Cursors.SizeNWSE, ToolTip = "Tirer pour agrandir ou réduire", Visibility = Visibility.Collapsed,
            Child = new TextBlock { Text = "\uE740", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 12, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        _grip.MouseLeftButtonDown += (_, e) => { _grip.CaptureMouse(); e.Handled = true; };
        _grip.MouseMove += (_, e) =>
        {
            if (!_grip.IsMouseCaptured) return;
            var p = e.GetPosition(this);
            var b = BaseSize;
            // Le coin suit la souris, le widget garde ses proportions
            double s = Math.Max(p.X / b.Width, p.Y / b.Height);
            s = Math.Round(Math.Clamp(s, MinScale, MaxScale) / 0.05) * 0.05;
            if (Math.Abs(s - Config.Scale) > 0.001) Resizing?.Invoke(this, s);
            e.Handled = true;
        };
        _grip.MouseLeftButtonUp += (_, e) => { if (_grip.IsMouseCaptured) { _grip.ReleaseMouseCapture(); Resized?.Invoke(this); } e.Handled = true; };
        Children.Add(_grip);

        widget.ContentChanged += Rebuild;
        ApplySize();
        Rebuild();
    }

    public const double MinScale = 0.6, MaxScale = 2.2;

    /// <summary>Taille du format choisi (petit, moyen, grand), avant agrandissement.</summary>
    public Size BaseSize => Widget.SizeOf(Config.Size);

    public double Scale => Math.Clamp(Config.Scale <= 0 ? 1 : Config.Scale, MinScale, MaxScale);

    public Size PixelSize => new(BaseSize.Width * Scale, BaseSize.Height * Scale);

    public void ApplySize()
    {
        var s = PixelSize;
        Width = s.Width;
        Height = s.Height;
        _content.Width = BaseSize.Width;
        _content.Height = BaseSize.Height;
        _glass.CornerRadius = 26 * Scale;
        UpdateRadius();
    }

    private void UpdateRadius() => _shadow.CornerRadius = _outline.CornerRadius = new CornerRadius(26 * Glass.Roundness * Scale);

    public void Rebuild()
    {
        try { _content.Child = Widget.Build(); }
        catch (Exception ex) { App.Log(ex); _content.Child = new TextBlock { Text = "Erreur du widget", Foreground = Brushes.White }; }
    }

    /// <summary>Mode disposition : contour, bouton retirer, contenu non cliquable (on peut le saisir partout).</summary>
    /// <summary>Arrondi choisi dans « Personnaliser » : l'ombre et le contour suivent le verre.</summary>
    private void OnTheme()
    {
        UpdateRadius();
        // Nouvelle couleur du thème : le widget se redessine avec elle
        var accent = Application.Current.Resources["Accent"];
        if (_accent != null && !ReferenceEquals(accent, _accent)) Rebuild();
        _accent = accent;
    }

    private object? _accent;

    public void SetEditing(bool editing)
    {
        _remove.Visibility = _grip.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
        _outline.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
        _content.IsHitTestVisible = !editing;
        Background = editing ? Brushes.Transparent : null;
        Cursor = editing ? System.Windows.Input.Cursors.SizeAll : null;
        SetInvalid(false);
    }

    /// <summary>En rouge quand la position visée chevauche quelque chose.</summary>
    public void SetInvalid(bool invalid)
    {
        _outline.BorderBrush = invalid
            ? new SolidColorBrush(Color.FromRgb(0xFF, 0x5A, 0x5A))
            : new SolidColorBrush(Color.FromArgb(0xCC, 255, 255, 255));
    }
}
