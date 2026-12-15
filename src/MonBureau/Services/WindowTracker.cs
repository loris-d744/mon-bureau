using System.Diagnostics;
using System.Text;
using System.Windows.Media;
using MonBureau.Models;
using MonBureau.Native;
using static MonBureau.Native.NativeMethods;

namespace MonBureau.Services;

public sealed class OpenWindow : Observable
{
    public IntPtr Handle { get; init; }
    private string _title = "";
    public string Title { get => _title; set => Set(ref _title, value); }
    public ImageSource? Icon { get; set; }
    private bool _active;
    public bool IsActive { get => _active; set => Set(ref _active, value); }
}

/// <summary>Liste les fenêtres ouvertes, comme la barre des tâches de Windows.</summary>
public static class WindowTracker
{
    private static readonly Dictionary<IntPtr, ImageSource?> IconCache = new();
    private static readonly uint OwnPid = (uint)Environment.ProcessId;

    public static List<(IntPtr hwnd, string title)> Enumerate()
    {
        var list = new List<(IntPtr, string)>();
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h)) return true;
            if (GetWindow(h, GW_OWNER) != IntPtr.Zero) return true;
            long ex = GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64();
            if ((ex & WS_EX_TOOLWINDOW) != 0 && (ex & WS_EX_APPWINDOW) == 0) return true;
            if (DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return true;
            GetWindowThreadProcessId(h, out uint pid);
            if (pid == OwnPid) return true;
            int len = GetWindowTextLength(h);
            if (len == 0) return true;
            var sb = new StringBuilder(len + 1);
            GetWindowText(h, sb, sb.Capacity);
            var cls = new StringBuilder(64);
            GetClassName(h, cls, cls.Capacity);
            var c = cls.ToString();
            if (c is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") return true;
            list.Add((h, sb.ToString()));
            return true;
        }, IntPtr.Zero);
        return list;
    }

    public static ImageSource? GetIcon(IntPtr hwnd)
    {
        if (IconCache.TryGetValue(hwnd, out var cached)) return cached;
        ImageSource? img = null;

        // L'exe du processus donne en général la meilleure icône
        GetWindowThreadProcessId(hwnd, out uint pid);
        var exe = GetProcessPath(pid);
        if (exe != null && !exe.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase))
            img = ShellIcons.FromFile(exe);

        if (img == null)
        {
            foreach (var type in new[] { 1, 2, 0 }) // ICON_BIG, ICON_SMALL2, ICON_SMALL
            {
                SendMessageTimeout(hwnd, WM_GETICON, new IntPtr(type), IntPtr.Zero, 0x2, 100, out IntPtr h);
                if (h != IntPtr.Zero) { img = ShellIcons.FromHIcon(h); break; }
            }
        }
        if (img == null)
        {
            var h = GetClassLongPtr(hwnd, GCLP_HICON);
            if (h != IntPtr.Zero) img = ShellIcons.FromHIcon(h);
        }
        IconCache[hwnd] = img;
        return img;
    }

    public static void Forget(IntPtr hwnd) => IconCache.Remove(hwnd);

    /// <summary>Clic sur une fenêtre dans la barre : l'affiche, ou la réduit si elle est déjà devant.</summary>
    public static void Toggle(IntPtr hwnd, IntPtr lastForeground)
    {
        if (hwnd == lastForeground && !IsIconic(hwnd))
        {
            ShowWindow(hwnd, SW_MINIMIZE);
            return;
        }
        if (IsIconic(hwnd)) ShowWindow(hwnd, SW_RESTORE);
        SetForegroundWindow(hwnd);
    }

    /// <summary>Réduit toutes les fenêtres pour revenir au bureau.</summary>
    public static void MinimizeAll()
    {
        foreach (var (h, _) in Enumerate())
            if (!IsIconic(h)) ShowWindow(h, SW_MINIMIZE);
    }
}
