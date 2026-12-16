using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;

namespace MonBureau.Models;

public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    protected void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>Une application du menu Démarrer.</summary>
public sealed class AppItem : Observable
{
    /// <summary>Chemin dans shell:AppsFolder (AUMID ou chemin d'exe).</summary>
    public required string AppPath { get; init; }
    public required string Name { get; init; }
    public string Id => "app:" + AppPath;

    /// <summary>Si cette appli vient d'un « jeu » reclassé (ex. Wallpaper Engine sur Steam).</summary>
    public string? SourceGameId { get; init; }
    public string HideId => SourceGameId ?? Id;

    private bool _running;
    /// <summary>Une fenêtre de cette appli est ouverte (point sous l'icône du dock).</summary>
    public bool IsRunning { get => _running; set => Set(ref _running, value); }

    /// <summary>Affichée dans « Mes applis ».</summary>
    public bool IsHome { get; set; }

    private ImageSource? _icon;
    public ImageSource? Icon { get => _icon; set => Set(ref _icon, value); }

    public string Initial => Name.Length > 0 ? Name[..1].ToUpperInvariant() : "?";
}

public enum Platform { Steam, Epic, Rockstar, GOG, Xbox, NonOfficiel, Autre }

/// <summary>Un jeu, installé ou seulement présent dans une bibliothèque.</summary>
public sealed class GameItem : Observable
{
    public required string Id { get; init; }
    public required string Name { get; set; }
    public required Platform Platform { get; init; }

    public bool Installed { get; set; }
    public string? InstallDir { get; set; }

    /// <summary>Ce qu'on ouvre pour lancer le jeu (URI steam://, exe…).</summary>
    public string? LaunchTarget { get; set; }
    public string? LaunchWorkingDir { get; set; }
    public string? LaunchArguments { get; set; }
    /// <summary>Ce qu'on ouvre pour installer le jeu s'il ne l'est pas.</summary>
    public string? InstallTarget { get; set; }

    public int SteamAppId { get; set; }
    public string? CoverUrl { get; set; }
    public string? HeroUrl { get; set; }
    public string? LocalCoverPath { get; set; }
    public string? LocalHeroPath { get; set; }
    public string? LogoUrl { get; set; }
    public string? LocalLogoPath { get; set; }

    private ImageSource? _logo;
    public ImageSource? Logo { get => _logo; set => Set(ref _logo, value); }

    /// <summary>Temps de jeu en minutes (si connu).</summary>
    public int PlaytimeMinutes { get; set; }
    public DateTime? LastPlayed { get; set; }

    private ImageSource? _cover;
    public ImageSource? Cover { get => _cover; set { Set(ref _cover, value); Raise(nameof(HasCover)); } }
    public bool HasCover => _cover != null && !_isIconCover;

    private bool _isIconCover;
    /// <summary>Pas de vraie cover trouvée : on affiche l'icône de l'exe.</summary>
    public bool IsIconCover { get => _isIconCover; set { Set(ref _isIconCover, value); Raise(nameof(HasCover)); } }

    private ImageSource? _hero;
    public ImageSource? Hero { get => _hero; set => Set(ref _hero, value); }

    /// <summary>Icône de secours (jeux ajoutés à la main).</summary>
    public ImageSource? Icon { get; set; }

    /// <summary>Dossier contenant des mods (asi, modloader, BepInEx…).</summary>
    public bool IsModded { get; set; }

    /// <summary>Ajouté à la main par l'utilisateur.</summary>
    public bool IsManual { get; set; }

    public string PlatformLabel => Platform switch
    {
        Platform.NonOfficiel => T("Non officiel"),
        Platform.Autre => IsManual ? T("Ajouté") : T("Autre"),
        _ => Platform.ToString(),
    } + (IsModded ? " · " + T("moddé") : "");
    public string PlaytimeLabel => PlaytimeMinutes <= 0 ? T("Pas de temps de jeu")
        : PlaytimeMinutes < 60 ? $"{PlaytimeMinutes} min" : $"{PlaytimeMinutes / 60} h";

    public string LastPlayedLabel
    {
        get
        {
            if (LastPlayed is not DateTime d) return T("Jamais lancé");
            var days = (DateTime.Now.Date - d.Date).Days;
            return days switch
            {
                0 => T("Joué aujourd'hui"),
                1 => T("Joué hier"),
                < 30 => T("Joué il y a {0} jours", days),
                _ => T("Joué le {0}", d.ToString("d", Culture))
            };
        }
    }

    public void RefreshLabels()
    {
        Raise(nameof(PlaytimeLabel));
        Raise(nameof(LastPlayedLabel));
        Raise(nameof(Installed));
    }
}
