using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace MonBureau.Services;

/// <summary>
/// Rend la mémoire à Windows quand on n'en a plus besoin : après le démarrage, après la fermeture
/// d'un grand panneau ou du menu de jeux, et de temps en temps quand rien ne se passe.
/// </summary>
public static class Memory
{
    private static DispatcherTimer? _soon, _idle;

    [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll")] private static extern bool SetProcessWorkingSetSize(IntPtr p, IntPtr min, IntPtr max);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int i);

    /// <summary>Largeur réelle de l'écran en pixels (pas en unités WPF).</summary>
    public static int ScreenPixelWidth => Math.Max(1280, GetSystemMetrics(0));

    /// <summary>Planifie un ménage dans quelques secondes (les appels rapprochés n'en font qu'un).</summary>
    public static void TrimSoon(int seconds = 4)
    {
        var d = System.Windows.Application.Current?.Dispatcher;
        if (d == null) return;
        if (!d.CheckAccess()) { d.BeginInvoke(() => TrimSoon(seconds)); return; }
        _soon ??= new DispatcherTimer(DispatcherPriority.ApplicationIdle);
        _soon.Stop();
        _soon.Interval = TimeSpan.FromSeconds(seconds);
        _soon.Tick -= OnSoon;
        _soon.Tick += OnSoon;
        _soon.Start();
    }

    /// <summary>Ménage au démarrage puis toutes les 10 minutes.</summary>
    public static void Start()
    {
        TrimSoon(15);
        _idle = new DispatcherTimer(DispatcherPriority.ApplicationIdle) { Interval = TimeSpan.FromMinutes(10) };
        _idle.Tick += (_, _) => Trim();
        _idle.Start();
    }

    private static void OnSoon(object? s, EventArgs e) { _soon?.Stop(); Trim(); }

    public static void Trim()
    {
        try
        {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
            GC.Collect();
            SetProcessWorkingSetSize(GetCurrentProcess(), (IntPtr)(-1), (IntPtr)(-1));
        }
        catch { }
    }
}
