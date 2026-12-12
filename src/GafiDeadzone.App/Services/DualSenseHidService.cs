using System.IO;
using GafiDeadzone.Core;
using HidSharp;

namespace GafiDeadzone.App.Services;

/// <summary>
/// Reads standard DualSense USB HID reports. This service does not hide the device,
/// install drivers, or write output reports to the controller.
/// </summary>
public sealed class DualSenseHidService
{
    private static readonly int[] SupportedProductIds = [0x0CE6, 0x0DF2];

    public event Action<GamepadState>? StateChanged;
    public event Action<string>? StatusChanged;

    public Task RunAsync(CancellationToken cancellationToken) =>
        Task.Run(() => ReadLoop(cancellationToken), cancellationToken);

    private void ReadLoop(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var device = DeviceList.Local
                    .GetHidDevices()
                    .FirstOrDefault(candidate =>
                        candidate.VendorID == DualSenseUsbReportParser.VendorId &&
                        SupportedProductIds.Contains(candidate.ProductID) &&
                        candidate.GetMaxInputReportLength() >= DualSenseUsbReportParser.UsbInputReportLength);

                if (device is null)
                {
                    StatusChanged?.Invoke("À espera de um DualSense por USB");
                    cancellationToken.WaitHandle.WaitOne(900);
                    continue;
                }

                StatusChanged?.Invoke("DualSense detetado — a ler USB HID");

                using var stream = device.Open();
                stream.ReadTimeout = 350;
                var buffer = new byte[Math.Max(
                    DualSenseUsbReportParser.UsbInputReportLength,
                    device.GetMaxInputReportLength())];

                while (!cancellationToken.IsCancellationRequested)
                {
                    int bytesRead;
                    try
                    {
                        bytesRead = stream.Read(buffer, 0, buffer.Length);
                    }
                    catch (TimeoutException)
                    {
                        continue;
                    }

                    if (bytesRead <= 0) break;

                    if (DualSenseUsbReportParser.TryParse(buffer.AsSpan(0, bytesRead), out var state))
                    {
                        StateChanged?.Invoke(state);
                    }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                StatusChanged?.Invoke($"Falha HID: {ex.Message}");
            }
            catch (Exception ex)
            {
                StatusChanged?.Invoke($"Erro ao ler comando: {ex.GetType().Name}: {ex.Message}");
            }

            if (!cancellationToken.IsCancellationRequested)
            {
                StatusChanged?.Invoke("Comando desligado — a tentar reconectar");
                cancellationToken.WaitHandle.WaitOne(700);
            }
        }

        StateChanged?.Invoke(GamepadState.Neutral);
        StatusChanged?.Invoke("Leitura parada");
    }
}
