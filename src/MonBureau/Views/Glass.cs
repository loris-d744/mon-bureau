using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace MonBureau.Views;

/// <summary>
/// Surface « verre liquide » : le fond d'écran situé derrière est flouté et éclairci,
/// avec un liseré lumineux et un reflet en haut, comme le verre de macOS / iOS.
/// Le flou est fait à partir de l'image de fond du bureau (<see cref="Backdrop"/>).
/// </summary>
[ContentProperty(nameof(Body))]
public class Glass : Grid
{
    /// <summary>L'élément qui sert de fond (l'image du bureau).</summary>
    public static FrameworkElement? Backdrop { get; set; }

    public static readonly DependencyProperty CornerRadiusProperty = DependencyProperty.Register(
        nameof(CornerRadius), typeof(double), typeof(Glass),
        new FrameworkPropertyMetadata(28.0, (d, _) => ((Glass)d).UpdateShape()));

    public double CornerRadius { get => (double)GetValue(CornerRadiusProperty); set => SetValue(CornerRadiusProperty, value); }

    public static readonly DependencyProperty TintProperty = DependencyProperty.Register(
        nameof(Tint), typeof(double), typeof(Glass), new FrameworkPropertyMetadata(1.0, (d, _) => ((Glass)d).UpdateTint()));

    /// <summary>Intensité du voile blanc (1 = normal, plus haut = verre plus dépoli).</summary>
    public double Tint { get => (double)GetValue(TintProperty); set => SetValue(TintProperty, value); }

    private const double Bleed = 48; // le flou déborde pour ne pas assombrir les bords
    private readonly Rectangle _back;
    private readonly VisualBrush _brush;
    private readonly Border _tint, _rim, _shine;
    private UIElement? _body;

    public Glass()
    {
        _brush = new VisualBrush { ViewboxUnits = BrushMappingMode.Absolute, Stretch = Stretch.Fill, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top };
        _back = new Rectangle
        {
            Margin = new Thickness(-Bleed),
            Fill = _brush,
            Effect = new BlurEffect { Radius = 38, KernelType = KernelType.Gaussian, RenderingBias = RenderingBias.Performance },
            IsHitTestVisible = false,
        };
        _tint = new Border { IsHitTestVisible = false };
        _shine = new Border
        {
            IsHitTestVisible = false,
            Background = new LinearGradientBrush(
                new GradientStopCollection { new(Color.FromArgb(0x2E, 255, 255, 255), 0), new(Color.FromArgb(0x00, 255, 255, 255), 0.45) },
                new Point(0, 0), new Point(0, 1)),
        };
        _rim = new Border
        {
            IsHitTestVisible = false,
            BorderThickness = new Thickness(1.2),
            BorderBrush = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new(Color.FromArgb(0xC0, 255, 255, 255), 0),
                    new(Color.FromArgb(0x26, 255, 255, 255), 0.38),
                    new(Color.FromArgb(0x14, 255, 255, 255), 0.62),
                    new(Color.FromArgb(0x70, 255, 255, 255), 1),
                },
                new Point(0, 0), new Point(1, 1)),
        };
        Children.Add(_back);
        Children.Add(_tint);
        Children.Add(_shine);
        Children.Add(_rim);
        UpdateTint();
        UpdateShape();
        SizeChanged += (_, _) => { UpdateShape(); UpdateBackdrop(); };
        LayoutUpdated += (_, _) => UpdateBackdrop();
    }

    /// <summary>Le contenu posé sur le verre.</summary>
    public UIElement? Body
    {
        get => _body;
        set
        {
            if (_body != null) Children.Remove(_body);
            _body = value;
            if (value != null) Children.Insert(3, value); // sous le liseré
        }
    }

    private void UpdateTint()
    {
        byte top = (byte)Math.Clamp(0x2A * Tint, 0, 255), bottom = (byte)Math.Clamp(0x12 * Tint, 0, 255);
        _tint.Background = new LinearGradientBrush(
            new GradientStopCollection
            {
                new(Color.FromArgb(top, 255, 255, 255), 0),
                new(Color.FromArgb(bottom, 255, 255, 255), 1),
            },
            new Point(0, 0), new Point(0, 1));
    }

    private void UpdateShape()
    {
        var r = new System.Windows.CornerRadius(CornerRadius);
        _tint.CornerRadius = _rim.CornerRadius = _shine.CornerRadius = r;
        Clip = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight), CornerRadius, CornerRadius);
    }

    private Rect _lastView;

    /// <summary>Recadre le fond flouté sur la portion d'écran située derrière le verre.</summary>
    private void UpdateBackdrop()
    {
        if (Backdrop == null || ActualWidth <= 0 || !IsVisible || PresentationSource.FromVisual(this) == null || PresentationSource.FromVisual(Backdrop) == null) return;
        Point p;
        try
        {
            p = SameWindow()
                ? TransformToVisual(Backdrop).Transform(new Point(-Bleed, -Bleed))
                // Autre fenêtre (le dock) : on passe par la position à l'écran
                : Backdrop.PointFromScreen(PointToScreen(new Point(-Bleed, -Bleed)));
        }
        catch { return; }
        var view = new Rect(p, new Size(ActualWidth + 2 * Bleed, ActualHeight + 2 * Bleed));
        if (view == _lastView) return;
        _lastView = view;
        if (_brush.Visual != Backdrop) _brush.Visual = Backdrop;
        _brush.Viewbox = view;
    }

    private bool SameWindow() => Window.GetWindow(this) is Window w && Window.GetWindow(Backdrop!) == w;
}

/// <summary>Animation à ressort (rebond léger à l'arrivée), façon Apple.</summary>
public sealed class SpringEase : EasingFunctionBase
{
    public static readonly DependencyProperty DampingProperty = DependencyProperty.Register(nameof(Damping), typeof(double), typeof(SpringEase), new PropertyMetadata(7.0));
    public static readonly DependencyProperty FrequencyProperty = DependencyProperty.Register(nameof(Frequency), typeof(double), typeof(SpringEase), new PropertyMetadata(9.5));

    public SpringEase() => EasingMode = EasingMode.EaseIn; // la courbe est utilisée telle quelle

    /// <summary>Amortissement : plus haut = moins de rebond.</summary>
    public double Damping { get => (double)GetValue(DampingProperty); set => SetValue(DampingProperty, value); }
    /// <summary>Fréquence d'oscillation.</summary>
    public double Frequency { get => (double)GetValue(FrequencyProperty); set => SetValue(FrequencyProperty, value); }

    protected override double EaseInCore(double t) => 1 - Math.Exp(-Damping * t) * Math.Cos(Frequency * t);

    protected override Freezable CreateInstanceCore() => new SpringEase();
}
