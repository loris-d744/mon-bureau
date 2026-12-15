using System.Text.RegularExpressions;
using MonBureau.Models;

namespace MonBureau.Services;

/// <summary>
/// Repère les jeux à partir des raccourcis du bureau et du menu Démarrer :
/// jeux non officiels / moddés (exe dans un dossier de jeu), raccourcis Steam et Epic.
/// </summary>
public static class ShortcutScanner
{
    private sealed record Shortcut(string Name, string Target, string? Args, string? WorkDir, bool IsUrl);

    // Indices qu'un dossier contient un jeu
    private static readonly string[] GameFiles =
    {
        "steam_api.dll", "steam_api64.dll", "UnityPlayer.dll", "GameAssembly.dll", "binkw32.dll", "binkw64.dll",
        "bink2w64.dll", "bink2w32.dll", "dstorage.dll", "libxess.dll", "nvngx_dlss.dll", "sl.interposer.dll",
        "amd_ags_x64.dll", "PhysX3_x64.dll", "fmod.dll", "fmodstudio.dll", "OpenAL32.dll", "d3dx9_43.dll",
        "xinput1_3.dll", "steam_appid.txt", "vorbisFile.dll", "eax.dll", "data.pack", "data.win",
    };
    private static readonly string[] GameDirs =
    {
        "steam_settings", "Engine", "D3D12", "_CommonRedist", "_Redist", "Content", "data", "Data",
        "audio", "models", "games", "Mono", "MonoBleedingEdge", "pak", "paks",
    };
    private static readonly string[] GameExtensions = { ".pak", ".rpf", ".asi", ".vpk", ".bsa", ".ba2", ".forge", ".arc", ".big", ".img", ".otr", ".o2r", ".n64", ".z64" };

    // Indices de mods
    private static readonly string[] ModDirs = { "modloader", "cleo", "BepInEx", "MelonLoader", "lml", "ModOrganizer", "mods" };
    private static readonly string[] AsiDirs = { "scripts", "plugins" };
    private static readonly string[] ModFiles = { "ScriptHookV.dll", "ScriptHookRDR2.dll", "ScriptHookVDotNet.asi", "OpenIV.asi", "dinput8.dll", "CLEO.asi", "doorstop_config.ini" };

    // Ce n'est pas un jeu, même dans un dossier de jeu
    private static readonly Regex NotGameExe = new(@"unins|setup|install|redist|vc_?redist|dxsetup|crash|report|patcher|updater|config|benchmark|uninstall",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Dossiers où l'on range ses jeux
    private static readonly Regex GameFolderPath = new(@"\\(jeux|games|game|gaming|steamlibrary)\\", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Dossiers gérés par les launchers officiels (déjà détectés ailleurs)
    private static readonly Regex StorePath = new(@"\\steamapps\\|\\Epic Games\\|\\GOG Galaxy\\|\\Rockstar Games\\|\\WindowsApps\\|\\XboxGames\\",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Logiciels système ou d'éditeurs connus : jamais des jeux
    private static readonly Regex SystemPath = new(@"^[a-z]:\\windows\\|\\Common Files\\|\\Microsoft[^\\]*\\|\\Windows Kits\\|\\NVIDIA Corporation\\|\\AMD\\|\\Intel\\|\\dotnet\\|\\SteelSeries\\|\\Corsair\\|\\Razer\\|\\Logitech[^\\]*\\|\\ASUS\\|\\MSI[^\\]*\\|\\Elgato\\|\\OBS[^\\]*\\",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static List<GameItem> Scan()
    {
        var found = new Dictionary<string, GameItem>(StringComparer.OrdinalIgnoreCase);
        foreach (var sc in ReadShortcuts())
        {
            try
            {
                var g = Classify(sc);
                if (g != null) found.TryAdd(g.Id, g);
            }
            catch { }
        }
        return found.Values.ToList();
    }

    private static IEnumerable<string> ShortcutFolders()
    {
        yield return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        yield return Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
        yield return Environment.GetFolderPath(Environment.SpecialFolder.StartMenu);
        yield return Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu);
    }

    private static List<Shortcut> ReadShortcuts()
    {
        var list = new List<Shortcut>();
        var wsh = Type.GetTypeFromProgID("WScript.Shell");
        dynamic? shell = wsh != null ? Activator.CreateInstance(wsh) : null;

        foreach (var dir in ShortcutFolders().Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var deep = !dir.Contains("Desktop", StringComparison.OrdinalIgnoreCase);
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(dir, "*.*", new EnumerationOptions { RecurseSubdirectories = deep, IgnoreInaccessible = true }).ToList(); }
            catch { continue; }

            foreach (var f in files)
            {
                var ext = Path.GetExtension(f).ToLowerInvariant();
                var name = Path.GetFileNameWithoutExtension(f).Trim();
                try
                {
                    if (ext == ".url")
                    {
                        var url = File.ReadLines(f).FirstOrDefault(l => l.StartsWith("URL=", StringComparison.OrdinalIgnoreCase))?[4..];
                        if (url != null) list.Add(new Shortcut(name, url.Trim(), null, null, true));
                    }
                    else if (ext == ".lnk" && shell != null)
                    {
                        dynamic lnk = shell.CreateShortcut(f);
                        string target = lnk.TargetPath;
                        if (!string.IsNullOrEmpty(target))
                            list.Add(new Shortcut(name, target, lnk.Arguments, lnk.WorkingDirectory, false));
                    }
                }
                catch { }
            }
        }
        return list;
    }

    private static GameItem? Classify(Shortcut sc)
    {
        if (sc.IsUrl)
        {
            var m = Regex.Match(sc.Target, @"^steam://rungameid/(\d+)", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                var g = GameSources.NewSteamGame(GameSources.SteamPath(), int.Parse(m.Groups[1].Value), sc.Name, installed: true);
                return g;
            }
            m = Regex.Match(sc.Target, @"^com\.epicgames\.launcher://apps/([^%]+)%3A([^%]+)%3A([^?]+)", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                return new GameItem
                {
                    Id = $"epic:{m.Groups[2].Value}",
                    Name = sc.Name,
                    Platform = Platform.Epic,
                    Installed = true,
                    LaunchTarget = sc.Target,
                };
            }
            return null;
        }

        return ClassifyExe(sc.Name, sc.Target, sc.Args, sc.WorkDir);
    }

    /// <summary>Un .exe hors des launchers officiels, dans un dossier de jeu → jeu non officiel.</summary>
    public static GameItem? ClassifyExe(string shortcutName, string exe, string? args, string? workDir)
    {
        if (!exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(exe)) return null;
        if (StorePath.IsMatch(exe) || SystemPath.IsMatch(exe)) return null;
        var exeName = Path.GetFileNameWithoutExtension(exe);
        if (NotGameExe.IsMatch(exeName) || NotGameExe.IsMatch(shortcutName)) return null;

        var dir = Path.GetDirectoryName(exe)!;
        if (!GameFolderPath.IsMatch(exe + "\\") && !LooksLikeGameFolder(dir)) return null;

        var game = new GameItem
        {
            Id = "exe:" + exe.ToLowerInvariant(),
            Name = PrettyName(shortcutName, exe),
            Platform = Platform.NonOfficiel,
            Installed = true,
            InstallDir = dir,
            LaunchTarget = exe,
            LaunchWorkingDir = string.IsNullOrWhiteSpace(workDir) ? dir : workDir,
            IsModded = HasMods(dir),
        };
        if (!string.IsNullOrWhiteSpace(args)) game.LaunchArguments = args;
        return game;
    }

    /// <summary>Les .exe d'un dossier de jeu, le plus probable en premier.</summary>
    public static List<string> FindExes(string folder)
    {
        var all = new List<string>();
        void Walk(string dir, int depth)
        {
            try
            {
                all.AddRange(Directory.EnumerateFiles(dir, "*.exe"));
                if (depth < 3)
                    foreach (var d in Directory.EnumerateDirectories(dir))
                    {
                        var n = Path.GetFileName(d);
                        if (n.StartsWith('_') || n.StartsWith('.') || n.Contains("redist", StringComparison.OrdinalIgnoreCase)) continue;
                        Walk(d, depth + 1);
                    }
            }
            catch { }
        }
        Walk(folder, 0);
        int Depth(string f) => f.Count(c => c == '\\') - folder.Count(c => c == '\\');
        return all
            .OrderBy(f => NotGameExe.IsMatch(Path.GetFileNameWithoutExtension(f)) ? 1 : 0)
            .ThenBy(f => Path.GetFileName(f).Contains("launch", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(Depth)
            .ThenByDescending(f => { try { return new FileInfo(f).Length; } catch { return 0L; } })
            .ToList();
    }

    public static bool LooksLikeGameFolder(string dir)
    {
        try
        {
            int score = 0, dirScore = 0;
            bool hasEngine = Directory.Exists(Path.Combine(dir, "Engine"));
            foreach (var f in Directory.EnumerateFiles(dir))
            {
                var n = Path.GetFileName(f);
                if (GameFiles.Contains(n, StringComparer.OrdinalIgnoreCase)) score += 2;
                if (GameExtensions.Contains(Path.GetExtension(n), StringComparer.OrdinalIgnoreCase)) score += 2;
            }
            foreach (var d in Directory.EnumerateDirectories(dir))
                if (GameDirs.Contains(Path.GetFileName(d), StringComparer.OrdinalIgnoreCase)) dirScore += 1;
            return score >= 2 || (hasEngine && dirScore >= 2);
        }
        catch { return false; }
    }

    public static bool HasMods(string? dir)
    {
        if (dir == null || !Directory.Exists(dir)) return false;
        try
        {
            foreach (var d in Directory.EnumerateDirectories(dir))
            {
                var n = Path.GetFileName(d);
                if (ModDirs.Contains(n, StringComparer.OrdinalIgnoreCase)) return true;
                if (AsiDirs.Contains(n, StringComparer.OrdinalIgnoreCase) && Directory.EnumerateFiles(d, "*.asi").Any()) return true;
            }
            foreach (var f in Directory.EnumerateFiles(dir))
            {
                var n = Path.GetFileName(f);
                if (ModFiles.Contains(n, StringComparer.OrdinalIgnoreCase)) return true;
                if (n.EndsWith(".asi", StringComparison.OrdinalIgnoreCase)) return true;
            }
        }
        catch { }
        return false;
    }

    /// <summary>« gta_sa » → « GTA San Andreas » (nom du dossier) ; garde le nom du raccourci s'il est lisible.</summary>
    public static string PrettyName(string shortcutName, string exe)
    {
        static string Simple(string s) => GameSources.Normalize(s);
        var exeName = Path.GetFileNameWithoutExtension(exe);
        bool looksLikeExe = Simple(shortcutName) == Simple(exeName) || !shortcutName.Contains(' ');
        if (!looksLikeExe) return Clean(shortcutName);

        var dir = new DirectoryInfo(Path.GetDirectoryName(exe)!);
        var generic = new[] { "bin", "bin64", "x64", "x86", "win64", "win32", "binaries", "game", "release", "retail" };
        while (dir != null && generic.Contains(dir.Name.ToLowerInvariant())) dir = dir.Parent;
        return dir != null ? Clean(dir.Name) : Clean(shortcutName);
    }

    private static string Clean(string s)
    {
        s = Regex.Replace(s, @"^(jouer (à|a)|lancer|play|launch)\s+", "", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"\s*[\[\(][^\]\)]*[\]\)]", ""); // retire « [Repack] », « (v1.2) »
        s = s.Replace('_', ' ').Trim();
        return s.Length > 0 ? s : "Jeu";
    }
}
