# Gafi Deadzone

A Windows desktop app that reads a Sony DualSense / DualSense Edge over USB, applies per-stick deadzone processing, and can stream the result to a local Xbox 360/XInput virtual controller.

> **Status: 0.4.0-preview — USB input and VIIPER XInput output implemented.** The virtual path requires the separately installed VIIPER server and the exact Windows USBIP driver release. Physical-controller and game-level validation are still outstanding.

## Features

- DualSense and DualSense Edge USB HID discovery (Sony VID 054C, product IDs 0CE6 and 0DF2).
- Explicit controller selection when multiple supported commands are connected.
- 64-byte USB input report parsing (report ID 0x01).
- Circular deadzone, per-axis square deadzone, and circle-to-square stick shaping.
- Independent left/right stick settings and local JSON profiles.
- Live original-versus-processed stick preview.
- Global Deadzone ON/OFF switch applied to both preview and virtual XInput output.
- Optional local Xbox 360/XInput virtual controller through the VIIPER TCP API.
- Automatic VIIPER server startup when a local viiper.exe path is configured and no local server is already running.
- First-launch per-user install under %LocalAppData%\Programs\GafiDeadzone and Desktop shortcut creation.
- Local diagnostics; controller data is not uploaded to a Gafi service.

## Requirements

- Windows 10 22H2 x64 or Windows 11 x64.
- Sony DualSense or DualSense Edge connected by USB.
- .NET 10 SDK only when building from source; the published app is self-contained.
- For virtual output: VIIPER TCP server and the signed usbip-win2 0.9.8.1 x64 release.

The USBIP driver is a separate Windows system component. Installing it requires administrator approval and may require a reboot. The upstream installation may add a USBIP test-signing certificate to Windows' trusted root store. Review the current official instructions and certificate prompts before proceeding; ask the PC owner or a trusted adult to supervise this system-level installation. Gafi Deadzone does not install drivers or certificates, enable test-signing, or hide the physical controller.

Official setup instructions: https://dualsenseclient.github.io/VIIPER/getting-started/installation/

## First launch

The published self-contained build copies itself to %LocalAppData%\Programs\GafiDeadzone and creates Gafi Deadzone.lnk on the Desktop. This is a per-user install and does not require administrator rights. It does not install VIIPER or USBIP.

## Use

1. Connect the DualSense to the PC using USB.
2. Open Controller, refresh the device list, and select the intended controller if more than one is present.
3. For preview only, use Iniciar leitura on the Dashboard.
4. To send input to games, install VIIPER and its USBIP prerequisite using the official guide above.
5. On the Controller page, press Localizar VIIPER if the app does not find %LocalAppData%\VIIPER\viiper.exe automatically.
6. Press Ativar comando virtual. The app connects to or starts the local VIIPER server, creates an Xbox 360 virtual device, and begins sending input. Confirm that the virtual controller appears in Windows' game-controller list.
7. Configure the left and right sticks under Deadzone, then save a profile. Changes are applied live to the preview and virtual output.
8. The header Deadzone ON/OFF switch controls whether the active profile is applied to the sticks. OFF sends the original stick values.
9. Use Desativar saída to remove the virtual device. The physical DualSense remains visible at all times.

The app binds its VIIPER server connections to 127.0.0.1 on ports 3241 (USBIP) and 3242 (API). It does not expose the control API to the local network.

## XInput mapping

- Cross -> A; Circle -> B; Square -> X; Triangle -> Y.
- L1/R1 -> shoulder buttons; L3/R3 -> stick clicks.
- Create -> Back; Options -> Start; PS -> Guide.
- D-pad directions, including diagonals, are mapped.
- L2/R2 analog trigger levels map to 0–255; digital trigger flags force full press.
- Both sticks map to signed 16-bit XInput axes.

The Xbox 360/XInput layout does not expose the DualSense touchpad, microphone mute, Fn controls, or Edge paddles.

## Deadzone modes

- **Circular:** removes a radial region around the origin and remaps the remaining magnitude to the full output range.
- **Square:** applies an independent threshold and remapping to X and Y. Its zero-input region is square.
- **Circle-to-square:** applies a circular deadzone first, then maps the circular response boundary onto a square boundary along each ray.

These modes are intentionally distinct. See docs/ARCHITECTURE.md for formulas and conventions.

## Driver and device safety

Gafi Deadzone never hides the physical DualSense and does not integrate HidHide. Do not use HidHide manually with this project: the physical controller must remain visible as a fallback if the virtual output stops working.

The virtual device is created by the VIIPER server over USBIP. A successful API connection does not by itself guarantee that the Windows USBIP client attached it; confirm that Windows lists the Xbox 360 controller. If it does not appear, review the official USBIP installation and troubleshooting instructions rather than changing Windows security settings.

## Development and validation

The Windows GitHub Actions workflow builds and publishes a self-contained win-x64 package and runs automated tests. Automated tests cover the pure stick processing, USB report parser, profile store, and DualSense-to-XInput mapping. They do not prove physical USBIP attachment, real controller enumeration, latency, or compatibility with a specific game such as Rocket League. Those still require testing on the target Windows PC.

## Files and privacy

Profiles are stored locally under %AppData%\GafiDeadzone\profiles.json. The optional VIIPER executable path is stored in %AppData%\GafiDeadzone\viiper-path.txt. Controller reports are processed locally and are not uploaded to a Gafi service.

## Third-party components

- Viiper.Client 0.9.0 — MIT-licensed .NET client library.
- VIIPER server and usbip-win2 retain their own licences and installation requirements.

## License

MIT for this repository's original code. Third-party dependencies and driver packages retain their own licences.
