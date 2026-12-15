using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MonBureau.Services;

/// <summary>
/// Écoute la touche Windows. Appuyée puis relâchée seule, elle ouvre la recherche de MonBureau
/// au lieu du menu Démarrer. Les raccourcis (Win+E, Win+D, Win+Maj+S…) marchent comme avant.
/// </summary>
public sealed class WinKeyHook : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101, WM_SYSKEYDOWN = 0x0104, WM_SYSKEYUP = 0x0105;
    private const int VK_LWIN = 0x5B, VK_RWIN = 0x5C;
    /// <summary>Touche « vide » (non attribuée) glissée avant le relâchement de Win, pour que Démarrer ne s'ouvre pas.</summary>
    private const byte VK_MASK = 0xE8;
    private const int LLKHF_INJECTED = 0x10;

    [StructLayout(LayoutKind.Sequential)]
    private struct KbdLlHookStruct
    {
        public int vkCode, scanCode, flags, time;
        public IntPtr dwExtraInfo;
    }

    private delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, HookProc fn, IntPtr hMod, uint threadId);
    [DllImport("user32.dll")]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);
    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? name);
    [DllImport("user32.dll")]
    private static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

    private readonly HookProc _proc; // gardé en vie : sinon le ramasse-miettes le libère et Windows plante le crochet
    private IntPtr _hook;
    private bool _winDown, _combo;

    /// <summary>La touche Windows a été appuyée puis relâchée seule.</summary>
    public event Action? Pressed;

    public WinKeyHook() => _proc = Callback;

    public void Start()
    {
        if (_hook != IntPtr.Zero) return;
        using var module = Process.GetCurrentProcess().MainModule;
        _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(module?.ModuleName), 0);
        if (_hook == IntPtr.Zero) App.Log(new InvalidOperationException("Crochet clavier refusé : " + Marshal.GetLastWin32Error()));
    }

    private IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            var k = Marshal.PtrToStructure<KbdLlHookStruct>(lParam);
            int msg = wParam.ToInt32();
            bool injected = (k.flags & LLKHF_INJECTED) != 0;
            bool isWin = k.vkCode is VK_LWIN or VK_RWIN;
            bool down = msg is WM_KEYDOWN or WM_SYSKEYDOWN, up = msg is WM_KEYUP or WM_SYSKEYUP;

            // Les touches simulées (par MonBureau ou d'autres logiciels) ne comptent pas
            if (!injected)
            {
                if (isWin && down)
                {
                    if (!_winDown) _combo = false;
                    _winDown = true;
                }
                else if (!isWin && down && _winDown)
                {
                    _combo = true; // Win + une autre touche : un raccourci Windows, on n'y touche pas
                }
                else if (isWin && up && _winDown)
                {
                    _winDown = false;
                    if (!_combo)
                    {
                        // Une touche vide juste avant le relâchement : Windows croit à un raccourci et n'ouvre pas Démarrer
                        keybd_event(VK_MASK, 0, 0, UIntPtr.Zero);
                        keybd_event(VK_MASK, 0, 2, UIntPtr.Zero);
                        var handler = Pressed;
                        if (handler != null) System.Windows.Application.Current.Dispatcher.BeginInvoke(handler);
                    }
                }
            }
        }
        return CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (_hook != IntPtr.Zero) UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
    }
}
