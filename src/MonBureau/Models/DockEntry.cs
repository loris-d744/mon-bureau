using System.Windows.Media;

namespace MonBureau.Models;

/// <summary>
/// Une icône du dock : une appli épinglée (ouverte ou non) ou une appli ouverte non épinglée,
/// avec ses fenêtres.
/// </summary>
public sealed class DockEntry : Observable
{
    public required string Key { get; init; }
    public AppItem? App { get; set; }
    public bool Pinned { get; init; }

    private string _name = "";
    public string Name { get => _name; set { Set(ref _name, value); Raise(nameof(Initial)); } }
    public string Initial => Name.Length > 0 ? Name[..1].ToUpperInvariant() : "?";

    private ImageSource? _icon;
    public ImageSource? Icon { get => _icon; set => Set(ref _icon, value); }

    private bool _running;
    public bool IsRunning { get => _running; set => Set(ref _running, value); }

    private bool _active;
    public bool IsActive { get => _active; set => Set(ref _active, value); }

    /// <summary>Fenêtres de l'appli, la plus récente en dernier.</summary>
    public List<IntPtr> Windows { get; } = new();

    public string? ExePath { get; set; }
    public string? Aumid { get; set; }

    /// <summary>Vient d'apparaître : l'icône arrive avec un petit rebond.</summary>
    public bool IsNew { get; set; }
}
