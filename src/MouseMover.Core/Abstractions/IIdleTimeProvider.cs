namespace MouseMover.Core.Abstractions;

/// <summary>Reads 32-bit OS tick counts for idle detection (Win32: GetLastInputInfo).</summary>
public interface IIdleTimeProvider
{
    uint GetLastInputTick();
    uint GetCurrentTick();
}
