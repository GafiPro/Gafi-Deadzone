using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using IOPath = System.IO.Path;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;
using GafiDeadzone.App.Services;
using GafiDeadzone.Core;

namespace GafiDeadzone.App;

public partial class MainWindow : Window
{
    private readonly DualSenseHidService _hidService = new();
    private readonly IVirtualGamepadBackend _virtualBackend = new ViiperVirtualGamepadBackend();
    private readonly ProfileStore _profileStore = new();
    private readonly ObservableCollection<DeadzoneProfile> _profiles = [];
    private readonly ObservableCollection<ControllerDeviceInfo> _controllerDevices = [];
    private readonly ObservableCollection<string> _logs = [];

    private DeadzoneProfile _profileSnapshot = DeadzoneProfile.CreateDefault();
    private CancellationTokenSource? _readCancellation;
    private Task? _readerTask;
    private bool _updatingControls;
    private bool _allowClose;
    private long _lastUiUpdate;
    private readonly object _stateSync = new();
    private GamepadState _latestState = GamepadState.Neutral;
    private volatile bool _processingEnabled = true;
    private string? _viiperExecutablePath;

    private DeadzoneProfile CurrentProfile
    {
        get => Volatile.Read(ref _profileSnapshot);
        set => Volatile.Write(ref _profileSnapshot, value);
    }

    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;
        _viiperExecutablePath = LoadViiperExecutablePath();

        foreach (var profile in _profileStore.Load())
        {
            _profiles.Add(profile);
        }

        if (_profiles.Count == 0)
        {
            _profiles.Add(DeadzoneProfile.CreateDefault());
        }

        CurrentProfile = _profiles[0];
        ProfileComboBox.ItemsSource = _profiles;
        ProfileComboBox.SelectedItem = CurrentProfile;
        ControllerDeviceComboBox.ItemsSource = _controllerDevices;
        LogsListBox.ItemsSource = _logs;

        UpdateSettingsControls();
        UpdateProcessingToggleVisuals();
        _hidService.StatusChanged += HidService_StatusChanged;
        _hidService.StateChanged += HidService_StateChanged;
        _virtualBackend.StatusChanged += VirtualBackend_StatusChanged;

        AddLog("Gafi Deadzone iniciado. Leitura USB e saída virtual XInput disponíveis.");
        if (!string.IsNullOrWhiteSpace(_profileStore.LastLoadErrorMessage))
        {
            AddLog($"Não foi possível carregar os perfis guardados. Foi carregado o perfil predefinido: {_profileStore.LastLoadErrorMessage}");
        }
    }

    public ObservableCollection<string> Logs => _logs;

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        RefreshStickPreview();
        await RefreshAvailableControllersAsync();
    }

    private async void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_allowClose)
        {
            return;
        }

        e.Cancel = true;
        await StopReaderAsync(updateUi: false);
        await _virtualBackend.DisposeAsync();
        _allowClose = true;
        Close();
    }

    private async void StartButton_Click(object sender, RoutedEventArgs e)
    {
        await StartReaderAsync(requireController: false);
    }

    private async Task<bool> StartReaderAsync(bool requireController)
    {
        if (_readerTask is { IsCompleted: false })
        {
            return true;
        }

        await RefreshAvailableControllersAsync();

        if (requireController && _controllerDevices.Count == 0)
        {
            ShowPage("Controller", ControllerPage, ControllerNavButton);
            MessageBox.Show(
                this,
                "Liga o DualSense ao PC por USB e atualiza a lista de comandos antes de ativar a saída virtual.",
                "Gafi Deadzone",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return false;
        }

        if (_controllerDevices.Count > 1 && ControllerDeviceComboBox.SelectedItem is not ControllerDeviceInfo)
        {
            ShowPage("Controller", ControllerPage, ControllerNavButton);
            MessageBox.Show(
                this,
                "Foram encontrados vários comandos. Seleciona o DualSense que pretendes utilizar.",
                "Gafi Deadzone",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return false;
        }

        if (ControllerDeviceComboBox.SelectedItem is ControllerDeviceInfo selectedDevice)
        {
            _hidService.SelectDevice(selectedDevice.DevicePath);
        }

        _readCancellation?.Dispose();
        _readCancellation = new CancellationTokenSource();
        _readerTask = _hidService.RunAsync(_readCancellation.Token);

        StartButton.IsEnabled = false;
        StopButton.IsEnabled = true;
        DashboardProcessingStatusText.Text = "A ler inputs";
        FooterStatusText.Text = _virtualBackend.IsRunning
            ? "Leitura USB ativa · Saída virtual XInput ativa"
            : "Pré-visualização ativa · Saída virtual desligada";
        AddLog("Leitura USB HID iniciada.");
        return true;
    }

    private async void StopButton_Click(object sender, RoutedEventArgs e)
    {
        await StopReaderAsync(updateUi: true);
    }

    private async Task StopReaderAsync(bool updateUi)
    {
        _readCancellation?.Cancel();

        if (_readerTask is not null)
        {
            try
            {
                await _readerTask.ConfigureAwait(true);
            }
            catch (OperationCanceledException)
            {
                // Normal when cancellation wins before the reader loop starts.
            }
            catch (Exception ex)
            {
                AddLog($"Erro ao parar a leitura: {ex.GetType().Name}: {ex.Message}");
            }
        }

        _readerTask = null;
        _readCancellation?.Dispose();
        _readCancellation = null;

        if (updateUi)
        {
            StartButton.IsEnabled = true;
            StopButton.IsEnabled = false;
            DashboardProcessingStatusText.Text = "Parado";
            FooterStatusText.Text = _virtualBackend.IsRunning
                ? "Leitura parada · Comando virtual a receber estado neutro"
                : "Leitura parada · DualSense não ocultado";
            AddLog("Leitura USB HID parada.");
        }
    }

    private async void RefreshControllers_Click(object sender, RoutedEventArgs e)
    {
        await RefreshAvailableControllersAsync();
    }

    private async Task RefreshAvailableControllersAsync()
    {
        var previousPath = _hidService.SelectedDevicePath;
        IReadOnlyList<ControllerDeviceInfo> devices;

        try
        {
            devices = await Task.Run(_hidService.GetAvailableDevices);
        }
        catch (Exception ex)
        {
            AddLog($"Falha ao atualizar a lista de comandos: {ex.GetType().Name}: {ex.Message}");
            ControllerStatusText.Text = "Não foi possível enumerar os comandos.";
            return;
        }

        _controllerDevices.Clear();
        foreach (var device in devices)
        {
            _controllerDevices.Add(device);
        }

        ControllerDeviceInfo? selected = null;

        if (!string.IsNullOrWhiteSpace(previousPath))
        {
            selected = _controllerDevices.FirstOrDefault(device =>
                string.Equals(device.DevicePath, previousPath, StringComparison.OrdinalIgnoreCase));
        }
        else if (_controllerDevices.Count == 1)
        {
            selected = _controllerDevices[0];
        }

        ControllerDeviceComboBox.SelectedItem = selected;

        if (selected is not null)
        {
            _hidService.SelectDevice(selected.DevicePath);
            ControllerStatusText.Text = $"Selecionado: {selected.DisplayLabel}";
        }
        else if (string.IsNullOrWhiteSpace(previousPath) && _controllerDevices.Count > 1)
        {
            _hidService.SelectDevice(null);
            ControllerStatusText.Text = "Foram encontrados vários comandos. Seleciona um.";
        }
        else if (_controllerDevices.Count == 0)
        {
            ControllerStatusText.Text = "À espera de um DualSense por USB.";
        }
        else
        {
            // Keep the previous path selected in the reader service if that device
            // was unplugged; do not silently switch to another physical controller.
            ControllerStatusText.Text = "O comando selecionado não está ligado.";
        }

        AddLog($"Lista de comandos atualizada: {_controllerDevices.Count} dispositivo(s) compatível(eis).");
    }

    private void ControllerDeviceComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ControllerDeviceComboBox.SelectedItem is not ControllerDeviceInfo selected)
        {
            return;
        }

        _hidService.SelectDevice(selected.DevicePath);
        ControllerStatusText.Text = $"Selecionado: {selected.DisplayLabel}";
        AddLog($"Comando selecionado: {selected.DisplayLabel}.");
    }

    private void HidService_StatusChanged(string status)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            ControllerStatusText.Text = status;
            DashboardControllerStatusText.Text = status;
            FooterStatusText.Text = status;
            AddLog(status);

            if (status.Contains("Leitura parada", StringComparison.OrdinalIgnoreCase))
            {
                StartButton.IsEnabled = true;
                StopButton.IsEnabled = false;
                DashboardProcessingStatusText.Text = "Parado";
            }
        }));
    }

    private void HidService_StateChanged(GamepadState state)
    {
        lock (_stateSync)
        {
            _latestState = state;
        }

        RenderStickState(state);
    }

    private void VirtualBackend_StatusChanged(string status)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            VirtualControllerStatusText.Text = status;
            DashboardVirtualStatusText.Text = _virtualBackend.IsRunning ? "Ligado · VIIPER" : "Desligado";
            UpdateProcessingToggleVisuals();
            FooterStatusText.Text = status;
            AddLog(status);
        }));
    }

    private async void StartVirtualButton_Click(object sender, RoutedEventArgs e)
    {
        if (_virtualBackend.IsRunning)
        {
            return;
        }

        try
        {
            await RefreshAvailableControllersAsync();
            if (_controllerDevices.Count == 0)
            {
                ShowPage("Controller", ControllerPage, ControllerNavButton);
                MessageBox.Show(
                    this,
                    "Não foi encontrado um DualSense por USB. Liga o comando e atualiza a lista.",
                    "Gafi Deadzone",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            if (_controllerDevices.Count > 1 && ControllerDeviceComboBox.SelectedItem is not ControllerDeviceInfo)
            {
                ShowPage("Controller", ControllerPage, ControllerNavButton);
                MessageBox.Show(
                    this,
                    "Foram encontrados vários comandos. Seleciona o DualSense que pretendes utilizar.",
                    "Gafi Deadzone",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            if (!await StartReaderAsync(requireController: true))
            {
                return;
            }

            StartVirtualButton.IsEnabled = false;
            VirtualControllerStatusText.Text = "A iniciar VIIPER e a criar o comando XInput…";
            await _virtualBackend.StartAsync(_viiperExecutablePath);
            UpdateProcessingToggleVisuals();
            DashboardVirtualStatusText.Text = "Ligado · VIIPER";
            FooterStatusText.Text = "DualSense USB → deadzone → comando virtual XInput";
        }
        catch (Exception ex)
        {
            StartVirtualButton.IsEnabled = true;
            VirtualControllerStatusText.Text = $"Falha ao iniciar: {ex.Message}";
            DashboardVirtualStatusText.Text = "Não disponível";
            AddLog($"Falha ao iniciar a saída virtual: {ex.GetType().Name}: {ex.Message}");
            MessageBox.Show(
                this,
                $"Não foi possível iniciar o comando virtual.\n\n{ex.Message}\n\nConfirma que o VIIPER e o usbip-win2 0.9.8.1 x64 estão instalados.",
                "Gafi Deadzone — saída virtual",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private async void StopVirtualButton_Click(object sender, RoutedEventArgs e)
    {
        await _virtualBackend.StopAsync();
        UpdateProcessingToggleVisuals();
        FooterStatusText.Text = _readerTask is { IsCompleted: false }
            ? "Pré-visualização USB ativa · Saída virtual desligada"
            : "Saída virtual desligada · DualSense físico não ocultado";
    }

    private void LocateViiper_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Localizar o executável VIIPER",
            Filter = "VIIPER executable (viiper.exe)|viiper.exe|Executáveis (*.exe)|*.exe",
            FileName = "viiper.exe",
            CheckFileExists = true
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _viiperExecutablePath = IOPath.GetFullPath(dialog.FileName);
            var settingsDirectory = IOPath.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "GafiDeadzone");
            Directory.CreateDirectory(settingsDirectory);
            File.WriteAllText(IOPath.Combine(settingsDirectory, "viiper-path.txt"), _viiperExecutablePath);
            VirtualControllerStatusText.Text = "VIIPER localizado. Pronto para iniciar.";
            AddLog("Caminho do viiper.exe guardado localmente.");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Não foi possível guardar o caminho do VIIPER: {ex.Message}", "Gafi Deadzone", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OpenViiperDocs_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "https://dualsenseclient.github.io/VIIPER/getting-started/installation/",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Não foi possível abrir o guia de instalação: {ex.Message}", "Gafi Deadzone", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static string? LoadViiperExecutablePath()
    {
        var localInstallPath = IOPath.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "VIIPER",
            "viiper.exe");

        var savedPathFile = IOPath.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "GafiDeadzone",
            "viiper-path.txt");

        try
        {
            if (File.Exists(savedPathFile))
            {
                var savedPath = File.ReadAllText(savedPathFile).Trim();
                if (File.Exists(savedPath))
                {
                    return IOPath.GetFullPath(savedPath);
                }
            }
        }
        catch
        {
            // Use the documented default installation location if the saved path is unreadable.
        }

        return File.Exists(localInstallPath) ? localInstallPath : null;
    }

    private void RenderLatestStickState()
    {
        GamepadState state;
        lock (_stateSync)
        {
            state = _latestState;
        }

        RenderStickState(state, bypassThrottle: true);
    }

    private void RenderStickState(GamepadState state, bool bypassThrottle = false)
    {
        var profile = CurrentProfile;
        var left = _processingEnabled
            ? StickProcessor.Process(state.LeftStick, profile.LeftStick)
            : state.LeftStick;
        var right = _processingEnabled
            ? StickProcessor.Process(state.RightStick, profile.RightStick)
            : state.RightStick;

        // Feed the same processed/bypassed stick values to the virtual XInput device.
        // This runs before the UI render throttle so game input is not limited to 30 Hz.
        _virtualBackend.UpdateState(XInputGamepadMapper.Map(state, profile, _processingEnabled));

        var isNeutral = state == GamepadState.Neutral;
        var now = Stopwatch.GetTimestamp();

        // The dashboard is intentionally throttled independently of the HID reader.
        // Neutral states and explicit UI changes bypass the throttle.
        if (!bypassThrottle && !isNeutral && now - _lastUiUpdate < Stopwatch.Frequency / 30)
        {
            return;
        }

        _lastUiUpdate = now;

        Dispatcher.BeginInvoke(new Action(() =>
        {
            DrawStick(LeftStickCanvas, state.LeftStick, left, profile.LeftStick);
            DrawStick(RightStickCanvas, state.RightStick, right, profile.RightStick);
            LeftStickValuesText.Text = $"X {state.LeftStick.X:+0.000;-0.000;0.000}  Y {state.LeftStick.Y:+0.000;-0.000;0.000}  →  {left.X:+0.000;-0.000;0.000}, {left.Y:+0.000;-0.000;0.000}";
            RightStickValuesText.Text = $"X {state.RightStick.X:+0.000;-0.000;0.000}  Y {state.RightStick.Y:+0.000;-0.000;0.000}  →  {right.X:+0.000;-0.000;0.000}, {right.Y:+0.000;-0.000;0.000}";
            LastInputText.Text = $"SEQ {state.SequenceNumber:X2}  ·  L2 {state.LeftTrigger:P0}  R2 {state.RightTrigger:P0}  ·  {state.Buttons}  ·  D-pad: {state.DPad}";
        }), System.Windows.Threading.DispatcherPriority.Background);
    }

    private void ProcessingToggleButton_Click(object sender, RoutedEventArgs e)
    {
        _processingEnabled = !_processingEnabled;
        UpdateProcessingToggleVisuals();
        RenderLatestStickState();
        AddLog(_processingEnabled
            ? "Processamento ativado na pré-visualização."
            : "Processamento desativado; a pré-visualização mostra o input original.");
        FooterStatusText.Text = _virtualBackend.IsRunning
            ? (_processingEnabled ? "Deadzone ativa na pré-visualização e no XInput" : "XInput ativo · Input original sem processamento")
            : (_processingEnabled ? "Deadzone ativa no preview · Saída virtual desligada" : "Deadzone desligada no preview · Input original");
    }

    private void UpdateProcessingToggleVisuals()
    {
        if (ProcessingToggleButton is null || ProcessingStatusText is null)
        {
            return;
        }

        ProcessingToggleButton.Content = _processingEnabled ? "Deadzone ON" : "Deadzone OFF";
        ProcessingToggleButton.Background = new SolidColorBrush(_processingEnabled
            ? Color.FromRgb(13, 148, 136)
            : Color.FromRgb(55, 65, 81));

        ProcessingStatusText.Text = _processingEnabled
            ? (_virtualBackend.IsRunning ? "ATIVA NO COMANDO VIRTUAL" : "ATIVA NO PREVIEW")
            : "DESATIVADA · INPUT ORIGINAL";
        ProcessingStatusText.Foreground = new SolidColorBrush(_processingEnabled
            ? Color.FromRgb(110, 231, 183)
            : Color.FromRgb(156, 163, 175));

        OutputBadgeText.Text = _virtualBackend.IsRunning ? "VIIPER / XINPUT" : "PREVIEW ONLY";
        DashboardVirtualStatusText.Text = _virtualBackend.IsRunning ? "Ligado · VIIPER" : "Desligado";
        StartVirtualButton.IsEnabled = !_virtualBackend.IsRunning;
        StopVirtualButton.IsEnabled = _virtualBackend.IsRunning;
    }

    private void DrawStick(Canvas canvas, StickVector original, StickVector processed, StickSettings settings)
    {
        canvas.Children.Clear();

        const double center = 89;
        const double radius = 72;

        var outer = new Ellipse
        {
            Width = radius * 2,
            Height = radius * 2,
            Stroke = new SolidColorBrush(Color.FromRgb(74, 91, 116)),
            StrokeThickness = 1.4,
            Fill = new SolidColorBrush(Color.FromRgb(19, 28, 41))
        };
        Canvas.SetLeft(outer, center - radius);
        Canvas.SetTop(outer, center - radius);
        canvas.Children.Add(outer);

        var zoneRadius = Math.Clamp(settings.Deadzone, 0f, 0.5f) * radius;
        Shape zone = settings.Mode == DeadzoneMode.Square
            ? new Rectangle
            {
                Width = zoneRadius * 2,
                Height = zoneRadius * 2,
                Stroke = new SolidColorBrush(Color.FromArgb(170, 242, 182, 109)),
                Fill = new SolidColorBrush(Color.FromArgb(28, 242, 182, 109)),
                StrokeThickness = 1
            }
            : new Ellipse
            {
                Width = zoneRadius * 2,
                Height = zoneRadius * 2,
                Stroke = new SolidColorBrush(Color.FromArgb(170, 242, 182, 109)),
                Fill = new SolidColorBrush(Color.FromArgb(28, 242, 182, 109)),
                StrokeThickness = 1
            };
        Canvas.SetLeft(zone, center - zoneRadius);
        Canvas.SetTop(zone, center - zoneRadius);
        canvas.Children.Add(zone);

        canvas.Children.Add(new Line
        {
            X1 = center - radius, X2 = center + radius, Y1 = center, Y2 = center,
            Stroke = new SolidColorBrush(Color.FromRgb(50, 64, 83)), StrokeThickness = 1
        });
        canvas.Children.Add(new Line
        {
            X1 = center, X2 = center, Y1 = center - radius, Y2 = center + radius,
            Stroke = new SolidColorBrush(Color.FromRgb(50, 64, 83)), StrokeThickness = 1
        });

        canvas.Children.Add(CreatePoint(original, center, radius, Color.FromRgb(75, 182, 242), 11));
        canvas.Children.Add(CreatePoint(processed, center, radius, Color.FromRgb(155, 140, 255), 8));
    }

    private static Ellipse CreatePoint(StickVector point, double center, double radius, Color color, double diameter)
    {
        var marker = new Ellipse
        {
            Width = diameter,
            Height = diameter,
            Fill = new SolidColorBrush(color),
            Stroke = new SolidColorBrush(Color.FromRgb(9, 14, 22)),
            StrokeThickness = 1.2
        };

        Canvas.SetLeft(marker, center + Math.Clamp(point.X, -1f, 1f) * radius - diameter / 2);
        Canvas.SetTop(marker, center - Math.Clamp(point.Y, -1f, 1f) * radius - diameter / 2);
        return marker;
    }

    private void Settings_Changed(object sender, RoutedEventArgs e) => UpdateProfileFromControls();
    private void Settings_Changed(object sender, SelectionChangedEventArgs e) => UpdateProfileFromControls();
    private void Settings_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) => UpdateProfileFromControls();

    private void UpdateProfileFromControls()
    {
        if (_updatingControls ||
            LeftModeComboBox is null ||
            RightModeComboBox is null ||
            LeftDeadzoneSlider is null ||
            RightDeadzoneSlider is null ||
            LeftEnabledCheckBox is null ||
            RightEnabledCheckBox is null)
        {
            return;
        }

        CurrentProfile = CurrentProfile with
        {
            LeftStick = new StickSettings
            {
                Enabled = LeftEnabledCheckBox.IsChecked == true,
                Mode = ReadMode(LeftModeComboBox),
                Deadzone = (float)(LeftDeadzoneSlider.Value / 100d)
            },
            RightStick = new StickSettings
            {
                Enabled = RightEnabledCheckBox.IsChecked == true,
                Mode = ReadMode(RightModeComboBox),
                Deadzone = (float)(RightDeadzoneSlider.Value / 100d)
            }
        };

        LeftDeadzoneValueText.Text = $"{LeftDeadzoneSlider.Value:0}%";
        RightDeadzoneValueText.Text = $"{RightDeadzoneSlider.Value:0}%";
        RefreshStickPreview();
    }

    private static DeadzoneMode ReadMode(ComboBox comboBox)
    {
        if (comboBox.SelectedItem is ComboBoxItem item &&
            Enum.TryParse<DeadzoneMode>(item.Tag?.ToString(), out var mode))
        {
            return mode;
        }

        return DeadzoneMode.Square;
    }

    private static void SelectMode(ComboBox comboBox, DeadzoneMode mode)
    {
        foreach (var item in comboBox.Items.OfType<ComboBoxItem>())
        {
            if (string.Equals(item.Tag?.ToString(), mode.ToString(), StringComparison.Ordinal))
            {
                comboBox.SelectedItem = item;
                return;
            }
        }
    }

    private void UpdateSettingsControls()
    {
        _updatingControls = true;
        LeftEnabledCheckBox.IsChecked = CurrentProfile.LeftStick.Enabled;
        RightEnabledCheckBox.IsChecked = CurrentProfile.RightStick.Enabled;
        SelectMode(LeftModeComboBox, CurrentProfile.LeftStick.Mode);
        SelectMode(RightModeComboBox, CurrentProfile.RightStick.Mode);
        LeftDeadzoneSlider.Value = CurrentProfile.LeftStick.Deadzone * 100f;
        RightDeadzoneSlider.Value = CurrentProfile.RightStick.Deadzone * 100f;
        LeftDeadzoneValueText.Text = $"{LeftDeadzoneSlider.Value:0}%";
        RightDeadzoneValueText.Text = $"{RightDeadzoneSlider.Value:0}%";
        ProfileNameTextBox.Text = CurrentProfile.Name;
        _updatingControls = false;
    }

    private void ResetSettings_Click(object sender, RoutedEventArgs e)
    {
        CurrentProfile = DeadzoneProfile.CreateDefault() with { Name = CurrentProfile.Name };
        UpdateSettingsControls();
        RefreshStickPreview();
        AddLog("Definições dos analógicos repostas.");
    }

    private void RefreshStickPreview()
    {
        if (LeftStickCanvas is null || RightStickCanvas is null)
        {
            return;
        }

        RenderLatestStickState();
    }

    private void SaveProfile_Click(object sender, RoutedEventArgs e)
    {
        UpdateProfileFromControls();

        var requestedName = ProfileNameTextBox.Text.Trim();
        var name = string.IsNullOrWhiteSpace(requestedName) ? CurrentProfile.Name : requestedName;
        var saved = CurrentProfile with { Name = name };

        var index = _profiles.ToList().FindIndex(profile =>
            string.Equals(profile.Name, name, StringComparison.OrdinalIgnoreCase));

        if (index >= 0)
        {
            _profiles[index] = saved;
        }
        else
        {
            _profiles.Add(saved);
        }

        CurrentProfile = saved;
        if (PersistProfiles())
        {
            ProfileComboBox.SelectedItem = _profiles.FirstOrDefault(profile =>
                string.Equals(profile.Name, name, StringComparison.OrdinalIgnoreCase));
            ProfileNameTextBox.Text = name;
            AddLog($"Perfil '{name}' guardado.");
        }
    }

    private void NewProfile_Click(object sender, RoutedEventArgs e)
    {
        var name = GetUniqueProfileName($"Custom {_profiles.Count + 1}");
        var profile = CurrentProfile with { Name = name };
        _profiles.Add(profile);
        CurrentProfile = profile;
        ProfileComboBox.SelectedItem = profile;
        UpdateSettingsControls();

        if (PersistProfiles())
        {
            AddLog($"Novo perfil '{name}' criado.");
        }
    }

    private void DeleteProfile_Click(object sender, RoutedEventArgs e)
    {
        if (_profiles.Count <= 1)
        {
            MessageBox.Show(this, "É necessário manter pelo menos um perfil.", "Gafi Deadzone", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (ProfileComboBox.SelectedItem is not DeadzoneProfile selected)
        {
            return;
        }

        _profiles.Remove(selected);
        CurrentProfile = _profiles[0];
        ProfileComboBox.SelectedItem = CurrentProfile;
        UpdateSettingsControls();

        if (PersistProfiles())
        {
            AddLog($"Perfil '{selected.Name}' eliminado.");
        }
    }

    private void ProfileComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingControls || ProfileComboBox.SelectedItem is not DeadzoneProfile selected)
        {
            return;
        }

        CurrentProfile = selected;
        UpdateSettingsControls();
        RefreshStickPreview();
        AddLog($"Perfil '{selected.Name}' selecionado.");
    }

    private void ImportProfile_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Importar perfil Gafi Deadzone",
            Filter = "Gafi Deadzone profile (*.json)|*.json|All files (*.*)|*.*"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            var imported = _profileStore.Import(dialog.FileName);
            imported = imported with { Name = GetUniqueProfileName(imported.Name) };
            _profiles.Add(imported);
            CurrentProfile = imported;
            ProfileComboBox.SelectedItem = imported;
            UpdateSettingsControls();

            if (PersistProfiles())
            {
                AddLog($"Perfil '{imported.Name}' importado.");
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Não foi possível importar o perfil: {ex.Message}", "Gafi Deadzone", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ExportProfile_Click(object sender, RoutedEventArgs e)
    {
        UpdateProfileFromControls();
        var safeFileName = string.Concat(CurrentProfile.Name.Select(character =>
            System.IO.IOPath.GetInvalidFileNameChars().Contains(character) ? '-' : character));

        var dialog = new SaveFileDialog
        {
            Title = "Exportar perfil Gafi Deadzone",
            Filter = "Gafi Deadzone profile (*.json)|*.json",
            FileName = $"{safeFileName}.json",
            DefaultExt = ".json",
            AddExtension = true
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _profileStore.Export(CurrentProfile, dialog.FileName);
            AddLog("Perfil exportado.");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Não foi possível exportar o perfil: {ex.Message}", "Gafi Deadzone", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private string GetUniqueProfileName(string requestedName)
    {
        var baseName = string.IsNullOrWhiteSpace(requestedName) ? "Imported profile" : requestedName.Trim();
        var candidate = baseName;
        var suffix = 2;

        while (_profiles.Any(profile =>
            string.Equals(profile.Name, candidate, StringComparison.OrdinalIgnoreCase)))
        {
            candidate = $"{baseName} ({suffix++})";
        }

        return candidate;
    }

    private bool PersistProfiles()
    {
        try
        {
            _profileStore.Save(_profiles);
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Não foi possível guardar os perfis: {ex.Message}", "Gafi Deadzone", MessageBoxButton.OK, MessageBoxImage.Error);
            AddLog($"Falha ao guardar perfis: {ex.GetType().Name}: {ex.Message}");
            return false;
        }
    }

    private void AddLog(string message)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(() => AddLog(message)));
            return;
        }

        _logs.Insert(0, $"[{DateTime.Now:HH:mm:ss.fff}] {message}");
        while (_logs.Count > 500)
        {
            _logs.RemoveAt(_logs.Count - 1);
        }
    }

    private void CopyLogs_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(string.Join(Environment.NewLine, _logs.Reverse()));
            FooterStatusText.Text = "Logs copiados.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Não foi possível copiar o log: {ex.Message}", "Gafi Deadzone", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ClearLogs_Click(object sender, RoutedEventArgs e) => _logs.Clear();

    private void DashboardNav_Click(object sender, RoutedEventArgs e) =>
        ShowPage("Dashboard", DashboardPage, DashboardNav);

    private void ControllerNav_Click(object sender, RoutedEventArgs e) =>
        ShowPage("Controller", ControllerPage, ControllerNavButton);

    private void DeadzoneNav_Click(object sender, RoutedEventArgs e) =>
        ShowPage("Deadzone", DeadzonePage, DeadzoneNavButton);

    private void ProfilesNav_Click(object sender, RoutedEventArgs e) =>
        ShowPage("Profiles", ProfilesPage, ProfilesNavButton);

    private void LogsNav_Click(object sender, RoutedEventArgs e) =>
        ShowPage("Logs", LogsPage, LogsNavButton);

    private void ShowPage(string title, UIElement page, Button activeNavigationButton)
    {
        DashboardPage.Visibility = Visibility.Collapsed;
        ControllerPage.Visibility = Visibility.Collapsed;
        DeadzonePage.Visibility = Visibility.Collapsed;
        ProfilesPage.Visibility = Visibility.Collapsed;
        LogsPage.Visibility = Visibility.Collapsed;

        page.Visibility = Visibility.Visible;
        PageTitleText.Text = title;
        UpdateNavigationStyle(activeNavigationButton);
    }

    private void UpdateNavigationStyle(Button activeButton)
    {
        var buttons = new[]
        {
            DashboardNav,
            ControllerNavButton,
            DeadzoneNavButton,
            ProfilesNavButton,
            LogsNavButton
        };

        foreach (var button in buttons)
        {
            button.Background = Brushes.Transparent;
            button.Foreground = (Brush)FindResource("TextSecondary");
        }

        activeButton.Background = new SolidColorBrush(Color.FromRgb(40, 38, 79));
        activeButton.Foreground = new SolidColorBrush(Color.FromRgb(197, 192, 255));
    }
}
