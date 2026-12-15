using System.Collections.Concurrent;
using System.Net.Http;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MonBureau.Models;

namespace MonBureau.Services;

/// <summary>
/// Trouve les covers, fonds et logos des jeux : d'abord sur le disque (cache de Steam, cache local),
/// sinon en les téléchargeant. Pour les jeux hors Steam, cherche le jeu sur le magasin Steam pour
/// réutiliser ses images.
/// </summary>
public sealed class CoverService
{
    private readonly HttpClient _http;
    private readonly SemaphoreSlim _downloads = new(6);
    private readonly string _dir = Path.Combine(Settings.CacheFolder, "images");
    private readonly string _searchFile = Path.Combine(Settings.CacheFolder, "steam-search.json");
    private readonly ConcurrentDictionary<string, int> _searchCache;
    private readonly ConcurrentDictionary<string, Task<(ImageSource? img, bool isIcon)>> _coverTasks = new();

    public CoverService(HttpClient http)
    {
        _http = http;
        Directory.CreateDirectory(_dir);
        _searchCache = LoadSearchCache();
    }

    public async Task EnsureCoverAsync(GameItem g)
    {
        if (g.Cover != null) return;
        // Le résultat est gardé par jeu : après un rechargement de la bibliothèque, les nouvelles
        // fiches du même jeu reçoivent aussi la cover.
        var (img, isIcon) = await _coverTasks.GetOrAdd(g.Id, _ => Task.Run(() => LoadCoverAsync(g)));
        if (img != null && g.Cover == null) { g.IsIconCover = isIcon; g.Cover = img; }
    }

    private async Task<(ImageSource? img, bool isIcon)> LoadCoverAsync(GameItem g)
    {
        try
        {
            await ResolveSteamIdAsync(g);
            var img = await GetImageAsync(g, "cover", g.LocalCoverPath, g.CoverUrl, 360);
            if (img == null && g.SteamAppId > 0 && await SteamAssetsAsync(g.SteamAppId) is var (assetCover, _) && assetCover != null)
                img = await GetImageAsync(g, "cover2", null, assetCover, 360);
            if (img == null && g.SteamAppId > 0)
                img = await GetImageAsync(g, "header", null,
                    $"https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/{g.SteamAppId}/header.jpg", 460);
            if (img is BitmapSource bmp && bmp.PixelWidth > bmp.PixelHeight)
                img = App.Current.Dispatcher.Invoke(() => Portrait(bmp)); // image en largeur : on ne coupe pas le logo
            if (img != null) return (img, false);
            g.Icon ??= g.LaunchTarget != null && g.LaunchTarget.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                ? Native.ShellIcons.FromFile(g.LaunchTarget) : null;
            return (g.Icon, g.Icon != null);
        }
        catch { return (null, false); }
    }

    /// <summary>
    /// Transforme une image en largeur (bannière Steam, visuel Epic…) en cover portrait 2:3 :
    /// l'image entière au centre, sur un fond flou fait à partir d'elle-même.
    /// </summary>
    private static ImageSource Portrait(BitmapSource src)
    {
        const double w = 360, h = 540;
        double aspect = (double)src.PixelWidth / src.PixelHeight;
        var tiny = new TransformedBitmap(src, new ScaleTransform(24.0 / src.PixelWidth, 24.0 / src.PixelWidth));
        var dv = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(dv, BitmapScalingMode.Linear);
        using (var dc = dv.RenderOpen())
        {
            double bw = h * aspect;
            dc.DrawImage(tiny, new System.Windows.Rect((w - bw) / 2, 0, bw, h));
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(120, 0, 0, 0)), null, new System.Windows.Rect(0, 0, w, h));
            double fh = w / aspect;
            dc.DrawImage(src, new System.Windows.Rect(0, (h - fh) / 2, w, fh));
        }
        var rtb = new RenderTargetBitmap((int)w, (int)h, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);
        rtb.Freeze();
        return rtb;
    }

    /// <summary>Image de fond + logo, chargés seulement quand le jeu est sélectionné dans le menu.</summary>
    public async Task EnsureHeroAsync(GameItem g)
    {
        if (g.Hero != null) return;
        try
        {
            await ResolveSteamIdAsync(g);
            var hero = await GetImageAsync(g, "hero", g.LocalHeroPath, g.HeroUrl, 1920);
            if (hero == null && g.SteamAppId > 0 && await SteamAssetsAsync(g.SteamAppId) is var (_, assetHero) && assetHero != null)
                hero = await GetImageAsync(g, "hero2", null, assetHero, 1920);
            if (hero != null) g.Hero = hero;
            if (g.Logo == null)
            {
                var logo = await GetImageAsync(g, "logo", g.LocalLogoPath, g.LogoUrl, 800);
                if (logo != null) g.Logo = logo;
            }
        }
        catch { }
    }

    /// <summary>Pour un jeu hors Steam : retrouve son équivalent sur le magasin Steam (pour les images).</summary>
    private async Task ResolveSteamIdAsync(GameItem g)
    {
        if (g.SteamAppId > 0 || (g.CoverUrl != null && g.HeroUrl != null)) return;
        var term = ExpandAliases(g.Name);
        var key = "v2:" + GameSources.Normalize(term);
        if (!_searchCache.TryGetValue(key, out int appId))
        {
            appId = 0;
            try
            {
                var url = $"https://store.steampowered.com/api/storesearch/?term={Uri.EscapeDataString(term)}&l=english&cc=FR";
                using var doc = JsonDocument.Parse(await _http.GetStringAsync(url));
                if (doc.RootElement.TryGetProperty("items", out var items))
                {
                    foreach (var it in items.EnumerateArray())
                    {
                        var n = GameSources.Normalize(it.GetProperty("name").GetString() ?? "");
                        if ("v2:" + n == key || ContainsWords(it.GetProperty("name").GetString() ?? "", term))
                        {
                            appId = it.GetProperty("id").GetInt32();
                            break;
                        }
                    }
                }
                _searchCache[key] = appId;
                SaveSearchCache();
            }
            catch { return; } // hors ligne : on réessaiera au prochain lancement
        }
        if (appId > 0)
        {
            var tmp = new GameItem { Id = g.Id, Name = g.Name, Platform = g.Platform };
            GameSources.FillSteamArt(tmp, GameSources.SteamPath(), appId);
            g.SteamAppId = appId;
            g.CoverUrl ??= tmp.CoverUrl;
            g.HeroUrl ??= tmp.HeroUrl;
            g.LogoUrl ??= tmp.LogoUrl;
            g.LocalCoverPath ??= tmp.LocalCoverPath;
            g.LocalHeroPath ??= tmp.LocalHeroPath;
            g.LocalLogoPath ??= tmp.LocalLogoPath;
        }
    }

    private async Task<ImageSource?> GetImageAsync(GameItem g, string kind, string? localPath, string? url, int decodeWidth)
    {
        if (localPath != null && File.Exists(localPath))
            return LoadFile(localPath, decodeWidth);

        if (url == null) return null;
        var safe = string.Concat(g.Id.Select(c => char.IsLetterOrDigit(c) ? c : '_'));
        var cached = Path.Combine(_dir, $"{safe}_{kind}");
        var missing = cached + ".missing";
        if (File.Exists(cached)) return LoadFile(cached, decodeWidth);
        if (File.Exists(missing) && File.GetLastWriteTime(missing) > DateTime.Now.AddDays(-7)) return null;

        await _downloads.WaitAsync();
        try
        {
            using var resp = await _http.GetAsync(url);
            if (!resp.IsSuccessStatusCode)
            {
                if ((int)resp.StatusCode == 404) File.WriteAllText(missing, "");
                return null;
            }
            var bytes = await resp.Content.ReadAsByteArrayAsync();
            await File.WriteAllBytesAsync(cached, bytes);
            return LoadFile(cached, decodeWidth);
        }
        catch { return null; }
        finally { _downloads.Release(); }
    }

    private readonly ConcurrentDictionary<int, Task<(string? cover, string? hero)>> _assets = new();

    /// <summary>Adresses exactes des images d'un jeu Steam (les jeux récents ont des adresses avec empreinte).</summary>
    private Task<(string? cover, string? hero)> SteamAssetsAsync(int appId) => _assets.GetOrAdd(appId, async id =>
    {
        try
        {
            var input = "{\"ids\":[{\"appid\":" + id + "}],\"context\":{\"language\":\"english\",\"country_code\":\"FR\"},\"data_request\":{\"include_assets\":true}}";
            using var doc = JsonDocument.Parse(await _http.GetStringAsync(
                "https://api.steampowered.com/IStoreBrowseService/GetItems/v1/?input_json=" + Uri.EscapeDataString(input)));
            var a = doc.RootElement.GetProperty("response").GetProperty("store_items")[0].GetProperty("assets");
            var fmt = a.GetProperty("asset_url_format").GetString()!;
            string? Url(string field) => a.TryGetProperty(field, out var f) && f.GetString() is string file
                ? "https://shared.akamai.steamstatic.com/store_item_assets/" + fmt.Replace("${FILENAME}", file) : null;
            return (Url("library_capsule"), Url("library_hero"));
        }
        catch { return ((string?)null, (string?)null); }
    });

    /// <summary>Oublie la cover actuelle (après un changement de cover par l'utilisateur).</summary>
    public Task ReloadCoverAsync(GameItem g)
    {
        _coverTasks.TryRemove(g.Id, out _);
        g.Cover = null;
        return EnsureCoverAsync(g);
    }

    private static string ExpandAliases(string name)
    {
        name = System.Text.RegularExpressions.Regex.Replace(name, @"^GTA\b", "Grand Theft Auto", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        name = System.Text.RegularExpressions.Regex.Replace(name, @"\bRDR\s*2\b", "Red Dead Redemption 2", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return name;
    }

    /// <summary>Le titre trouvé contient tous les mots recherchés (« GTA IV » ⊂ « GTA IV: Complete Edition »).</summary>
    private static bool ContainsWords(string found, string wanted)
    {
        static HashSet<string> Words(string s) => System.Text.RegularExpressions.Regex.Matches(s.ToLowerInvariant(), @"[\p{L}\p{N}]+").Select(m => m.Value).ToHashSet();
        var wf = Words(found); var ww = Words(wanted);
        return ww.Count > 0 && ww.IsSubsetOf(wf);
    }

    public static ImageSource? LoadFile(string path, int decodeWidth)
    {
        try
        {
            var bytes = File.ReadAllBytes(path);
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = new MemoryStream(bytes);
            if (decodeWidth > 0) bmp.DecodePixelWidth = decodeWidth;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch { return null; }
    }

    private ConcurrentDictionary<string, int> LoadSearchCache()
    {
        try
        {
            if (File.Exists(_searchFile))
                return new ConcurrentDictionary<string, int>(
                    JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(_searchFile)) ?? new());
        }
        catch { }
        return new ConcurrentDictionary<string, int>();
    }

    private readonly object _saveLock = new();
    private void SaveSearchCache()
    {
        lock (_saveLock)
        {
            try { File.WriteAllText(_searchFile, JsonSerializer.Serialize(_searchCache)); } catch { }
        }
    }
}
