using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.Principal;

namespace Xclener.Core.Services;

/// <summary>
/// Helpers for checking Windows Administrator elevation and relaunching elevated.
/// </summary>
[SupportedOSPlatform("windows")]
public static class AdminHelper
{
    public static bool IsRunningAsAdmin()
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    public static bool TryRestartAsAdmin()
    {
        string? exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath))
        {
            return false;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = exePath,
                UseShellExecute = true,
                Verb = "runas"
            });
            return true;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // User declined the UAC prompt.
            return false;
        }
    }
}
