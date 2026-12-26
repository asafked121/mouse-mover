using System.Runtime.InteropServices;
using MouseMover.Core.Abstractions;
using MouseMover.Platform.Windows.Native;

namespace MouseMover.Platform.Windows.Input;

/// <summary>Issues strictly relative mouse micro-movement via Win32 SendInput (MOUSEEVENTF_MOVE only).</summary>
public sealed class WindowsInputSimulator : IInputSimulator
{
    private static readonly int InputSize = Marshal.SizeOf<NativeMethods.Input>();

    public bool MoveRelative(int dx, int dy)
    {
        NativeMethods.Input[] inputs =
        [
            new NativeMethods.Input
            {
                Type = NativeMethods.InputMouse,
                Data = new NativeMethods.InputUnion
                {
                    Mouse = new NativeMethods.MouseInput
                    {
                        Dx = dx,
                        Dy = dy,
                        MouseData = 0,
                        Flags = NativeMethods.MouseEventMove,
                        Time = 0,
                        ExtraInfo = 0,
                    },
                },
            },
        ];

        return NativeMethods.SendInput(1, inputs, InputSize) == 1;
    }
}
