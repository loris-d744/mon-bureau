using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using MonBureau.Views;

namespace MonBureau;

/// <summary>
/// Mode vitrine : <c>MonBureau.exe --vitrine dossier</c>. Range les fenêtres ouvertes, photographie le vrai écran
/// (avec le vrai flou du verre) à chaque étape, puis remet tout comme avant et quitte.
/// Sert aux captures de la page du projet ; l'onglet « Général » des paramètres (clé Steam) n'est jamais montré.
/// </summary>
public partial class App
{
    private async Task RunShowcaseAsync(string dir)
    {
        Directory.CreateDirectory(dir);
        var minimized = new List<IntPtr>();
        var before = Settings.Widgets.Select(w => w.Id).ToHashSet();
        try
        {
            // Le bureau seul : les fenêtres sont réduites (et rouvertes à la fin)
            minimized = MinimizeAppWindows();
            _bar!.TestFreeze = true;
            _bar.Reveal(instant: true);
            await Task.Delay(9000);

            // Quelques widgets de démonstration si le bureau est vide (retirés à la fin)
            var have = Settings.Widgets.Select(w => w.Type).ToHashSet();
            foreach (var (type, size) in new[] { ("calendar", "s"), ("system", "m"), ("games", "l") })
                if (!have.Contains(type)) { _desktop!.TestAddWidget(type, size); await Task.Delay(300); }
            _desktop!.TestStopEditing();
            await Task.Delay(2500);
            Grab(dir, "1-bureau");

            _bar.TestHoverDock();
            await Task.Delay(260);
            Grab(dir, "2-dock");
            await Task.Delay(800);

            foreach (var (kind, name) in new[] { ("sound", "3-son"), ("net", "4-reglages-rapides"), ("tray", "5-icones-cachees") })
            {
                _bar.TestOpenFlyout(kind);
                await Task.Delay(1500);
                Grab(dir, name);
                _bar.TestCloseFlyout();
                await Task.Delay(400);
            }

            ((System.Windows.Controls.RadioButton)_desktop.FindName("TabApps")).IsChecked = true;
            _desktop.Expand(focusSearch: false);
            await Task.Delay(1600);
            Grab(dir, "6-applis");
            ((System.Windows.Controls.RadioButton)_desktop.FindName("TabGames")).IsChecked = true;
            await Task.Delay(1600);
            Grab(dir, "7-jeux");
            _desktop.Collapse();
            await Task.Delay(1000);

            var sw = SettingsWindow.Open(show: false, customTab: true);
            sw.Show();
            await Task.Delay(1200);
            Grab(dir, "8-personnaliser");
            sw.Close();
            await Task.Delay(500);

            OpenGameMenu();
            await Task.Delay(3500);
            Grab(dir, "9-menu-jeux");
            _gameMenu!.HideMenu();
            await Task.Delay(800);
        }
        catch (Exception ex) { Log(ex); File.WriteAllText(Path.Combine(dir, "erreur.txt"), ex.ToString()); }
        finally
        {
            try { _desktop?.TestRemoveWidgets(Settings.Widgets.Where(w => !before.Contains(w.Id)).Select(w => w.Id).ToList()); } catch { }
            await Task.Delay(800);
            // Rouvertes de la plus basse à la plus haute : celle qui était devant revient devant
            for (int i = minimized.Count - 1; i >= 0; i--) { ShowWindow(minimized[i], 9 /* SW_RESTORE */); await Task.Delay(60); }
            Quit();
        }
    }

    /// <summary>Réduit les fenêtres d'applis visibles (dans l'ordre où elles sont empilées, la plus haute d'abord).</summary>
    private static List<IntPtr> MinimizeAppWindows()
    {
        var list = new List<IntPtr>();
        uint own = (uint)Environment.ProcessId;
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h) || IsIconic(h) || GetWindowTextLength(h) == 0 || GetWindow(h, 4 /* GW_OWNER */) != IntPtr.Zero) return true;
            long ex = GetWindowLongPtr(h, -20).ToInt64();
            if ((ex & 0x80 /* TOOLWINDOW */) != 0 && (ex & 0x40000 /* APPWINDOW */) == 0) return true;
            if (DwmGetWindowAttribute(h, 14 /* CLOAKED */, out int cloaked, 4) == 0 && cloaked != 0) return true;
            GetWindowThreadProcessId(h, out uint pid);
            if (pid == own) return true;
            list.Add(h);
            return true;
        }, IntPtr.Zero);
        foreach (var h in list) ShowWindow(h, 6 /* SW_MINIMIZE */);
        return list;
    }

    /// <summary>Photographie l'écran principal tel qu'on le voit (le verre flouté par Windows compris).</summary>
    private static void Grab(string dir, string name)
    {
        int w = GetSystemMetrics(0), h = GetSystemMetrics(1);
        IntPtr screen = GetDC(IntPtr.Zero), mem = CreateCompatibleDC(screen), bmp = CreateCompatibleBitmap(screen, w, h);
        try
        {
            var old = SelectObject(mem, bmp);
            BitBlt(mem, 0, 0, w, h, screen, 0, 0, 0x00CC0020 | 0x40000000 /* SRCCOPY | CAPTUREBLT */);
            SelectObject(mem, old);
            var src = Imaging.CreateBitmapSourceFromHBitmap(bmp, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(src));
            using var fs = File.Create(Path.Combine(dir, name + ".png"));
            enc.Save(fs);
        }
        finally { DeleteObject(bmp); DeleteDC(mem); ReleaseDC(IntPtr.Zero, screen); }
    }

    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int i);
    private delegate bool EnumProc(IntPtr h, IntPtr p);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc f, IntPtr p);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] private static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] private static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int size);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int w, int h);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] private static extern bool BitBlt(IntPtr dst, int x, int y, int w, int h, IntPtr src, int sx, int sy, int rop);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
}
