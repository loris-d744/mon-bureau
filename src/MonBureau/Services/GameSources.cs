using System.Net.Http;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;
using MonBureau.Models;

namespace MonBureau.Services;

/// <summary>Détecte les jeux de Steam, Epic, Rockstar et GOG.</summary>
public static class GameSources
{
    // ======================================================== STEAM

    private static readonly HashSet<int> SteamTools = new() { 228980, 1070560, 1391110, 1628350, 1493710, 1826330, 2180100 };

    public static string? SteamPath()
    {
        var p = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")?.GetValue("SteamPath") as string;
        if (p == null) return null;
        p = p.Replace('/', '\\');
        return Directory.Exists(p) ? p : null;
    }

    /// <summary>SteamID64 du dernier compte connecté (loginusers.vdf).</summary>
    public static string? DetectSteamId64()
    {
        var steam = SteamPath();
        if (steam == null) return null;
        var users = VdfNode.ParseFile(Path.Combine(steam, "config", "loginusers.vdf"))?.Child("users");
        if (users == null) return null;
        foreach (var (id, node) in users.Children)
            if (node.Value("MostRecent") == "1") return id;
        return users.Children.Keys.FirstOrDefault();
    }

    public static List<GameItem> LoadSteamInstalled(string? steamId64)
    {
        var games = new List<GameItem>();
        var steam = SteamPath();
        if (steam == null) return games;

        var libraries = new List<string> { steam };
        var lf = VdfNode.ParseFile(Path.Combine(steam, "steamapps", "libraryfolders.vdf"))?.Child("libraryfolders");
        if (lf != null)
            foreach (var lib in lf.Children.Values)
                if (lib.Value("path") is string lp && !libraries.Contains(lp, StringComparer.OrdinalIgnoreCase))
                    libraries.Add(lp);

        var stats = LoadSteamLocalStats(steam, steamId64);

        foreach (var lib in libraries)
        {
            var apps = Path.Combine(lib, "steamapps");
            if (!Directory.Exists(apps)) continue;
            foreach (var acf in Directory.EnumerateFiles(apps, "appmanifest_*.acf"))
            {
                var st = VdfNode.ParseFile(acf)?.Child("AppState");
                if (st == null || !int.TryParse(st.Value("appid"), out int appId)) continue;
                var name = st.Value("name") ?? $"App {appId}";
                if (SteamTools.Contains(appId) || name.StartsWith("Steamworks", StringComparison.OrdinalIgnoreCase)
                    || name.StartsWith("Proton", StringComparison.OrdinalIgnoreCase)
                    || name.StartsWith("Steam Linux Runtime", StringComparison.OrdinalIgnoreCase))
                    continue;

                var g = NewSteamGame(steam, appId, name, installed: true);
                g.InstallDir = Path.Combine(apps, "common", st.Value("installdir") ?? "");
                if (stats.TryGetValue(appId, out var s)) { g.PlaytimeMinutes = s.minutes; g.LastPlayed = s.last; }
                games.Add(g);
            }
        }
        return games;
    }

    public static GameItem NewSteamGame(string? steam, int appId, string name, bool installed)
    {
        var g = new GameItem
        {
            Id = $"steam:{appId}",
            Name = name,
            Platform = Platform.Steam,
            Installed = installed,
            SteamAppId = appId,
            LaunchTarget = $"steam://rungameid/{appId}",
            InstallTarget = $"steam://install/{appId}",
        };
        FillSteamArt(g, steam, appId);
        return g;
    }

    /// <summary>Cherche les images déjà téléchargées par Steam, sinon prépare les URL du CDN.</summary>
    public static void FillSteamArt(GameItem g, string? steam, int appId)
    {
        g.CoverUrl = $"https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/{appId}/library_600x900.jpg";
        g.HeroUrl = $"https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/{appId}/library_hero.jpg";
        g.LogoUrl = $"https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/{appId}/logo.png";
        if (steam == null) return;
        var cache = Path.Combine(steam, "appcache", "librarycache");
        var dir = Path.Combine(cache, appId.ToString());
        try
        {
            if (Directory.Exists(dir))
            {
                var files = Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).ToList();
                g.LocalLogoPath = files.FirstOrDefault(f => Path.GetFileName(f).Equals("logo.png", StringComparison.OrdinalIgnoreCase));
                g.LocalCoverPath = files.FirstOrDefault(f => Path.GetFileName(f).StartsWith("library_600x900", StringComparison.OrdinalIgnoreCase))
                                   ?? files.FirstOrDefault(f => Path.GetFileName(f).Equals("library_capsule.jpg", StringComparison.OrdinalIgnoreCase));
                g.LocalHeroPath = files.FirstOrDefault(f => Path.GetFileName(f).Equals("library_hero.jpg", StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                var old = Path.Combine(cache, $"{appId}_library_600x900.jpg");
                if (File.Exists(old)) g.LocalCoverPath = old;
                var oldHero = Path.Combine(cache, $"{appId}_library_hero.jpg");
                if (File.Exists(oldHero)) g.LocalHeroPath = oldHero;
            }
        }
        catch { }
    }

    /// <summary>Temps de jeu et dernière session, lus dans localconfig.vdf.</summary>
    private static Dictionary<int, (int minutes, DateTime? last)> LoadSteamLocalStats(string steam, string? steamId64)
    {
        var result = new Dictionary<int, (int, DateTime?)>();
        try
        {
            string? cfg = null;
            if (ulong.TryParse(steamId64, out ulong id64))
            {
                var account = id64 - 76561197960265728UL;
                var p = Path.Combine(steam, "userdata", account.ToString(), "config", "localconfig.vdf");
                if (File.Exists(p)) cfg = p;
            }
            cfg ??= Directory.EnumerateDirectories(Path.Combine(steam, "userdata"))
                .Select(d => Path.Combine(d, "config", "localconfig.vdf"))
                .Where(File.Exists)
                .OrderByDescending(File.GetLastWriteTime)
                .FirstOrDefault();
            if (cfg == null) return result;

            var apps = VdfNode.ParseFile(cfg)?.Path("UserLocalConfigStore/Software/Valve/Steam/apps");
            if (apps == null) return result;
            foreach (var (key, node) in apps.Children)
            {
                if (!int.TryParse(key, out int appId)) continue;
                int.TryParse(node.Value("Playtime"), out int minutes);
                DateTime? last = null;
                if (long.TryParse(node.Value("LastPlayed"), out long ts) && ts > 0)
                    last = DateTimeOffset.FromUnixTimeSeconds(ts).LocalDateTime;
                result[appId] = (minutes, last);
            }
        }
        catch { }
        return result;
    }

    /// <summary>Toute la bibliothèque Steam (y compris non installée) via l'API officielle — nécessite une clé.</summary>
    public static async Task<List<GameItem>> LoadSteamOwnedAsync(HttpClient http, string apiKey, string steamId64)
    {
        var list = new List<GameItem>();
        var steam = SteamPath();
        var url = $"https://api.steampowered.com/IPlayerService/GetOwnedGames/v1/?key={Uri.EscapeDataString(apiKey)}&steamid={Uri.EscapeDataString(steamId64)}&include_appinfo=1&include_played_free_games=1&format=json";
        using var doc = JsonDocument.Parse(await http.GetStringAsync(url));
        if (!doc.RootElement.TryGetProperty("response", out var resp) || !resp.TryGetProperty("games", out var games))
            return list;
        foreach (var g in games.EnumerateArray())
        {
            int appId = g.GetProperty("appid").GetInt32();
            string name = g.TryGetProperty("name", out var n) ? n.GetString() ?? $"App {appId}" : $"App {appId}";
            var item = NewSteamGame(steam, appId, name, installed: false);
            if (g.TryGetProperty("playtime_forever", out var pt)) item.PlaytimeMinutes = pt.GetInt32();
            if (g.TryGetProperty("rtime_last_played", out var lp) && lp.GetInt64() > 0)
                item.LastPlayed = DateTimeOffset.FromUnixTimeSeconds(lp.GetInt64()).LocalDateTime;
            list.Add(item);
        }
        return list;
    }

    // ======================================================== EPIC

    internal static string EpicData => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Epic", "EpicGamesLauncher", "Data");

    public static List<GameItem> LoadEpic()
    {
        var games = new Dictionary<string, GameItem>();
        var catalog = LoadEpicCatalog();

        // 1) Jeux installés (manifestes du launcher)
        var manifests = Path.Combine(EpicData, "Manifests");
        if (Directory.Exists(manifests))
        {
            foreach (var f in Directory.EnumerateFiles(manifests, "*.item"))
            {
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(f));
                    var r = doc.RootElement;
                    if (r.TryGetProperty("bIsIncompleteInstall", out var inc) && inc.GetBoolean()) continue;
                    if (r.TryGetProperty("AppCategories", out var cats) &&
                        !cats.EnumerateArray().Any(c => c.GetString() == "games")) continue;

                    string ns = r.GetProperty("CatalogNamespace").GetString() ?? "";
                    string itemId = r.GetProperty("CatalogItemId").GetString() ?? "";
                    string appName = r.GetProperty("AppName").GetString() ?? "";
                    var g = new GameItem
                    {
                        Id = $"epic:{itemId}",
                        Name = r.GetProperty("DisplayName").GetString() ?? appName,
                        Platform = Platform.Epic,
                        Installed = true,
                        InstallDir = r.TryGetProperty("InstallLocation", out var il) ? il.GetString() : null,
                        LaunchTarget = $"com.epicgames.launcher://apps/{ns}%3A{itemId}%3A{appName}?action=launch&silent=true",
                    };
                    if (catalog.TryGetValue(itemId, out var c)) { g.CoverUrl = c.cover; g.HeroUrl = c.hero; }
                    games[itemId] = g;
                }
                catch { }
            }
        }

        // 2) Le reste de la bibliothèque (cache du catalogue)
        foreach (var (itemId, c) in catalog)
        {
            if (games.ContainsKey(itemId) || c.appName == null) continue;
            games[itemId] = new GameItem
            {
                Id = $"epic:{itemId}",
                Name = c.title,
                Platform = Platform.Epic,
                Installed = false,
                CoverUrl = c.cover,
                HeroUrl = c.hero,
                InstallTarget = $"com.epicgames.launcher://apps/{c.ns}%3A{itemId}%3A{c.appName}?action=install",
            };
        }
        return games.Values.ToList();
    }

    private static Dictionary<string, (string title, string ns, string? appName, string? cover, string? hero)> LoadEpicCatalog()
    {
        var result = new Dictionary<string, (string, string, string?, string?, string?)>();
        var file = Path.Combine(EpicData, "Catalog", "catcache.bin");
        if (!File.Exists(file)) return result;
        try
        {
            var json = Encoding.UTF8.GetString(Convert.FromBase64String(File.ReadAllText(file).Trim()));
            using var doc = JsonDocument.Parse(json);
            foreach (var it in doc.RootElement.EnumerateArray())
            {
                if (it.TryGetProperty("mainGameItem", out _)) continue; // DLC
                if (!it.TryGetProperty("categories", out var cats) ||
                    !cats.EnumerateArray().Any(c => c.TryGetProperty("path", out var p) && p.GetString() == "games")) continue;
                string id = it.GetProperty("id").GetString() ?? "";
                string title = it.TryGetProperty("title", out var t) ? t.GetString() ?? id : id;
                string ns = it.TryGetProperty("namespace", out var n) ? n.GetString() ?? "" : "";
                string? appName = null;
                if (it.TryGetProperty("releaseInfo", out var ri) && ri.ValueKind == JsonValueKind.Array && ri.GetArrayLength() > 0 &&
                    ri[0].TryGetProperty("appId", out var a)) appName = a.GetString();
                string? cover = null, hero = null;
                if (it.TryGetProperty("keyImages", out var imgs))
                    foreach (var img in imgs.EnumerateArray())
                    {
                        var type = img.GetProperty("type").GetString();
                        var url = img.GetProperty("url").GetString();
                        if (type == "DieselGameBoxTall") cover = url;
                        else if (type == "DieselGameBox") hero = url;
                    }
                result[id] = (title, ns, appName, cover, hero);
            }
        }
        catch { }
        return result;
    }

    // ======================================================== ROCKSTAR

    private static readonly Dictionary<string, (string name, string exe)> RockstarKnown = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Grand Theft Auto V"] = ("Grand Theft Auto V Legacy", "PlayGTAV.exe"),
        ["GTAV Enhanced"] = ("Grand Theft Auto V Enhanced", "PlayGTAV.exe"),
        ["Red Dead Redemption 2"] = ("Red Dead Redemption 2", "RDR2.exe"),
        ["Red Dead Redemption"] = ("Red Dead Redemption", "RDR.exe"),
        ["Grand Theft Auto IV"] = ("Grand Theft Auto IV", "GTAIV.exe"),
        ["GTA San Andreas"] = ("GTA San Andreas", "gta_sa.exe"),
        ["L.A. Noire"] = ("L.A. Noire", "LANoire.exe"),
        ["Max Payne 3"] = ("Max Payne 3", "MaxPayne3.exe"),
        ["Bully"] = ("Bully: Scholarship Edition", "Bully.exe"),
    };

    public static List<GameItem> LoadRockstar()
    {
        var games = new List<GameItem>();
        using var root = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Rockstar Games");
        if (root == null) return games;
        foreach (var keyName in root.GetSubKeyNames())
        {
            if (keyName.Equals("Launcher", StringComparison.OrdinalIgnoreCase) || keyName.Contains("Social Club", StringComparison.OrdinalIgnoreCase))
                continue;
            using var k = root.OpenSubKey(keyName);
            if (k == null) continue;
            var folder = new[] { "InstallFolder", "InstallFolderEpic", "InstallFolderSteam" }
                .Select(v => k.GetValue(v) as string)
                .FirstOrDefault(f => !string.IsNullOrEmpty(f) && Directory.Exists(f));
            if (folder == null) continue; // pas installé

            var (name, exeName) = RockstarKnown.TryGetValue(keyName, out var known) ? known : (keyName, "");
            var exe = Path.Combine(folder, exeName);
            if (string.IsNullOrEmpty(exeName) || !File.Exists(exe))
                exe = Directory.EnumerateFiles(folder, "*.exe")
                    .Where(f => !Path.GetFileName(f).Contains("unins", StringComparison.OrdinalIgnoreCase)
                             && !Path.GetFileName(f).Contains("Redistributable", StringComparison.OrdinalIgnoreCase)
                             && !Path.GetFileName(f).EndsWith("_BE.exe", StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(f => new FileInfo(f).Length)
                    .FirstOrDefault() ?? "";
            if (exe == "") continue;

            games.Add(new GameItem
            {
                Id = $"rockstar:{keyName}",
                Name = name,
                Platform = Platform.Rockstar,
                Installed = true,
                InstallDir = folder,
                LaunchTarget = exe,
                LaunchWorkingDir = folder,
            });
        }
        return games;
    }

    // ======================================================== GOG

    public static List<GameItem> LoadGog()
    {
        var games = new List<GameItem>();
        using var root = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\GOG.com\Games");
        if (root == null) return games;
        foreach (var id in root.GetSubKeyNames())
        {
            using var k = root.OpenSubKey(id);
            if (k == null) continue;
            var name = k.GetValue("gameName") as string;
            var exe = k.GetValue("exe") as string;
            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(exe) || !File.Exists(exe)) continue;
            if (!string.IsNullOrEmpty(k.GetValue("dependsOn") as string)) continue; // DLC
            games.Add(new GameItem
            {
                Id = $"gog:{id}",
                Name = name,
                Platform = Platform.GOG,
                Installed = true,
                InstallDir = k.GetValue("path") as string,
                LaunchTarget = exe,
                LaunchWorkingDir = (k.GetValue("workingDir") as string) ?? Path.GetDirectoryName(exe),
            });
        }
        return games;
    }

    // ======================================================== utilitaires

    /// <summary>Nom simplifié pour reconnaître le même jeu d'une source à l'autre.</summary>
    public static string Normalize(string name)
    {
        var sb = new StringBuilder();
        foreach (var c in name.ToLowerInvariant())
            if (char.IsLetterOrDigit(c)) sb.Append(c);
        return sb.ToString();
    }
}

public static class XboxGames
{
    /// <summary>Jeux Xbox / Game Pass installés dans les dossiers « XboxGames » (nom simplifié → dossier).</summary>
    public static Dictionary<string, string> Folders()
    {
        var result = new Dictionary<string, string>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (drive.DriveType != DriveType.Fixed || !drive.IsReady) continue;
                var root = Path.Combine(drive.RootDirectory.FullName, "XboxGames");
                if (!Directory.Exists(root)) continue;
                foreach (var d in Directory.EnumerateDirectories(root))
                {
                    var name = Path.GetFileName(d);
                    if (name.Equals("GameSave", StringComparison.OrdinalIgnoreCase)) continue;
                    result[GameSources.Normalize(name)] = d;
                }
            }
            catch { }
        }
        return result;
    }
}
