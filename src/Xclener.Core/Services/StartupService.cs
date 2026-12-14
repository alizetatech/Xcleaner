using System.Runtime.Versioning;
using Microsoft.Win32;

namespace Xclener.Core.Services;

public enum StartupScope
{
    CurrentUser,
    LocalMachine
}

public sealed record StartupEntry(
    string Name,
    string Command,
    StartupScope Scope,
    bool IsEnabled,
    bool CanToggle);

/// <summary>
/// Reads and toggles Windows startup applications in the Registry (HKCU/HKLM Run keys).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class StartupService
{
    private const string RunSubKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupApprovedSubKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    public IReadOnlyList<StartupEntry> GetStartupEntries()
    {
        var entries = new List<StartupEntry>();

        ReadHive(Registry.CurrentUser, StartupScope.CurrentUser, canToggle: true, entries);
        ReadHive(Registry.LocalMachine, StartupScope.LocalMachine, canToggle: false, entries);

        return entries
            .OrderBy(e => e.Scope)
            .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public bool TrySetEnabled(StartupEntry entry, bool enabled, out string? error)
    {
        if (!entry.CanToggle || entry.Scope != StartupScope.CurrentUser)
        {
            error = "Los elementos de todo el sistema (HKLM) requieren permisos de administrador.";
            return false;
        }

        try
        {
            using RegistryKey? approvedKey = Registry.CurrentUser.CreateSubKey(StartupApprovedSubKey, writable: true);
            if (approvedKey is null)
            {
                error = "No se pudo abrir la clave StartupApproved en el Registro.";
                return false;
            }

            // Windows stores a 12-byte binary value where byte[0] == 0x02 means enabled and 0x03 means disabled.
            byte[] state = new byte[12];
            state[0] = enabled ? (byte)0x02 : (byte)0x03;
            approvedKey.SetValue(entry.Name, state, RegistryValueKind.Binary);

            error = null;
            return true;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException)
        {
            error = "Acceso denegado al modificar el Registro.";
            return false;
        }
    }

    private static void ReadHive(RegistryKey hive, StartupScope scope, bool canToggle, List<StartupEntry> target)
    {
        try
        {
            using RegistryKey? runKey = hive.OpenSubKey(RunSubKey, writable: false);
            if (runKey is null)
            {
                return;
            }

            using RegistryKey? approvedKey = hive.OpenSubKey(StartupApprovedSubKey, writable: false);

            foreach (string valueName in runKey.GetValueNames())
            {
                if (string.IsNullOrWhiteSpace(valueName))
                {
                    continue;
                }

                string command = runKey.GetValue(valueName)?.ToString() ?? string.Empty;
                bool isEnabled = IsStartupApprovedEnabled(approvedKey, valueName);

                target.Add(new StartupEntry(
                    valueName,
                    command,
                    scope,
                    isEnabled,
                    canToggle));
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException)
        {
            // Skip inaccessible registry hives gracefully.
        }
    }

    private static bool IsStartupApprovedEnabled(RegistryKey? approvedKey, string name)
    {
        if (approvedKey?.GetValue(name) is byte[] bytes && bytes.Length > 0)
        {
            // Even values (0x02, 0x00, 0x06) indicate enabled; odd values (0x03, 0x01) indicate disabled.
            return (bytes[0] & 0x01) == 0;
        }

        return true;
    }
}
