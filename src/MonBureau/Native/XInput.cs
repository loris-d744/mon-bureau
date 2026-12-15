using System.Runtime.InteropServices;

namespace MonBureau.Native;

/// <summary>Lecture d'une manette Xbox (ou compatible XInput).</summary>
internal static class XInput
{
    [StructLayout(LayoutKind.Sequential)]
    public struct Gamepad
    {
        public ushort Buttons;
        public byte LeftTrigger, RightTrigger;
        public short ThumbLX, ThumbLY, ThumbRX, ThumbRY;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct State
    {
        public uint PacketNumber;
        public Gamepad Gamepad;
    }

    [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
    private static extern int XInputGetState(int index, out State state);

    public const ushort DPadUp = 0x0001, DPadDown = 0x0002, DPadLeft = 0x0004, DPadRight = 0x0008;
    public const ushort Start = 0x0010, Back = 0x0020;
    public const ushort LB = 0x0100, RB = 0x0200;
    public const ushort A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000;

    private static bool _unavailable;

    /// <summary>Renvoie l'état de la première manette branchée, ou null.</summary>
    public static Gamepad? GetFirst()
    {
        if (_unavailable) return null;
        try
        {
            for (int i = 0; i < 4; i++)
                if (XInputGetState(i, out var s) == 0) return s.Gamepad;
        }
        catch (DllNotFoundException) { _unavailable = true; }
        catch (EntryPointNotFoundException) { _unavailable = true; }
        return null;
    }
}
