using System.Runtime.InteropServices;

namespace Xclener.Core.Services;

public sealed record RecycleBinInfo(long SizeBytes, long ItemCount);

/// <summary>
/// Queries and empties the Windows Recycle Bin using Shell32 P/Invoke.
/// </summary>
public sealed class RecycleBinService
{
    [StructLayout(LayoutKind.Sequential, Pack = 0)]
    private struct SHQUERYRBINFO
    {
        public int cbSize;
        public long i64Size;
        public long i64NumItems;
    }

    [Flags]
    private enum RecycleFlags : uint
    {
        SHERB_NOCONFIRMATION = 0x00000001,
        SHERB_NOPROGRESSUI = 0x00000002,
        SHERB_NOSOUND = 0x00000004
    }

    [DllImport("Shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHQueryRecycleBin(string? pszRootPath, ref SHQUERYRBINFO pSHQueryRBInfo);

    [DllImport("Shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHEmptyRecycleBin(IntPtr hwnd, string? pszRootPath, RecycleFlags dwFlags);

    public RecycleBinInfo Query()
    {
        var info = new SHQUERYRBINFO { cbSize = Marshal.SizeOf<SHQUERYRBINFO>() };
        int hr = SHQueryRecycleBin(null, ref info);
        if (hr != 0)
        {
            return new RecycleBinInfo(0, 0);
        }

        return new RecycleBinInfo(Math.Max(0, info.i64Size), Math.Max(0, info.i64NumItems));
    }

    public Task<bool> EmptyAsync(CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            const RecycleFlags flags =
                RecycleFlags.SHERB_NOCONFIRMATION |
                RecycleFlags.SHERB_NOPROGRESSUI |
                RecycleFlags.SHERB_NOSOUND;

            int hr = SHEmptyRecycleBin(IntPtr.Zero, null, flags);
            // S_OK (0) or E_UNEXPECTED/empty (-2147418113) when already empty
            return hr == 0;
        }, cancellationToken);
    }
}
