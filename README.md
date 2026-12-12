# Gafi Deadzone

A lightweight Windows application for reading a Sony DualSense controller, processing stick input, and previewing configurable circular and square deadzone behaviour.

> **Development status:** the first development milestone focuses on the mathematical processing core, USB HID input, live diagnostics, and a safe preview UI. Virtual gamepad output and automatic device hiding are deliberately not enabled yet; those require a separately selected and validated virtual-device backend.

## Current milestone

- DualSense USB HID discovery (VID 054C, PID 0CE6).
- USB input report parsing (report ID 0x01).
- Circular deadzone, per-axis square deadzone, and circle-to-square shaping.
- Separate left/right stick settings.
- Live stick visualisation and a preview-only processing mode.
- Local JSON profile storage.
- No driver installation, device hiding, or changes to Windows security settings.

## Requirements

- Windows 10 22H2 x64 or Windows 11 x64.
- .NET 10 Desktop Runtime (or use the self-contained build).
- Sony DualSense connected by USB for the initial input milestone.

## Build

```powershell
dotnet restore GafiDeadzone.sln
dotnet build GafiDeadzone.sln -c Release
dotnet test GafiDeadzone.sln -c Release
```

## Run

```powershell
dotnet run --project src/GafiDeadzone.App/GafiDeadzone.App.csproj
```

## Safety and virtual output

The application currently processes and displays input locally; it does not transmit a virtual controller to games. Do not hide the physical controller with HidHide until a working virtual output backend has been installed and verified.

The virtual-device backend is being evaluated separately. Current research includes the actively developed libvirtualhid Windows package and the legacy ViGEmBus compatibility path. The former requires a paid Windows gamepad-driver licence; the latter is archived and receives no further updates. The project will not silently install either one.

## Privacy

Controller reports and profiles remain local. The application does not send controller data to a server and does not include telemetry.

## License

MIT. Third-party components retain their respective licences.
