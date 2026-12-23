using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace VeloCopy;

internal static class NativeIo
{
    public const uint GENERIC_READ = 0x80000000;
    public const uint GENERIC_WRITE = 0x40000000;
    public const uint FILE_SHARE_READ = 0x1;
    public const uint FILE_SHARE_WRITE = 0x2;
    public const uint FILE_SHARE_DELETE = 0x4;
    public const uint CREATE_ALWAYS = 2;
    public const uint OPEN_EXISTING = 3;
    public const uint FILE_ATTRIBUTE_NORMAL = 0x80;
    public const uint FILE_FLAG_BACKUP_SEMANTICS = 0x02000000;
    public const uint FILE_FLAG_SEQUENTIAL_SCAN = 0x08000000;
    public const uint FILE_FLAG_NO_BUFFERING = 0x20000000;

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern SafeFileHandle CreateFileW(string lpFileName, uint dwDesiredAccess, uint dwShareMode,
        IntPtr lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool ReadFile(SafeFileHandle hFile, IntPtr lpBuffer, int nNumberOfBytesToRead,
        out int lpNumberOfBytesRead, IntPtr lpOverlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool WriteFile(SafeFileHandle hFile, IntPtr lpBuffer, int nNumberOfBytesToWrite,
        out int lpNumberOfBytesWritten, IntPtr lpOverlapped);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern bool GetDiskFreeSpaceW(string? lpRootPathName, out uint lpSectorsPerCluster,
        out uint lpBytesPerSector, out uint lpNumberOfFreeClusters, out uint lpTotalNumberOfClusters);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool SetEndOfFile(SafeFileHandle hFile);
}

/// <summary>A buffer whose start address is aligned (required by unbuffered I/O).</summary>
internal sealed class AlignedBuffer : IDisposable
{
    private readonly IntPtr _raw;
    public IntPtr Ptr { get; }
    public int Size { get; }

    public AlignedBuffer(int size, int alignment)
    {
        Size = size;
        _raw = Marshal.AllocHGlobal(size + alignment);
        long addr = _raw.ToInt64();
        long aligned = (addr + alignment - 1) & ~((long)alignment - 1);
        Ptr = new IntPtr(aligned);
    }

    public void Dispose() => Marshal.FreeHGlobal(_raw);
}
