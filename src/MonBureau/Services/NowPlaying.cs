using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.Control;

namespace MonBureau.Services;

/// <summary>
/// Le morceau en cours (Spotify, Apple Music, un navigateur…), via les commandes multimédias de Windows.
/// Un seul suivi pour tout MonBureau (widget Musique et Dynamic Island) ; il démarre au premier abonné.
/// </summary>
public static class NowPlaying
{
    private static GlobalSystemMediaTransportControlsSessionManager? _mgr;
    private static GlobalSystemMediaTransportControlsSession? _session;
    private static bool _started;
    private static event Action? _changed;

    public static string? Title { get; private set; }
    public static string? Artist { get; private set; }
    public static ImageSource? Art { get; private set; }
    public static bool Playing { get; private set; }
    /// <summary>Position et durée du morceau, quand l'appli les donne.</summary>
    public static TimeSpan Position { get; private set; }
    public static TimeSpan Duration { get; private set; }
    private static DateTime _positionAt;

    /// <summary>Prévenu (sur le fil de l'interface) quand le morceau ou la lecture change.</summary>
    public static event Action? Changed
    {
        add { _changed += value; if (!_started) { _started = true; _ = InitAsync(); } }
        remove => _changed -= value;
    }

    /// <summary>Position estimée maintenant (elle avance toute seule pendant la lecture).</summary>
    public static TimeSpan LivePosition => Playing && Duration > TimeSpan.Zero
        ? TimeSpan.FromTicks(Math.Min(Duration.Ticks, (Position + (DateTime.Now - _positionAt)).Ticks))
        : Position;

    private static async Task InitAsync()
    {
        try
        {
            _mgr = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            _mgr.CurrentSessionChanged += (_, _) => Hook();
            Hook();
        }
        catch (Exception ex) { App.Log(ex); }
    }

    private static void Hook()
    {
        if (_session != null)
        {
            _session.MediaPropertiesChanged -= OnProps;
            _session.PlaybackInfoChanged -= OnPlayback;
            _session.TimelinePropertiesChanged -= OnTimeline;
        }
        _session = _mgr?.GetCurrentSession();
        if (_session != null)
        {
            _session.MediaPropertiesChanged += OnProps;
            _session.PlaybackInfoChanged += OnPlayback;
            _session.TimelinePropertiesChanged += OnTimeline;
        }
        _ = UpdateAsync();
    }

    private static void OnProps(GlobalSystemMediaTransportControlsSession s, MediaPropertiesChangedEventArgs e) => _ = UpdateAsync();
    private static void OnPlayback(GlobalSystemMediaTransportControlsSession s, PlaybackInfoChangedEventArgs e) => _ = UpdateAsync(artToo: false);
    private static void OnTimeline(GlobalSystemMediaTransportControlsSession s, TimelinePropertiesChangedEventArgs e) => _ = UpdateAsync(artToo: false);

    private static async Task UpdateAsync(bool artToo = true)
    {
        try
        {
            if (_demo) return;
            var s = _session;
            if (s == null) { Title = Artist = null; Art = null; Playing = false; Raise(); return; }
            Playing = s.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            try
            {
                var tl = s.GetTimelineProperties();
                Duration = tl.EndTime - tl.StartTime;
                Position = tl.Position;
                _positionAt = tl.LastUpdatedTime.LocalDateTime;
                if (_positionAt > DateTime.Now || _positionAt < DateTime.Now.AddHours(-1)) _positionAt = DateTime.Now;
            }
            catch { Duration = TimeSpan.Zero; }
            if (artToo || Title == null)
            {
                var props = await s.TryGetMediaPropertiesAsync();
                var title = props?.Title;
                if (title != Title || Art == null)
                {
                    Art = null;
                    if (props?.Thumbnail != null)
                    {
                        using var ras = await props.Thumbnail.OpenReadAsync();
                        using var stream = ras.AsStreamForRead();
                        var ms = new MemoryStream();
                        await stream.CopyToAsync(ms);
                        ms.Position = 0;
                        var bmp = new BitmapImage();
                        bmp.BeginInit();
                        bmp.CacheOption = BitmapCacheOption.OnLoad;
                        bmp.StreamSource = ms;
                        bmp.DecodePixelWidth = 300; // assez pour le widget, peu de mémoire
                        bmp.EndInit();
                        bmp.Freeze();
                        Art = bmp;
                    }
                }
                Title = string.IsNullOrWhiteSpace(title) ? null : title;
                Artist = props?.Artist;
            }
            Raise();
        }
        catch { }
    }

    private static bool _demo;

    /// <summary>Mode vitrine : un morceau de démonstration à la place de ce qui joue vraiment (null : retour au vrai).</summary>
    internal static void SetDemo(string? title, string? artist)
    {
        _demo = title != null;
        Title = title;
        Artist = artist;
        Art = null;
        Playing = title != null;
        Duration = title != null ? TimeSpan.FromSeconds(204) : TimeSpan.Zero;
        Position = TimeSpan.FromSeconds(72);
        _positionAt = DateTime.Now;
        if (title == null) _ = UpdateAsync();
        Raise();
    }

    private static void Raise() => App.Current?.Dispatcher.BeginInvoke(() => _changed?.Invoke());

    public static void Toggle() => _ = _session?.TryTogglePlayPauseAsync().AsTask();
    public static void Next() => _ = _session?.TrySkipNextAsync().AsTask();
    public static void Previous() => _ = _session?.TrySkipPreviousAsync().AsTask();
}
