using Microsoft.Win32;

namespace MonBureau.Services;

/// <summary>
/// Actualise la bibliothèque dès qu'un jeu (ou une appli) est installé ou désinstallé :
/// on surveille les dossiers de Steam, d'Epic, du menu Démarrer et du Bureau, et on jette un œil
/// toutes les 90 secondes à GOG et aux jeux Xbox. Un jeu qui arrive est annoncé dans les notifications.
/// </summary>
public sealed class LibraryWatcher : IDisposable
{
    private readonly Library _lib;
    private readonly List<FileSystemWatcher> _watchers = new();
    private readonly System.Threading.Timer _debounce, _poll;
    private string _signature = "";
    private HashSet<string> _known = new();
    private bool _primed;

    public LibraryWatcher(Library lib)
    {
        _lib = lib;
        _debounce = new System.Threading.Timer(_ => _ = CheckAsync());
        _poll = new System.Threading.Timer(_ => _ = CheckAsync(), null, TimeSpan.FromSeconds(90), TimeSpan.FromSeconds(90));
        lib.Changed += OnLibraryChanged;
        Task.Run(() =>
        {
            _signature = Signature();
            foreach (var (dir, filter, deep) in Folders()) Watch(dir, filter, deep);
        });
    }

    /// <summary>Retient les jeux connus ; la première liste complète sert de point de départ (pas d'annonce).</summary>
    private void OnLibraryChanged()
    {
        var installed = _lib.Games.Where(g => g.Installed).ToList();
        if (installed.Count == 0) return;
        if (!_primed) { _known = installed.Select(g => g.Id).ToHashSet(); _primed = true; return; }
        var fresh = installed.Where(g => !_known.Contains(g.Id)).ToList();
        foreach (var g in fresh)
        {
            _known.Add(g.Id);
            Notifications.Post(T("Nouveau jeu installé"), T("{0} est dans ta bibliothèque.", g.Name), "", T("Jeux"));
        }
    }

    private static IEnumerable<(string dir, string filter, bool deep)> Folders()
    {
        var steam = GameSources.SteamPath();
        if (steam != null)
        {
            yield return (Path.Combine(steam, "steamapps"), "appmanifest_*.acf", false);
            var lf = VdfNode.ParseFile(Path.Combine(steam, "steamapps", "libraryfolders.vdf"))?.Child("libraryfolders");
            if (lf != null)
                foreach (var lib in lf.Children.Values)
                    if (lib.Value("path") is string lp && !lp.Equals(steam, StringComparison.OrdinalIgnoreCase))
                        yield return (Path.Combine(lp, "steamapps"), "appmanifest_*.acf", false);
        }
        yield return (Path.Combine(GameSources.EpicData, "Manifests"), "*.item", false);
        foreach (var f in new[] { Environment.SpecialFolder.StartMenu, Environment.SpecialFolder.CommonStartMenu, Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory })
            yield return (Environment.GetFolderPath(f), "*.lnk", f is Environment.SpecialFolder.StartMenu or Environment.SpecialFolder.CommonStartMenu);
    }

    private void Watch(string dir, string filter, bool deep)
    {
        try
        {
            if (!Directory.Exists(dir)) return;
            var w = new FileSystemWatcher(dir, filter) { IncludeSubdirectories = deep, NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite };
            w.Created += Poke; w.Deleted += Poke; w.Renamed += Poke; w.Changed += Poke;
            w.EnableRaisingEvents = true;
            _watchers.Add(w);
        }
        catch (Exception ex) { App.Log(ex); }
    }

    // Un jeu en téléchargement réécrit son manifeste sans arrêt : on attend que ça se calme
    private void Poke(object? s, FileSystemEventArgs e) => _debounce.Change(TimeSpan.FromSeconds(4), Timeout.InfiniteTimeSpan);

    private int _checking;

    private async Task CheckAsync()
    {
        if (Interlocked.Exchange(ref _checking, 1) == 1) return;
        try
        {
            var sig = Signature();
            if (sig == _signature) return;
            // La bibliothèque se recharge déjà : on revérifiera un peu plus tard
            if (_lib.IsLoading) { _debounce.Change(TimeSpan.FromSeconds(5), Timeout.InfiniteTimeSpan); return; }
            _signature = sig;
            await App.Current.Dispatcher.InvokeAsync(() => _lib.LoadAsync()).Task.Unwrap();
        }
        catch (Exception ex) { App.Log(ex); }
        finally { _checking = 0; }
    }

    /// <summary>
    /// Une empreinte de ce qui est installé : jeux Steam terminés (StateFlags 4), manifestes Epic,
    /// jeux GOG, dossiers Xbox, raccourcis du menu Démarrer et du Bureau. Elle change = on recharge.
    /// </summary>
    private static string Signature()
    {
        var parts = new List<string>();
        foreach (var (dir, filter, deep) in Folders())
        {
            try
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var f in Directory.EnumerateFiles(dir, filter, new EnumerationOptions { RecurseSubdirectories = deep, IgnoreInaccessible = true }))
                {
                    if (f.EndsWith(".acf", StringComparison.OrdinalIgnoreCase))
                    {
                        // Seuls les jeux complètement installés comptent (pas ceux en cours de téléchargement)
                        var flags = VdfNode.ParseFile(f)?.Child("AppState")?.Value("StateFlags");
                        if (flags != "4") continue;
                    }
                    parts.Add(f);
                }
            }
            catch { }
        }
        try
        {
            using var gog = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\GOG.com\Games");
            if (gog != null) parts.AddRange(gog.GetSubKeyNames().Select(n => "gog:" + n));
        }
        catch { }
        try { parts.AddRange(XboxGames.Folders().Keys.Select(k => "xbox:" + k)); } catch { }
        parts.Sort(StringComparer.OrdinalIgnoreCase);
        return string.Join("|", parts);
    }

    public void Dispose()
    {
        foreach (var w in _watchers) w.Dispose();
        _debounce.Dispose();
        _poll.Dispose();
        _lib.Changed -= OnLibraryChanged;
    }
}
