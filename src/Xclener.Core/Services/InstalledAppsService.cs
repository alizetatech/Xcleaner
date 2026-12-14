using System.Diagnostics;
using System.Runtime.Versioning;
using Microsoft.Win32;
using Xclener.Core.Services;

namespace Xclener.Core.Services;

public sealed record InstalledAppEntry(
    string Name,
    string Publisher,
    string Version,
    long EstimatedSizeBytes,
    string InstallLocation,
    string UninstallString,
    StartupScope Scope)
{
    public string SizeFormatted => EstimatedSizeBytes > 0 ? ByteFormatter.Format(EstimatedSizeBytes) : "—";
}

public sealed record LeftoverDirectory(
    string FullPath,
    long SizeBytes,
    int FileCount)
{
    public string SizeFormatted => ByteFormatter.Format(SizeBytes);
}

public sealed record LeftoverCleanReport(
    int DeletedDirectories,
    long FreedBytes,
    int FailedItems);

/// <summary>
/// Reads installed Windows programs from the Registry, launches official uninstallers,
/// and detects orphaned leftover directories safely.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class InstalledAppsService
{
    private const string UninstallSubKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
    private const string Wow64UninstallSubKey = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall";

    private static readonly HashSet<string> ProtectedFolderNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Windows", "System32", "Program Files", "Program Files (x86)",
        "ProgramData", "Common Files", "Microsoft", "Temp", "Users"
    };

    public IReadOnlyList<InstalledAppEntry> GetInstalledApps()
    {
        var results = new List<InstalledAppEntry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        ReadHive(Registry.CurrentUser, UninstallSubKey, StartupScope.CurrentUser, results, seen);
        ReadHive(Registry.LocalMachine, UninstallSubKey, StartupScope.LocalMachine, results, seen);
        ReadHive(Registry.LocalMachine, Wow64UninstallSubKey, StartupScope.LocalMachine, results, seen);

        return results
            .OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<int?> LaunchUninstallerAsync(InstalledAppEntry app, CancellationToken cancellationToken = default)
    {
        (string fileName, string arguments) = ParseUninstallCommand(app.UninstallString);
        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new InvalidOperationException("No se encontró un comando de desinstalación válido.");
        }

        using Process? process = Process.Start(new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            UseShellExecute = true
        });

        if (process is null)
        {
            return null;
        }

        await process.WaitForExitAsync(cancellationToken);
        return process.ExitCode;
    }

    public Task<IReadOnlyList<LeftoverDirectory>> FindLeftoversAsync(
        InstalledAppEntry app,
        IReadOnlyList<string>? extraSearchRoots = null,
        CancellationToken cancellationToken = default)
    {
        return Task.Run<IReadOnlyList<LeftoverDirectory>>(() =>
        {
            var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (!string.IsNullOrWhiteSpace(app.InstallLocation) &&
                Directory.Exists(app.InstallLocation) &&
                !IsProtectedRoot(app.InstallLocation))
            {
                candidates.Add(Path.GetFullPath(app.InstallLocation).TrimEnd(Path.DirectorySeparatorChar));
            }

            string cleanAppName = SanitizeFolderName(app.Name);
            if (cleanAppName.Length >= 4)
            {
                IEnumerable<string> roots = extraSearchRoots ??
                [
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)
                ];

                foreach (string root in roots)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
                    {
                        continue;
                    }

                    string directMatch = Path.Combine(root, cleanAppName);
                    if (Directory.Exists(directMatch) && !IsProtectedRoot(directMatch))
                    {
                        candidates.Add(Path.GetFullPath(directMatch));
                    }

                    if (!string.IsNullOrWhiteSpace(app.Publisher))
                    {
                        string cleanPublisher = SanitizeFolderName(app.Publisher);
                        if (cleanPublisher.Length >= 3)
                        {
                            string nestedMatch = Path.Combine(root, cleanPublisher, cleanAppName);
                            if (Directory.Exists(nestedMatch) && !IsProtectedRoot(nestedMatch))
                            {
                                candidates.Add(Path.GetFullPath(nestedMatch));
                            }
                        }
                    }
                }
            }

            var leftovers = new List<LeftoverDirectory>();
            foreach (string dir in candidates)
            {
                cancellationToken.ThrowIfCancellationRequested();
                (long size, int count) = MeasureDirectory(dir, cancellationToken);
                leftovers.Add(new LeftoverDirectory(dir, size, count));
            }

            return leftovers.OrderByDescending(l => l.SizeBytes).ToList();
        }, cancellationToken);
    }

    public LeftoverCleanReport DeleteLeftovers(IEnumerable<LeftoverDirectory> leftovers)
    {
        int deletedDirs = 0;
        long freedBytes = 0;
        int failed = 0;

        foreach (LeftoverDirectory dir in leftovers)
        {
            if (!Directory.Exists(dir.FullPath) || IsProtectedRoot(dir.FullPath))
            {
                continue;
            }

            try
            {
                Directory.Delete(dir.FullPath, recursive: true);
                deletedDirs++;
                freedBytes += dir.SizeBytes;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
            {
                failed++;
            }
        }

        return new LeftoverCleanReport(deletedDirs, freedBytes, failed);
    }

    public static (string FileName, string Arguments) ParseUninstallCommand(string rawCommand)
    {
        string cmd = rawCommand.Trim();
        if (string.IsNullOrWhiteSpace(cmd))
        {
            return (string.Empty, string.Empty);
        }

        if (cmd.StartsWith('"'))
        {
            int closingQuote = cmd.IndexOf('"', 1);
            if (closingQuote > 1)
            {
                string exe = cmd[1..closingQuote];
                string args = cmd[(closingQuote + 1)..].Trim();
                return (exe, args);
            }
        }

        int exeIndex = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (exeIndex >= 0)
        {
            int splitPos = exeIndex + 4;
            string exe = cmd[..splitPos].Trim();
            string args = cmd[splitPos..].Trim();

            // Convert MsiExec /I{GUID} to /X{GUID} for uninstall if needed.
            if (exe.EndsWith("msiexec.exe", StringComparison.OrdinalIgnoreCase) &&
                args.Contains("/I", StringComparison.OrdinalIgnoreCase))
            {
                args = args.Replace("/I", "/X", StringComparison.OrdinalIgnoreCase);
            }

            return (exe, args);
        }

        return (cmd, string.Empty);
    }

    private static void ReadHive(
        RegistryKey hive,
        string subKeyPath,
        StartupScope scope,
        List<InstalledAppEntry> target,
        HashSet<string> seen)
    {
        try
        {
            using RegistryKey? baseKey = hive.OpenSubKey(subKeyPath, writable: false);
            if (baseKey is null)
            {
                return;
            }

            foreach (string subName in baseKey.GetSubKeyNames())
            {
                try
                {
                    using RegistryKey? appKey = baseKey.OpenSubKey(subName, writable: false);
                    if (appKey is null)
                    {
                        continue;
                    }

                    if (appKey.GetValue("SystemComponent") is int sys && sys == 1)
                    {
                        continue;
                    }

                    if (appKey.GetValue("ParentKeyName") is not null)
                    {
                        continue;
                    }

                    string? displayName = appKey.GetValue("DisplayName")?.ToString()?.Trim();
                    string? uninstallString = appKey.GetValue("UninstallString")?.ToString()?.Trim();

                    if (string.IsNullOrWhiteSpace(displayName) || string.IsNullOrWhiteSpace(uninstallString))
                    {
                        continue;
                    }

                    string version = appKey.GetValue("DisplayVersion")?.ToString()?.Trim() ?? string.Empty;
                    string dedupeKey = $"{displayName}|{version}";
                    if (!seen.Add(dedupeKey))
                    {
                        continue;
                    }

                    string publisher = appKey.GetValue("Publisher")?.ToString()?.Trim() ?? "Desconocido";
                    string installLocation = appKey.GetValue("InstallLocation")?.ToString()?.Trim() ?? string.Empty;

                    long sizeBytes = 0;
                    if (appKey.GetValue("EstimatedSize") is int sizeKb && sizeKb > 0)
                    {
                        sizeBytes = sizeKb * 1024L;
                    }

                    target.Add(new InstalledAppEntry(
                        displayName,
                        publisher,
                        version,
                        sizeBytes,
                        installLocation,
                        uninstallString,
                        scope));
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException)
                {
                    // Skip protected registry entries.
                }
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException)
        {
            // Skip inaccessible registry hives.
        }
    }

    private static bool IsProtectedRoot(string path)
    {
        string normalized = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (Path.GetPathRoot(normalized)?.TrimEnd(Path.DirectorySeparatorChar) == normalized)
        {
            return true;
        }

        string? folderName = Path.GetFileName(normalized);
        return string.IsNullOrWhiteSpace(folderName) || ProtectedFolderNames.Contains(folderName);
    }

    private static string SanitizeFolderName(string name)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        return new string(name.Where(c => !invalid.Contains(c)).ToArray()).Trim();
    }

    private static (long SizeBytes, int FileCount) MeasureDirectory(string dir, CancellationToken cancellationToken)
    {
        long total = 0;
        int count = 0;

        var options = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            RecurseSubdirectories = true,
            AttributesToSkip = FileAttributes.ReparsePoint
        };

        try
        {
            foreach (FileInfo file in new DirectoryInfo(dir).EnumerateFiles("*", options))
            {
                cancellationToken.ThrowIfCancellationRequested();
                total += file.Length;
                count++;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best-effort measurement.
        }

        return (total, count);
    }
}
