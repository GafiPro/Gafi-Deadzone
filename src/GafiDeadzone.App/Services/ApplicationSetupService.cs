using System.Reflection;
using System.Runtime.InteropServices;

namespace GafiDeadzone.App.Services;

internal sealed record ApplicationSetupResult(
    string ExecutablePath,
    bool ShouldRelaunch,
    string? Warning);

/// <summary>
/// Installs the self-contained single-file build in the current user's profile
/// on first launch, then ensures a Desktop shortcut points to that stable path.
/// No administrator rights or system-wide changes are required.
/// </summary>
internal static class ApplicationSetupService
{
    private const string ExecutableName = "GafiDeadzone.exe";
    private const string ProductFolder = "GafiDeadzone";

    public static ApplicationSetupResult Prepare()
    {
        var runningPath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(runningPath) || !File.Exists(runningPath))
        {
            throw new InvalidOperationException("Não foi possível determinar o executável em execução.");
        }

        if (!string.Equals(Path.GetFileName(runningPath), ExecutableName, StringComparison.OrdinalIgnoreCase))
        {
            return new ApplicationSetupResult(runningPath, false, null);
        }

        var targetPath = Path.GetFullPath(runningPath);
        var isSingleFile = string.IsNullOrEmpty(Assembly.GetEntryAssembly()?.Location);

        if (isSingleFile)
        {
            var installDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs",
                ProductFolder);

            Directory.CreateDirectory(installDirectory);
            var installedPath = Path.Combine(installDirectory, ExecutableName);

            if (!PathsEqual(runningPath, installedPath))
            {
                File.Copy(runningPath, installedPath, overwrite: true);
                targetPath = installedPath;
            }
        }

        string? warning = null;
        try
        {
            EnsureDesktopShortcut(targetPath);
        }
        catch (Exception ex)
        {
            warning = $"A aplicação está pronta, mas não foi possível criar o atalho no Ambiente de Trabalho.\n\n{ex.Message}";
        }

        return new ApplicationSetupResult(
            targetPath,
            ShouldRelaunch: !PathsEqual(runningPath, targetPath),
            Warning: warning);
    }

    private static void EnsureDesktopShortcut(string targetPath)
    {
        var desktopDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if (string.IsNullOrWhiteSpace(desktopDirectory))
        {
            throw new InvalidOperationException("O Windows não devolveu a pasta do Ambiente de Trabalho.");
        }

        Directory.CreateDirectory(desktopDirectory);
        var shortcutPath = Path.Combine(desktopDirectory, "Gafi Deadzone.lnk");

        var shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType is null)
        {
            throw new COMException("O Windows Script Host não está disponível para criar atalhos.");
        }

        object? shell = null;
        object? shortcut = null;
        try
        {
            shell = Activator.CreateInstance(shellType)
                ?? throw new COMException("Não foi possível iniciar o serviço de atalhos do Windows.");

            dynamic shellAutomation = shell;
            shortcut = shellAutomation.CreateShortcut(shortcutPath)
                ?? throw new COMException("O Windows não conseguiu criar o atalho.");

            dynamic shortcutAutomation = shortcut;
            shortcutAutomation.TargetPath = Path.GetFullPath(targetPath);
            shortcutAutomation.WorkingDirectory = Path.GetDirectoryName(targetPath) ?? AppContext.BaseDirectory;
            shortcutAutomation.Description = "Abrir Gafi Deadzone";
            shortcutAutomation.IconLocation = $"{targetPath},0";
            shortcutAutomation.Save();
        }
        finally
        {
            if (shortcut is not null && Marshal.IsComObject(shortcut))
            {
                Marshal.FinalReleaseComObject(shortcut);
            }

            if (shell is not null && Marshal.IsComObject(shell))
            {
                Marshal.FinalReleaseComObject(shell);
            }
        }
    }

    private static bool PathsEqual(string first, string second) =>
        string.Equals(
            Path.GetFullPath(first).TrimEnd(Path.DirectorySeparatorChar),
            Path.GetFullPath(second).TrimEnd(Path.DirectorySeparatorChar),
            StringComparison.OrdinalIgnoreCase);
}
