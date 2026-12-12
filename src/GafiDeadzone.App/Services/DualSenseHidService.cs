using System.IO;
using GafiDeadzone.Core;
using HidSharp;

namespace GafiDeadzone.App.Services;

/// <summary>
/// Describes one supported DualSense HID collection. DevicePath is kept for
/// selecting a specific collection but is not shown in the normal UI.
/// </summary>
public sealed record ControllerDeviceInfo(
    string DevicePath,
    int ProductId,
    string DisplayName,
    int InputReportLength)
{
    public string DisplayLabel => $"{DisplayName} · USB · PID {ProductId:X4}";

    public override string ToString() => DisplayLabel;
}

/// <summary>
/// Reads standard DualSense USB gamepad reports. It does not hide devices,
/// install drivers, or write output reports to the physical controller.
/// </summary>
public sealed class DualSenseHidService
{
    private const int DiscoveryIntervalMilliseconds = 600;
    private const int ReadTimeoutMilliseconds = 250;

    private static readonly int[] SupportedProductIds =
    [
        DualSenseUsbReportParser.DualSenseProductId,
        DualSenseUsbReportParser.DualSenseEdgeProductId
    ];

    private string? _selectedDevicePath;

    public event Action<GamepadState>? StateChanged;
    public event Action<string>? StatusChanged;

    public string? SelectedDevicePath => Volatile.Read(ref _selectedDevicePath);

    public void SelectDevice(string? devicePath)
    {
        Volatile.Write(ref _selectedDevicePath,
            string.IsNullOrWhiteSpace(devicePath) ? null : devicePath);
    }

    /// <summary>
    /// Enumerates only HID collections whose report size can carry the known
    /// DualSense USB input report. Call this from the UI on explicit refresh.
    /// </summary>
    public IReadOnlyList<ControllerDeviceInfo> GetAvailableDevices()
    {
        return EnumerateSupportedDevices()
            .Select(device => new ControllerDeviceInfo(
                device.DevicePath,
                device.ProductID,
                GetDisplayName(device),
                device.GetMaxInputReportLength()))
            .GroupBy(device => device.DevicePath, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .OrderBy(device => device.DisplayLabel, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public Task RunAsync(CancellationToken cancellationToken) =>
        Task.Run(() => ReadLoop(cancellationToken), cancellationToken);

    private void ReadLoop(CancellationToken cancellationToken)
    {
        var lastStatus = string.Empty;

        void PublishStatus(string status)
        {
            if (string.Equals(lastStatus, status, StringComparison.Ordinal))
            {
                return;
            }

            lastStatus = status;
            StatusChanged?.Invoke(status);
        }

        while (!cancellationToken.IsCancellationRequested)
        {
            HidDevice[] devices;

            try
            {
                devices = EnumerateSupportedDevices().ToArray();
            }
            catch (Exception ex) when (IsDeviceException(ex))
            {
                PublishStatus($"Não foi possível enumerar os comandos: {ex.Message}");
                cancellationToken.WaitHandle.WaitOne(DiscoveryIntervalMilliseconds);
                continue;
            }

            if (devices.Length == 0)
            {
                PublishNeutralState();
                PublishStatus("À espera de um DualSense por USB");
                cancellationToken.WaitHandle.WaitOne(DiscoveryIntervalMilliseconds);
                continue;
            }

            var selectedPath = SelectedDevicePath;

            if (string.IsNullOrWhiteSpace(selectedPath))
            {
                if (devices.Length == 1)
                {
                    selectedPath = devices[0].DevicePath;
                    SelectDevice(selectedPath);
                }
                else
                {
                    PublishState(GamepadState.Neutral);
                    PublishStatus("Foram detetados vários comandos. Seleciona o que pretendes utilizar.");
                    cancellationToken.WaitHandle.WaitOne(DiscoveryIntervalMilliseconds);
                    continue;
                }
            }

            var selectedDevice = devices.FirstOrDefault(device =>
                string.Equals(device.DevicePath, selectedPath, StringComparison.OrdinalIgnoreCase));

            if (selectedDevice is null)
            {
                PublishState(GamepadState.Neutral);
                PublishStatus("O comando selecionado não está ligado. A tentar reconectar…");
                cancellationToken.WaitHandle.WaitOne(DiscoveryIntervalMilliseconds);
                continue;
            }

            try
            {
                var deviceName = GetDisplayName(selectedDevice);
                PublishStatus($"Ligado: {deviceName} · USB HID");

                using var stream = selectedDevice.Open();
                stream.ReadTimeout = ReadTimeoutMilliseconds;

                var buffer = new byte[DualSenseUsbReportParser.UsbInputReportLength];

                while (!cancellationToken.IsCancellationRequested)
                {
                    if (!string.Equals(SelectedDevicePath, selectedPath, StringComparison.OrdinalIgnoreCase))
                    {
                        // A user selected a different controller while the previous
                        // HID stream was open. Close it and bind to the new selection.
                        break;
                    }

                    int bytesRead;

                    try
                    {
                        bytesRead = stream.Read(buffer, 0, buffer.Length);
                    }
                    catch (TimeoutException)
                    {
                        continue;
                    }

                    if (bytesRead <= 0)
                    {
                        break;
                    }

                    if (DualSenseUsbReportParser.TryParse(buffer.AsSpan(0, bytesRead), out var state))
                    {
                        PublishState(state with { DeviceName = deviceName });
                    }
                    else
                    {
                        PublishStatus("Foi recebido um relatório HID com formato inesperado.");
                    }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex) when (IsDeviceException(ex))
            {
                PublishStatus($"Falha na ligação HID: {ex.Message}");
            }
            catch (Exception ex)
            {
                PublishStatus($"Erro inesperado na leitura HID: {ex.GetType().Name}: {ex.Message}");
            }

            PublishState(GamepadState.Neutral);

            if (!cancellationToken.IsCancellationRequested)
            {
                PublishStatus("Comando desligado — a tentar reconectar…");
                cancellationToken.WaitHandle.WaitOne(DiscoveryIntervalMilliseconds);
            }
        }

        PublishState(GamepadState.Neutral);
        PublishStatus("Leitura parada.");
    }

    private static IEnumerable<HidDevice> EnumerateSupportedDevices() =>
        DeviceList.Local.GetHidDevices().Where(device =>
            device.VendorID == DualSenseUsbReportParser.VendorId &&
            SupportedProductIds.Contains(device.ProductID) &&
            device.GetMaxInputReportLength() == DualSenseUsbReportParser.UsbInputReportLength);

    private static string GetDisplayName(HidDevice device)
    {
        try
        {
            var productName = device.GetProductName();
            if (!string.IsNullOrWhiteSpace(productName))
            {
                return productName.Trim();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            // Product strings are optional; VID/PID still identify a supported device.
        }

        return device.ProductID == DualSenseUsbReportParser.DualSenseEdgeProductId
            ? "Sony DualSense Edge"
            : "Sony DualSense";
    }

    private static bool IsDeviceException(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or InvalidOperationException;

    private bool _lastPublishedStateWasNeutral = true;

    private void PublishNeutralState()
    {
        if (_lastPublishedStateWasNeutral)
        {
            return;
        }

        _lastPublishedStateWasNeutral = true;
        StateChanged?.Invoke(GamepadState.Neutral);
    }

    private void PublishState(GamepadState state)
    {
        _lastPublishedStateWasNeutral = IsNeutralInput(state);
        StateChanged?.Invoke(state);
    }

    private static bool IsNeutralInput(GamepadState state) =>
        state.LeftStick == StickVector.Zero &&
        state.RightStick == StickVector.Zero &&
        state.LeftTrigger <= 0f &&
        state.RightTrigger <= 0f &&
        state.Buttons == GamepadButtons.None &&
        state.DPad == DPadDirection.Neutral;
}
