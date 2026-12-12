using GafiDeadzone.Core;

namespace GafiDeadzone.App.Services;

/// <summary>
/// Output boundary for a future virtual-controller provider. A concrete provider
/// must be installed and validated before the physical controller can be hidden.
/// </summary>
public interface IVirtualGamepadBackend : IAsyncDisposable
{
    string DisplayName { get; }
    bool IsAvailable { get; }
    Task ConnectAsync(CancellationToken cancellationToken);
    Task SendAsync(GamepadState state, StickVector processedLeft, StickVector processedRight, CancellationToken cancellationToken);
    Task DisconnectAsync(CancellationToken cancellationToken);
}

public sealed class VirtualGamepadNotConfiguredException : InvalidOperationException
{
    public VirtualGamepadNotConfiguredException(string message) : base(message) { }
}
