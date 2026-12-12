# Gafi Deadzone

A lightweight Windows desktop application for reading a Sony DualSense controller over USB, processing analog-stick input, and previewing circular and square deadzone behaviour.

> **Status: 0.3.0-preview — input preview only.** The application does not currently publish a virtual gamepad to games. Do not use device hiding tools such as HidHide with this build.

## Current features

- DualSense and DualSense Edge USB HID discovery (Sony VID `054C`, product IDs `0CE6` and `0DF2`).
- Explicit controller selection when more than one supported device is detected.
- USB input report parsing for report ID `0x01` (64 bytes including the report ID).
- Circular deadzone, per-axis square deadzone, and circle-to-square stick shaping.
- Independent left/right stick settings.
- Live original-versus-processed stick preview with a global processing ON/OFF switch.
- First-launch setup that installs the self-contained app under %LocalAppData%\Programs\GafiDeadzone and creates a Desktop shortcut.
- Local profiles with versioned JSON storage, legacy import support, and import/export.
- Local diagnostics and no controller-data telemetry.

## Development status

| Component | Status |
| --- | --- |
| Stick processing core | Implemented; automated tests |
| USB HID reader | Implemented; physical hardware validation still required |
| Controller selection | Implemented |
| WPF preview UI and global preview ON/OFF | Implemented |
| First-launch per-user install and Desktop shortcut | Implemented |
| Versioned local profiles | Implemented; automated tests |
| Bluetooth input | Not implemented |
| Virtual gamepad output | Not implemented |
| HidHide integration | Not implemented |
| Rocket League integration | Not validated |
| Latency benchmarking on physical hardware | Not completed |

The GitHub Actions workflow builds and publishes a self-contained Windows x64 preview package. A successful build verifies compilation and automated tests; it does not prove that the DualSense parser works on every hardware revision or that game-level output is functional.

## Requirements

- Windows 10 22H2 x64 or Windows 11 x64.
- Sony DualSense or DualSense Edge connected by USB.
- For development: .NET 10 SDK.

The published package is self-contained and does not require the user to install the .NET Desktop Runtime separately.

## Build and test

```powershell
dotnet restore GafiDeadzone.sln
dotnet build GafiDeadzone.sln --configuration Release
dotnet test GafiDeadzone.sln --configuration Release
```

## Run from source

```powershell
dotnet run --project src/GafiDeadzone.App/GafiDeadzone.App.csproj
```

## Use

1. Connect the DualSense using USB.
2. Open Gafi Deadzone and select **Controller**.
3. Refresh the device list if the controller was connected after the application opened.
4. Select the intended controller if more than one supported device is present.
5. Start input reading from the Dashboard.
6. Use the **Deadzone ON/OFF** button in the header to switch the local processed preview on or off.
7. Open **Deadzone** to configure both sticks and inspect the live square boundary.
8. Save a profile to keep the settings locally.

On the first launch of the published single-file build, Gafi Deadzone copies itself to %LocalAppData%\Programs\GafiDeadzone and creates Gafi Deadzone.lnk on the Desktop. Later launches use that shortcut. This setup is per-user and does not require administrator rights.

The global ON/OFF button changes the processing used by the live preview. The current Start action still reads and previews controller state only; it does not replace the physical controller with a virtual one, so games continue to receive their normal physical-controller input.

## Deadzone modes

- **Circular:** removes a radial region around the origin and remaps the remaining magnitude to the full output range.
- **Square:** applies an independent threshold and remapping to X and Y. Its zero-input region is square.
- **Circle-to-square:** applies a circular deadzone first, then maps the circular response boundary onto a square boundary along each ray from the origin.

These modes are intentionally distinct. See [the architecture notes](docs/ARCHITECTURE.md) for formulas and conventions.

## Virtual gamepad and device hiding

Virtual output is intentionally not enabled in this preview milestone. The project keeps the output backend behind an interface so a supported provider can be evaluated independently.

No virtual-controller driver is silently installed. No physical device is hidden. Do not enable HidHide manually for this build: without a tested virtual output path, hiding the physical controller can make games lose access to the controller.

Before a virtual backend can be considered production-ready, it must be evaluated for Windows 10/11 compatibility, driver signing, licensing, installation requirements, recovery behaviour, and game compatibility. A virtual output backend and any HidHide integration require separate end-to-end testing.

## Files and privacy

Profiles are stored locally under `%AppData%\GafiDeadzone\profiles.json`. Exported profiles are ordinary JSON files. Controller reports are processed locally and are not uploaded to a Gafi service.

## Documentation

- [Architecture and deadzone mathematics](docs/ARCHITECTURE.md)
- [DualSense USB discovery and HID constraints](docs/CONTROLLER-DISCOVERY.md)
- [Audit and validation status](docs/AUDIT-2026-12.md)

## Development

Changes should include regression tests where practical. The Windows GitHub Actions workflow restores, builds, runs automated tests, publishes a self-contained `win-x64` package, and uploads it as an artifact.

## License

MIT for this repository's original code. Third-party dependencies and future driver packages retain their own licences.
