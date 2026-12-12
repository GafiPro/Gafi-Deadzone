using System.Diagnostics;
using System.IO;
using System.Windows;
using GafiDeadzone.App.Services;

namespace GafiDeadzone.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        ApplicationSetupResult setup;
        try
        {
            setup = ApplicationSetupService.Prepare();
        }
        catch (Exception ex)
        {
            setup = new ApplicationSetupResult(
                Environment.ProcessPath ?? string.Empty,
                ShouldRelaunch: false,
                Warning: $"A aplicação não conseguiu concluir a instalação inicial. Vai abrir a partir da localização atual.\n\n{ex.Message}");
        }

        if (!string.IsNullOrWhiteSpace(setup.Warning))
        {
            MessageBox.Show(
                setup.Warning,
                "Gafi Deadzone — instalação inicial",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }

        if (setup.ShouldRelaunch && File.Exists(setup.ExecutablePath))
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = setup.ExecutablePath,
                    WorkingDirectory = Path.GetDirectoryName(setup.ExecutablePath) ?? AppContext.BaseDirectory,
                    UseShellExecute = true
                });

                Shutdown();
                return;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Não foi possível iniciar a cópia instalada. A aplicação vai continuar a partir da localização atual.\n\n{ex.Message}",
                    "Gafi Deadzone",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        var mainWindow = new MainWindow();
        MainWindow = mainWindow;
        mainWindow.Show();
    }
}
