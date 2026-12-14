using Xclener.Core.Models;

namespace Xclener.Core.Rules;

/// <summary>
/// Provides a curated set of safe Windows and browser cleanup rules.
/// </summary>
public static class DefaultRulesProvider
{
    public static IReadOnlyList<CleanerRule> GetDefaultRules()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string windowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

        return
        [
            new CleanerRule(
                Id: "user-temp",
                Name: "Archivos temporales del usuario",
                Description: "Archivos temporales en %TEMP% con más de 30 minutos de antigüedad.",
                Category: CleanerCategory.System,
                Directories: [Path.GetTempPath()],
                MinimumAge: TimeSpan.FromMinutes(30),
                RequiresAdmin: false,
                EnabledByDefault: true),

            new CleanerRule(
                Id: "windows-temp",
                Name: "Temporales de Windows",
                Description: "Archivos temporales del sistema en Windows\\Temp (requiere permisos de administrador para algunos archivos).",
                Category: CleanerCategory.System,
                Directories: [Path.Combine(windowsDir, "Temp")],
                MinimumAge: TimeSpan.FromHours(1),
                RequiresAdmin: true,
                EnabledByDefault: true),

            new CleanerRule(
                Id: "thumbnail-cache",
                Name: "Caché de miniaturas",
                Description: "Archivos thumbcache_*.db del Explorador de Windows.",
                Category: CleanerCategory.System,
                Directories: [Path.Combine(localAppData, "Microsoft", "Windows", "Explorer")],
                SearchPattern: "thumbcache_*.db",
                IncludeSubdirectories: false,
                RequiresAdmin: false,
                EnabledByDefault: true),

            new CleanerRule(
                Id: "crash-dumps",
                Name: "Volcados de errores (CrashDumps)",
                Description: "Archivos .dmp generados tras cierres inesperados de aplicaciones.",
                Category: CleanerCategory.Logs,
                Directories: [Path.Combine(localAppData, "CrashDumps")],
                RequiresAdmin: false,
                EnabledByDefault: true),

            new CleanerRule(
                Id: "edge-cache",
                Name: "Caché de Microsoft Edge",
                Description: "Caché web y de scripts de Microsoft Edge (cierra Edge para limpiar todo).",
                Category: CleanerCategory.Browsers,
                Directories:
                [
                    Path.Combine(localAppData, "Microsoft", "Edge", "User Data", "Default", "Cache", "Cache_Data"),
                    Path.Combine(localAppData, "Microsoft", "Edge", "User Data", "Default", "Code Cache")
                ],
                RequiresAdmin: false,
                EnabledByDefault: true),

            new CleanerRule(
                Id: "chrome-cache",
                Name: "Caché de Google Chrome",
                Description: "Caché web y de scripts de Google Chrome (cierra Chrome para limpiar todo).",
                Category: CleanerCategory.Browsers,
                Directories:
                [
                    Path.Combine(localAppData, "Google", "Chrome", "User Data", "Default", "Cache", "Cache_Data"),
                    Path.Combine(localAppData, "Google", "Chrome", "User Data", "Default", "Code Cache")
                ],
                RequiresAdmin: false,
                EnabledByDefault: true),

            new CleanerRule(
                Id: "brave-cache",
                Name: "Caché de Brave",
                Description: "Caché web y de scripts de Brave Browser (cierra Brave para limpiar todo).",
                Category: CleanerCategory.Browsers,
                Directories:
                [
                    Path.Combine(localAppData, "BraveSoftware", "Brave-Browser", "User Data", "Default", "Cache", "Cache_Data"),
                    Path.Combine(localAppData, "BraveSoftware", "Brave-Browser", "User Data", "Default", "Code Cache")
                ],
                RequiresAdmin: false,
                EnabledByDefault: false)
        ];
    }
}
