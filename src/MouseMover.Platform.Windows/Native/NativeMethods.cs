using System.Runtime.InteropServices;

namespace MouseMover.Platform.Windows.Native;

/// <summary>
/// Minimal, auditable Win32 P/Invoke surface strictly limited to the three permitted APIs
/// in AGENTS.md §7.3: SendInput, GetLastInputInfo, and SetThreadExecutionState.
/// Every import enforces System32-only DLL search paths to prevent DLL hijacking.
/// </summary>
internal static class NativeMethods
{
    internal const uint InputMouse = 0;
    internal const uint MouseEventMove = 0x0001;

    [Flags]
    internal enum ExecutionState : uint
    {
        SystemRequired = 0x00000001,
        DisplayRequired = 0x00000002,
        Continuous = 0x80000000,
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct LastInputInfo
    {
        public uint Size;
        public uint Time;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct MouseInput
    {
        public int Dx;
        public int Dy;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public nuint ExtraInfo;
    }

    // Included solely so InputUnion matches the exact native Win32 sizeof(INPUT)
    // required by SendInput (40 bytes on x64 / 28 bytes on x86). Never populated or sent.
    [StructLayout(LayoutKind.Sequential)]
    internal struct KeybdInput
    {
        public ushort VirtualKey;
        public ushort ScanCode;
        public uint Flags;
        public uint Time;
        public nuint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct HardwareInput
    {
        public uint Message;
        public ushort ParamL;
        public ushort ParamH;
    }

    [StructLayout(LayoutKind.Explicit)]
    internal struct InputUnion
    {
        [FieldOffset(0)]
        public MouseInput Mouse;

        [FieldOffset(0)]
        public KeybdInput Keyboard;

        [FieldOffset(0)]
        public HardwareInput Hardware;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Input
    {
        public uint Type;
        public InputUnion Data;
    }

    [DllImport("user32.dll", SetLastError = true, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static extern uint SendInput(uint inputCount, [In] Input[] inputs, int sizeOfInput);

    [DllImport("user32.dll", SetLastError = true, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetLastInputInfo(ref LastInputInfo lastInputInfo);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static extern ExecutionState SetThreadExecutionState(ExecutionState flags);
}
