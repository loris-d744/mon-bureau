using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using static MonBureau.Native.NativeMethods;

namespace MonBureau.Views;

/// <summary>
/// Les petits docks s'effacent quand une fenêtre passe dessous (la boîte « Exécuter » de Windows + R,
/// une appli posée en bas…) pour ne pas la recouvrir. Ils reviennent dès qu'elle s'en va,
/// ou quand la souris vient sur eux (ou tout en bas de l'écran, sous eux).
/// </summary>
public partial class BarWindow
{
    private bool _leftAway, _rightAway;

    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out RECT value, int size);

    private void WatchCorners(CursorPoint c)
    {
        bool menu = AnyMenuOpen();
        Update(LeftDock, ref _leftAway, menu);
        Update(RightDock, ref _rightAway, menu || _flyout?.IsOpen == true);

        void Update(FrameworkElement dock, ref bool away, bool busy)
        {
            if (!IsLoaded || dock.ActualWidth <= 0) { if (away) Bring(dock, ref away); return; }
            var r = ScreenRect(dock);
            // La souris dessus, ou tout en bas de l'écran juste sous lui : on le montre
            bool wanted = busy
                || c.X >= r.Left - 8 && c.X <= r.Right + 8 && c.Y >= r.Top - 8
                || !away && dock.IsMouseOver;
            bool hide = !wanted && WindowUnder(r);
            if (hide && !away) Send(dock, ref away);
            else if (!hide && away) Bring(dock, ref away);
        }
    }

    /// <summary>La place du petit dock à l'écran, en pixels.</summary>
    private static Rect ScreenRect(FrameworkElement e)
    {
        var a = e.PointToScreen(new Point(0, 0));
        var b = e.PointToScreen(new Point(e.ActualWidth, e.ActualHeight));
        return new Rect(a, b);
    }

    private static void Send(FrameworkElement dock, ref bool away)
    {
        away = true;
        var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(160));
        fade.Completed += (_, _) => { if (dock.Opacity < 0.05) dock.Visibility = Visibility.Hidden; };
        dock.BeginAnimation(OpacityProperty, fade);
    }

    private static void Bring(FrameworkElement dock, ref bool away)
    {
        away = false;
        dock.Visibility = Visibility.Visible;
        dock.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(200)));
    }

    /// <summary>Une fenêtre d'appli (pas MonBureau, pas le bureau) touche ce rectangle de l'écran.</summary>
    private static bool WindowUnder(Rect r)
    {
        bool found = false;
        uint own = (uint)Environment.ProcessId;
        var cls = new StringBuilder(64);
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h) || IsIconic(h)) return true;
            long ex = GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64();
            if ((ex & 0x20 /* WS_EX_TRANSPARENT : laisse passer la souris, c'est un calque */) != 0) return true;
            if ((ex & WS_EX_TOOLWINDOW) != 0 && (ex & WS_EX_APPWINDOW) == 0) return true;
            if (Native.NativeMethods.DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return true;
            GetWindowThreadProcessId(h, out uint pid);
            if (pid == own) return true;
            cls.Clear();
            GetClassName(h, cls, cls.Capacity);
            if (cls.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") return true;
            // Le cadre visible (sans la marge invisible des fenêtres de Windows 11)
            if (DwmGetWindowAttribute(h, 9 /* DWMWA_EXTENDED_FRAME_BOUNDS */, out RECT w, Marshal.SizeOf<RECT>()) != 0) return true;
            if (w.Right - w.Left < 8 || w.Bottom - w.Top < 8) return true;
            if (w.Left < r.Right && w.Right > r.Left && w.Top < r.Bottom && w.Bottom > r.Top) { found = true; return false; }
            return true;
        }, IntPtr.Zero);
        return found;
    }
}

public partial class BarWindow
{
    /// <summary>
    /// Les places du dock (sorti, avec de la marge pour deux applis de plus) et des petits docks, en pixels :
    /// les widgets ne s'y posent pas, sinon le dock les recouvrirait sur un petit écran.
    /// </summary>
    public IEnumerable<Rect> ReservedScreenRects()
    {
        if (!IsLoaded || Shell.ActualWidth <= 0) yield break;
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var dock = DockScreenRect();
        dock.Offset(0, -_slide.Y * VisualTreeHelper.GetDpi(this).DpiScaleY);
        dock.Inflate(DockSlot * _fit * dpi, 0);
        yield return dock;
        foreach (var d in new FrameworkElement[] { LeftDock, RightDock })
            if (d.ActualWidth > 0) yield return ScreenRect(d);
    }
}
