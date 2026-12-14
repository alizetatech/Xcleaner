using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Xclener.Core.Services;

public sealed record DriveUsageInfo(
    string Name,
    string VolumeLabel,
    long TotalBytes,
    long UsedBytes,
    long FreeBytes,
    double UsedPercent)
{
    public string UsedFormatted => ByteFormatter.Format(UsedBytes);
    public string FreeFormatted => ByteFormatter.Format(FreeBytes);
    public string TotalFormatted => ByteFormatter.Format(TotalBytes);
    public string DisplayTitle => string.IsNullOrWhiteSpace(VolumeLabel) ? Name : $"{Name} ({VolumeLabel})";
}

public sealed record MemoryUsageInfo(
    long TotalBytes,
    long UsedBytes,
    long AvailableBytes,
    double UsedPercent)
{
    public string UsedFormatted => ByteFormatter.Format(UsedBytes);
    public string TotalFormatted => ByteFormatter.Format(TotalBytes);
    public string AvailableFormatted => ByteFormatter.Format(AvailableBytes);
}

public sealed record SystemMetricsSnapshot(
    double CpuPercent,
    MemoryUsageInfo Memory,
    IReadOnlyList<DriveUsageInfo> Drives);

/// <summary>
/// Reads real-time Windows CPU, RAM, and fixed-disk usage using native Win32 APIs and DriveInfo.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class SystemMetricsService
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FILETIME
    {
        public uint dwLowDateTime;
        public uint dwHighDateTime;

        public ulong ToUInt64() => ((ulong)dwHighDateTime << 32) | dwLowDateTime;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out FILETIME lpIdleTime, out FILETIME lpKernelTime, out FILETIME lpUserTime);

    private ulong _prevIdle;
    private ulong _prevKernel;
    private ulong _prevUser;
    private bool _hasPrevCpuSample;

    public SystemMetricsSnapshot Capture()
    {
        double cpu = SampleCpuPercent();
        MemoryUsageInfo memory = ReadMemory();
        IReadOnlyList<DriveUsageInfo> drives = ReadDrives();

        return new SystemMetricsSnapshot(cpu, memory, drives);
    }

    private double SampleCpuPercent()
    {
        if (!GetSystemTimes(out FILETIME idleFt, out FILETIME kernelFt, out FILETIME userFt))
        {
            return 0;
        }

        ulong idle = idleFt.ToUInt64();
        ulong kernel = kernelFt.ToUInt64();
        ulong user = userFt.ToUInt64();

        if (!_hasPrevCpuSample)
        {
            _prevIdle = idle;
            _prevKernel = kernel;
            _prevUser = user;
            _hasPrevCpuSample = true;
            return 0;
        }

        ulong idleDelta = idle - _prevIdle;
        ulong kernelDelta = kernel - _prevKernel;
        ulong userDelta = user - _prevUser;

        _prevIdle = idle;
        _prevKernel = kernel;
        _prevUser = user;

        // kernelDelta includes idleDelta on Windows.
        ulong total = kernelDelta + userDelta;
        if (total == 0)
        {
            return 0;
        }

        double busy = total > idleDelta ? total - idleDelta : 0;
        return Math.Clamp(busy / total * 100.0, 0, 100);
    }

    private static MemoryUsageInfo ReadMemory()
    {
        var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (!GlobalMemoryStatusEx(ref mem) || mem.ullTotalPhys == 0)
        {
            return new MemoryUsageInfo(0, 0, 0, 0);
        }

        long total = (long)Math.Min(long.MaxValue, mem.ullTotalPhys);
        long avail = (long)Math.Min(long.MaxValue, mem.ullAvailPhys);
        long used = Math.Max(0, total - avail);
        double percent = total > 0 ? Math.Clamp((double)used / total * 100.0, 0, 100) : 0;

        return new MemoryUsageInfo(total, used, avail, percent);
    }

    private static IReadOnlyList<DriveUsageInfo> ReadDrives()
    {
        var list = new List<DriveUsageInfo>();

        foreach (DriveInfo drive in DriveInfo.GetDrives())
        {
            try
            {
                if (!drive.IsReady || drive.DriveType != DriveType.Fixed)
                {
                    continue;
                }

                long total = drive.TotalSize;
                long free = drive.AvailableFreeSpace;
                long used = Math.Max(0, total - free);
                double percent = total > 0 ? Math.Clamp((double)used / total * 100.0, 0, 100) : 0;

                list.Add(new DriveUsageInfo(
                    drive.Name,
                    drive.VolumeLabel,
                    total,
                    used,
                    free,
                    percent));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Skip drives that are temporarily unavailable.
            }
        }

        return list;
    }
}
