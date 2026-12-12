using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using Viiper.Client;
using Viiper.Client.Devices.Xbox360;
using Viiper.Client.Types;
using GafiDeadzone.Core;

namespace GafiDeadzone.App.Services;

public interface IVirtualGamepadBackend : IAsyncDisposable
{
    event Action<string>? StatusChanged;
    bool IsRunning { get; }
    void UpdateState(XInputGamepadState state);
    Task StartAsync(string? serverExecutablePath, CancellationToken cancellationToken = default);
    Task StopAsync();
}

/// <summary>
/// Creates one local Xbox 360/XInput device through the VIIPER TCP client.
/// The physical DualSense is never hidden or modified.
/// </summary>
public sealed class ViiperVirtualGamepadBackend : IVirtualGamepadBackend, IAsyncDisposable
{
    private const string ServerHost = "127.0.0.1";
    private const int ApiPort = 3242;
    private static readonly TimeSpan SendInterval = TimeSpan.FromMilliseconds(8);

    private readonly SemaphoreSlim _lifecycleLock = new(1, 1);
    private readonly object _stateLock = new();
    private XInputGamepadState _latestState = XInputGamepadState.Neutral;

    private ViiperClient? _client;
    private ViiperDevice? _device;
    private Process? _serverProcess;
    private CancellationTokenSource? _senderCancellation;
    private Task? _senderTask;
    private uint? _busId;
    private string? _deviceId;
    private bool _ownsBus;
    private bool _isRunning;

    public event Action<string>? StatusChanged;

    public bool IsRunning => Volatile.Read(ref _isRunning);

    public void UpdateState(XInputGamepadState state)
    {
        lock (_stateLock)
        {
            _latestState = state;
        }
    }

    public async Task StartAsync(string? serverExecutablePath, CancellationToken cancellationToken = default)
    {
        await _lifecycleLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (IsRunning)
            {
                return;
            }

            await CleanupCoreAsync().ConfigureAwait(false);

            var client = new ViiperClient(ServerHost, ApiPort);
            _client = client;

            if (!await IsServerAvailableAsync(client, cancellationToken).ConfigureAwait(false))
            {
                if (string.IsNullOrWhiteSpace(serverExecutablePath) || !File.Exists(serverExecutablePath))
                {
                    throw new FileNotFoundException(
                        "O VIIPER não está em execução e não foi localizado viiper.exe. Instala o VIIPER e o usbip-win2 0.9.8.1 x64, ou escolhe o executável através do botão «Localizar VIIPER».");
                }

                StartServerProcess(serverExecutablePath);
                if (!await WaitForServerAsync(client, cancellationToken).ConfigureAwait(false))
                {
                    throw new InvalidOperationException(
                        "O VIIPER não respondeu na API local (127.0.0.1:3242). Confirma se o servidor conseguiu iniciar e se o usbip-win2 0.9.8.1 x64 está instalado.");
                }
            }

            var buses = await client.BusListAsync(cancellationToken).ConfigureAwait(false);
            if (buses.Buses.Length == 0)
            {
                var createdBus = await client.BusCreateAsync(null, cancellationToken).ConfigureAwait(false);
                _busId = createdBus.BusID;
                _ownsBus = true;
            }
            else
            {
                _busId = buses.Buses.Min();
            }

            var createdDevice = await client.BusDeviceAddAsync(
                _busId.Value,
                new DeviceCreateRequest { Type = "xbox360" },
                cancellationToken).ConfigureAwait(false);
            _deviceId = createdDevice.DevID;

            _device = await client.ConnectDeviceAsync(
                createdDevice.BusID,
                createdDevice.DevID,
                cancellationToken).ConfigureAwait(false);

            XInputGamepadState initialState;
            lock (_stateLock)
            {
                initialState = _latestState;
            }

            await _device.SendAsync(ToViiperInput(initialState), cancellationToken).ConfigureAwait(false);

            _senderCancellation = new CancellationTokenSource();
            var senderToken = _senderCancellation.Token;
            var outputDevice = _device;
            _senderTask = Task.Run(() => SendLoopAsync(outputDevice, senderToken), CancellationToken.None);

            Volatile.Write(ref _isRunning, true);
            PublishStatus("Comando virtual Xbox 360 criado através do VIIPER. Confirma que aparece no Windows em Controladores de Jogos.");
        }
        catch
        {
            await CleanupCoreAsync().ConfigureAwait(false);
            throw;
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    public async Task StopAsync()
    {
        await _lifecycleLock.WaitAsync().ConfigureAwait(false);
        try
        {
            await CleanupCoreAsync().ConfigureAwait(false);
            PublishStatus("Saída virtual parada. O DualSense físico continua visível para o Windows.");
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    private async Task SendLoopAsync(ViiperDevice device, CancellationToken cancellationToken)
    {
        try
        {
            using var timer = new PeriodicTimer(SendInterval);
            while (true)
            {
                XInputGamepadState state;
                lock (_stateLock)
                {
                    state = _latestState;
                }

                await device.SendAsync(ToViiperInput(state), cancellationToken).ConfigureAwait(false);
                if (!await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
                {
                    break;
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Expected during a normal stop.
        }
        catch (Exception ex)
        {
            Volatile.Write(ref _isRunning, false);
            PublishStatus($"A ligação ao comando virtual falhou: {ex.Message}. Para recuperar, pára e inicia novamente a saída virtual.");
        }
    }

    private static Xbox360Input ToViiperInput(XInputGamepadState state) => new()
    {
        Buttons = state.Buttons,
        Lt = state.LeftTrigger,
        Rt = state.RightTrigger,
        Lx = state.LeftX,
        Ly = state.LeftY,
        Rx = state.RightX,
        Ry = state.RightY
    };

    private static async Task<bool> IsServerAvailableAsync(
        ViiperClient client,
        CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(1));

        try
        {
            await client.PingAsync(timeout.Token).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception ex) when (ex is SocketException or IOException or InvalidOperationException or ObjectDisposedException)
        {
            return false;
        }
    }

    private void StartServerProcess(string executablePath)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = Path.GetFullPath(executablePath),
            WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(executablePath)) ?? AppContext.BaseDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        startInfo.ArgumentList.Add("server");
        startInfo.ArgumentList.Add("--usb.addr=127.0.0.1:3241");
        startInfo.ArgumentList.Add("--api.addr=127.0.0.1:3242");
        startInfo.ArgumentList.Add("--api.auto-attach-local-client=true");
        startInfo.ArgumentList.Add("--api.require-localhost-auth=false");

        var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        process.OutputDataReceived += (_, args) =>
        {
            if (!string.IsNullOrWhiteSpace(args.Data))
            {
                PublishStatus($"VIIPER: {args.Data}");
            }
        };
        process.ErrorDataReceived += (_, args) =>
        {
            if (!string.IsNullOrWhiteSpace(args.Data))
            {
                PublishStatus($"VIIPER: {args.Data}");
            }
        };

        if (!process.Start())
        {
            process.Dispose();
            throw new InvalidOperationException("Não foi possível iniciar viiper.exe.");
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        _serverProcess = process;
    }

    private async Task<bool> WaitForServerAsync(
        ViiperClient client,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 40; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (_serverProcess is { HasExited: true })
            {
                return false;
            }

            if (await IsServerAvailableAsync(client, cancellationToken).ConfigureAwait(false))
            {
                return true;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
        }

        return false;
    }

    private async Task CleanupCoreAsync()
    {
        Volatile.Write(ref _isRunning, false);

        if (_senderCancellation is not null)
        {
            _senderCancellation.Cancel();
        }

        if (_senderTask is not null)
        {
            try
            {
                await _senderTask.ConfigureAwait(false);
            }
            catch
            {
                // Cleanup must continue even if the sender already failed.
            }
        }

        _senderTask = null;
        _senderCancellation?.Dispose();
        _senderCancellation = null;

        var device = _device;
        _device = null;

        if (device is not null)
        {
            try
            {
                await device.SendAsync(ToViiperInput(XInputGamepadState.Neutral)).ConfigureAwait(false);
            }
            catch
            {
                // The device stream may already be disconnected.
            }

            try
            {
                await device.DisposeAsync().ConfigureAwait(false);
            }
            catch
            {
                // Continue removing the server-side device.
            }
        }

        var client = _client;
        var busId = _busId;
        var deviceId = _deviceId;

        _deviceId = null;
        _busId = null;

        if (client is not null && busId.HasValue && !string.IsNullOrWhiteSpace(deviceId))
        {
            try
            {
                await client.BusDeviceRemoveAsync(busId.Value, deviceId).ConfigureAwait(false);
            }
            catch
            {
                // VIIPER also reaps a disconnected stream after its handler timeout.
            }
        }

        if (client is not null && busId.HasValue && _ownsBus)
        {
            try
            {
                await client.BusRemoveAsync(busId.Value).ConfigureAwait(false);
            }
            catch
            {
                // The bus may already have been removed by VIIPER.
            }
        }

        _ownsBus = false;
        _client = null;
        client?.Dispose();

        var process = _serverProcess;
        _serverProcess = null;
        if (process is not null)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                    await process.WaitForExitAsync().ConfigureAwait(false);
                }
            }
            catch
            {
                // A server process that exited on its own needs no further work.
            }
            finally
            {
                process.Dispose();
            }
        }
    }

    private void PublishStatus(string message) => StatusChanged?.Invoke(message);

    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
        _lifecycleLock.Dispose();
    }
}
