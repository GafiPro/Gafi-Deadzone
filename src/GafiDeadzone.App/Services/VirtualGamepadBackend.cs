using GafiDeadzone.Core;

namespace GafiDeadzone.App.Services;

/// <summary>
/// Lifecycle and state boundary for the local virtual XInput controller.
/// Implementations must not hide the physical controller.
/// </summary>
public interface IVirtualGamepadBackend : IAsyncDisposable
{
    event Action<string>? StatusChanged;
    bool IsRunning { get; }
    void UpdateState(XInputGamepadState state);
    Task StartAsync(string? serverExecutablePath, CancellationToken cancellationToken = default);
    Task StopAsync();
}

public sealed class VirtualGamepadNotConfiguredException : InvalidOperationException
{
    public VirtualGamepadNotConfiguredException(string message) : base(message) { }
}
