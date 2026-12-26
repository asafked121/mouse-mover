using System.Runtime.InteropServices;
using MouseMover.Core.Abstractions;
using MouseMover.Platform.Windows.Native;

namespace MouseMover.Platform.Windows.Input;

/// <summary>Reads elapsed idle tick timestamp strictly via Win32 GetLastInputInfo.</summary>
public sealed class WindowsIdleTimeProvider : IIdleTimeProvider
{
    private static readonly uint StructSize = (uint)Marshal.SizeOf<NativeMethods.LastInputInfo>();

    public uint GetLastInputTick()
    {
        NativeMethods.LastInputInfo info = new() { Size = StructSize };
        return NativeMethods.GetLastInputInfo(ref info) ? info.Time : GetCurrentTick();
    }

    public uint GetCurrentTick() => unchecked((uint)Environment.TickCount);
}
