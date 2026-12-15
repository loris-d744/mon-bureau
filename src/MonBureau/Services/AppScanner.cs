using MonBureau.Models;
using MonBureau.Native;

namespace MonBureau.Services;

/// <summary>Liste toutes les applis du menu Démarrer (le dossier « Toutes les applis » de Windows).</summary>
public static class AppScanner
{
    private static readonly string[] SkipWords =
    {
        "uninstall", "désinstaller", "desinstaller", "désinstallation", "readme", "lisez-moi", "read me",
        "release notes", "manual", "documentation", "help", "aide de", "website", "site web",
    };

    private static readonly string[] SkipPrefixes = { "http://", "https://", "steam://", "com.epicgames.launcher://", "mailto:" };
    private static readonly string[] SkipExtensions = { ".url", ".txt", ".pdf", ".chm", ".html", ".htm", ".rtf", ".ini", ".log" };

    /// <summary>Lit la liste des applis (thread STA requis par le Shell).</summary>
    public static Task<List<AppItem>> ScanAsync() => RunSta(() =>
    {
        var result = new List<AppItem>();
        var shellType = Type.GetTypeFromProgID("Shell.Application")!;
        dynamic shell = Activator.CreateInstance(shellType)!;
        dynamic folder = shell.NameSpace("shell:AppsFolder");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (dynamic item in folder.Items())
        {
            string name = ((string)item.Name).Replace('\u00A0', ' ').Trim(); // certains noms (Apple Music) ont une espace insécable
            string path = item.Path;
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(path)) continue;
            var lower = name.ToLowerInvariant();
            if (SkipWords.Any(lower.Contains)) continue;
            var lp = path.ToLowerInvariant();
            if (SkipPrefixes.Any(lp.StartsWith) || SkipExtensions.Any(lp.EndsWith)) continue;
            if (!seen.Add(name)) continue;
            result.Add(new AppItem { Name = name, AppPath = path });
        }
        return result;
    });

    /// <summary>Charge les icônes en arrière-plan ; chaque icône apparaît dès qu'elle est prête.</summary>
    public static Task LoadIconsAsync(IEnumerable<AppItem> apps) => RunSta(() =>
    {
        foreach (var a in apps.ToList())
            a.Icon ??= ShellIcons.FromAppsFolder(a.AppPath, 96);
        return true;
    });

    private static Task<T> RunSta<T>(Func<T> work)
    {
        var tcs = new TaskCompletionSource<T>();
        var t = new Thread(() =>
        {
            try { tcs.SetResult(work()); }
            catch (Exception ex) { tcs.SetException(ex); }
        }) { IsBackground = true };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        return tcs.Task;
    }
}

public static class KnownFolders
{
    [System.Runtime.InteropServices.DllImport("shell32.dll")]
    private static extern int SHGetKnownFolderPath([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPStruct)] Guid rfid,
        uint flags, IntPtr token, out IntPtr path);

    private static readonly Dictionary<Guid, string?> Cache = new();

    /// <summary>« {6D809377-…}\Steam\Steam.exe » → « C:\Program Files\Steam\Steam.exe ».</summary>
    public static string? Resolve(string appPath)
    {
        if (File.Exists(appPath)) return appPath;
        var m = System.Text.RegularExpressions.Regex.Match(appPath, @"^\{([0-9A-Fa-f\-]{36})\}\\(.+)$");
        if (!m.Success || !Guid.TryParse(m.Groups[1].Value, out var id)) return null;
        if (!Cache.TryGetValue(id, out var root))
        {
            root = null;
            if (SHGetKnownFolderPath(id, 0, IntPtr.Zero, out var p) == 0)
            {
                root = System.Runtime.InteropServices.Marshal.PtrToStringUni(p);
                System.Runtime.InteropServices.Marshal.FreeCoTaskMem(p);
            }
            Cache[id] = root;
        }
        if (root == null) return null;
        var full = Path.Combine(root, m.Groups[2].Value);
        return File.Exists(full) ? full : null;
    }
}
