using System.Diagnostics;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static MonBureau.Native.NativeMethods;

namespace MonBureau.Services;

/// <summary>
/// Fonds d'écran animés (Wallpaper Engine) : le bureau devient transparent pour les laisser voir,
/// et les icônes du bureau Windows sont masquées pendant ce temps (remises à la fermeture).
/// </summary>
public static class LiveWallpaper
{
    private static readonly string[] Processes = { "wallpaper64", "wallpaper32" };

    public static bool IsRunning => Processes.Any(p => Process.GetProcessesByName(p).Length > 0);

    /// <summary>Dossier de Wallpaper Engine (à côté de wallpaper64.exe).</summary>
    private static string? EngineDir()
    {
        foreach (var name in Processes)
            foreach (var p in Process.GetProcessesByName(name))
            {
                try { return Path.GetDirectoryName(p.MainModule?.FileName); }
                catch { }
            }
        return null;
    }

    /// <summary>
    /// Une image fixe du fond animé en cours (aperçu de Wallpaper Engine) : elle sert au flou des
    /// éléments en verre, et de fond quand le bureau passe devant les fenêtres.
    /// </summary>
    public static ImageSource? Snapshot() => CurrentFile() is string f ? SnapshotOf(f) : null;

    /// <summary>Le fichier du fond animé en cours (vidéo, page web, scène…).</summary>
    public static string? CurrentFile()
    {
        try
        {
            var dir = EngineDir();
            var cfg = dir == null ? null : Path.Combine(dir, "config.json");
            if (cfg == null || !File.Exists(cfg)) return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(cfg));
            foreach (var user in doc.RootElement.EnumerateObject())
            {
                if (user.Value.ValueKind != JsonValueKind.Object || !user.Value.TryGetProperty("general", out var g) ||
                    g.ValueKind != JsonValueKind.Object || !g.TryGetProperty("wallpaperconfig", out var wc) ||
                    wc.ValueKind != JsonValueKind.Object || !wc.TryGetProperty("selectedwallpapers", out var sel) ||
                    sel.ValueKind != JsonValueKind.Object) continue;
                foreach (var mon in sel.EnumerateObject())
                {
                    if (mon.Value.ValueKind != JsonValueKind.Object || !mon.Value.TryGetProperty("file", out var f) || f.GetString() is not string file) continue;
                    return file.Replace('/', '\\');
                }
            }
        }
        catch (Exception ex) { App.Log(ex); }
        return null;
    }

    /// <summary>Image rapide : le fichier lui-même si c'est une image, sinon l'aperçu de Wallpaper Engine.</summary>
    private static ImageSource? SnapshotOf(string file)
    {
        try
        {
            var ext = Path.GetExtension(file).ToLowerInvariant();
            if (ext is ".jpg" or ".jpeg" or ".png" or ".bmp" && File.Exists(file)) return Load(file);
            var folder = Path.GetDirectoryName(file);
            foreach (var name in new[] { "preview.jpg", "preview.png", "preview.gif" })
            {
                var path = folder == null ? null : Path.Combine(folder, name);
                if (path != null && File.Exists(path)) return Load(path);
            }
        }
        catch (Exception ex) { App.Log(ex); }
        return null;
    }

    /// <summary>Pour un fond vidéo : une vraie image de la vidéo, en grand (fournie par Windows).</summary>
    public static async Task<ImageSource?> VideoFrameAsync()
    {
        try
        {
            var file = CurrentFile();
            if (file == null || !File.Exists(file) || Path.GetExtension(file).ToLowerInvariant() is not (".mp4" or ".webm" or ".mkv" or ".avi" or ".mov" or ".wmv")) return null;
            var sf = await Windows.Storage.StorageFile.GetFileFromPathAsync(file);
            using var thumb = await sf.GetThumbnailAsync(Windows.Storage.FileProperties.ThumbnailMode.SingleItem, 1600, Windows.Storage.FileProperties.ThumbnailOptions.ResizeThumbnail);
            if (thumb == null) return null;
            var ms = new MemoryStream();
            await thumb.AsStreamForRead().CopyToAsync(ms);
            ms.Position = 0;
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = ms;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch (Exception ex) { App.Log(ex); return null; }
    }

    private static ImageSource Load(string path)
    {
        // Première image (un aperçu .gif est animé)
        var dec = BitmapDecoder.Create(new Uri(path), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        var frame = dec.Frames[0];
        frame.Freeze();
        return frame;
    }

    // ------------------------------------------------------------ icônes du bureau Windows

    private static IntPtr DesktopIcons()
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows((top, _) =>
        {
            var view = FindWindowEx(top, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (view == IntPtr.Zero) return true;
            found = FindWindowEx(view, IntPtr.Zero, "SysListView32", null);
            return found == IntPtr.Zero;
        }, IntPtr.Zero);
        return found;
    }

    private static bool IconsWanted =>
        Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideIcons", 0) is not int v || v == 0;

    public static void HideDesktopIcons()
    {
        var h = DesktopIcons();
        if (h != IntPtr.Zero) ShowWindow(h, SW_HIDE);
    }

    /// <summary>Remet les icônes du bureau (si l'utilisateur ne les avait pas masquées dans Windows).</summary>
    public static void RestoreDesktopIcons()
    {
        var h = DesktopIcons();
        if (h != IntPtr.Zero && IconsWanted) ShowWindow(h, SW_SHOW);
    }
}
