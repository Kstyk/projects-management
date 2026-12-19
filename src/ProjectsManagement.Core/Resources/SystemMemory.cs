using ProjectsManagement.Core.Interop;

namespace ProjectsManagement.Core.Resources;

/// <summary>RAM of this computer.</summary>
public sealed record SystemMemory(long TotalBytes, long AvailableBytes)
{
    public long UsedBytes => TotalBytes - AvailableBytes;

    public static SystemMemory Read()
    {
        var status = new NativeMethods.MemoryStatusEx { Length = (uint)System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.MemoryStatusEx>() };
        return NativeMethods.GlobalMemoryStatusEx(ref status)
            ? new SystemMemory((long)status.TotalPhysical, (long)status.AvailablePhysical)
            : new SystemMemory(0, 0);
    }
}
