# Architecture and technical notes

## Current data path

DualSense USB HID -> HidSharp reader -> 64-byte USB parser -> GamepadState -> profile/deadzone processing -> XInput mapper -> VIIPER TCP stream -> USBIP -> local Xbox 360/XInput virtual device

The physical DualSense remains visible to Windows throughout. Gafi Deadzone reads its USB HID input, transforms the two sticks, maps supported controls to an Xbox 360 layout, and streams the resulting state to VIIPER. It does not write to the physical controller or hide it.

## Project boundaries

- GafiDeadzone.Core contains normalized gamepad state, configuration/profile models, profile persistence, deadzone algorithms, and the pure DualSense-to-XInput mapper.
- GafiDeadzone.App contains the WPF interface, USB HID adapter, VIIPER process lifecycle, and virtual-output sender.
- GafiDeadzone.Core.Tests contains automated tests for algorithms, report parsing, profile persistence, and XInput mapping.

The output provider is isolated behind IVirtualGamepadBackend. The app uses the MIT-licensed Viiper.Client TCP library; the VIIPER server and Windows USBIP driver remain separately installed components.

## First-launch installation

The published Windows build is a self-contained single-file executable. At startup, the application detects that it is running as a bundled executable, copies itself to %LocalAppData%\Programs\GafiDeadzone, creates or refreshes a per-user Desktop shortcut, and relaunches from the stable installation path. The operation does not request elevation and does not install a driver or change system-wide controller settings. Development runs launched through the .NET host skip the copy step.

## Preview and output processing switch

The header ON/OFF switch is a global processing setting. ON applies each stick's profile settings before drawing the preview and mapping the values to XInput. OFF bypasses stick processing for both paths. Per-stick enable flags remain part of the profile. Changes to the active profile and sliders are pushed to the virtual device immediately; the UI's 30 Hz render throttle does not throttle game input.

## DualSense USB report

The parser accepts USB report ID 0x01 and exactly 64 bytes, including the report ID. The four stick axes occupy bytes 1–4, the analog triggers bytes 5–6, the sequence byte is byte 7, and button/hat fields begin at bytes 8–10. Y axes are inverted so positive Y means up.

HidSharp's GetMaxInputReportLength() includes the report ID byte. The application filters candidate USB HID collections by Sony VID 054C, supported DualSense product IDs, and a 64-byte input-report size.

When one matching device is found, the application may select it automatically. If multiple supported devices are found, the UI requires explicit selection rather than silently opening the first device. The device path is retained in memory only and is not included in logs or profile files.

Physical validation against every controller revision remains outstanding.

## Processing conventions

Input axes are normalized to [-1, +1]. Values outside this range are clamped. Non-finite values are converted to neutral input. The deadzone parameter is clamped to [0, 0.5].

### Circular deadzone

Let v = (x, y), and clamp its magnitude to the unit circle. Let r = |v| and deadzone d.

- If r <= d, output (0, 0).
- Otherwise compute r' = (r - d) / (1 - d) and scale the vector so its new magnitude is r'.

This preserves the input direction while remapping the circular magnitude range [d, 1] to [0, 1].

### Square deadzone

Apply the following independently to each axis component a:

- If |a| <= d, output 0.
- Otherwise output sign(a) * (|a| - d) / (1 - d).

The zero-input region is the square [-d, d] × [-d, d]. X and Y are intentionally independent.

### Circle-to-square shaping

First apply the circular deadzone, obtaining vector c, radius r = |c|, and m = max(|c.x|, |c.y|).

If r or m is effectively zero, output (0, 0). Otherwise multiply the vector by r / m, then clamp its components to [-1, +1].

This maps the circular response boundary to the square boundary along rays from the origin while preserving direction and the radial progression parameter. It is not the same operation as a per-axis square deadzone.

## DualSense to XInput mapping

- Cross -> A, Circle -> B, Square -> X, Triangle -> Y.
- L1/R1 -> left/right shoulder buttons; L3/R3 -> left/right stick clicks.
- Create -> Back, Options -> Start, and the PS button -> Guide.
- The eight D-pad directions are mapped to the matching XInput directional flags, including diagonals.
- Analog L2/R2 values are scaled to 0–255. A digital trigger flag forces the corresponding trigger to its maximum value.
- Both sticks are converted to signed 16-bit XInput axes; positive Y remains up.

The XInput layout has no equivalent for the DualSense touchpad, microphone mute, Fn controls, or Edge paddles, so those are not exposed by the virtual Xbox 360 device.

## VIIPER and USBIP lifecycle

The app first checks for a VIIPER API server on loopback 127.0.0.1:3242. If one is already running, it connects to it. Otherwise, when a valid viiper.exe path is available, the app starts the local server with both API and USBIP bound to loopback addresses and local auto-attach enabled.

The app reuses an existing VIIPER bus when available, creates one only when needed, adds one xbox360 device, opens its binary stream, and sends the latest XInput state at approximately 125 Hz. Stopping the output sends a neutral state, closes the stream, removes the virtual device, removes a bus only if the app created it, and stops only the server process started by this app.

A created VIIPER API device does not by itself prove that Windows attached the USBIP device. Windows needs the exact signed usbip-win2 0.9.8.1 x64 driver/userspace release. Auto-attach failures are handled by VIIPER; the user should confirm that the Xbox 360 controller appears in Windows' game-controller list before using it in a game.

The app does not download or install VIIPER, install USBIP drivers, change trusted certificates, enable Windows test-signing, or install HidHide. USBIP driver installation is a separate administrator-level system change; follow the current official VIIPER instructions and review any certificate prompts before accepting them. A reboot may be required.

Do not hide the physical DualSense with HidHide. Keeping it visible provides a safe fallback if the virtual device fails.

## Profile persistence

Profiles are stored under %AppData%\GafiDeadzone\profiles.json. The current document format has schema version 1. Loading remains compatible with the original unversioned JSON array. Single-profile imports accept the new versioned export envelope and the original plain-object format.

Files are size-limited, parsed with a bounded JSON depth, normalized before use, and written to a sibling temporary file before replacement. Profile names are cleaned and made unique case-insensitively.

## Performance and validation boundaries

The HID reader runs independently of the WPF UI. Dashboard visual updates are throttled to approximately 30 Hz; virtual input sending runs on its own approximately 125 Hz loop. This does not claim an end-to-end 125 Hz physical input or a particular latency.

Automated tests cover processing, report parsing, profile persistence, and pure XInput mapping. The Windows CI build verifies compilation and tests, but physical DualSense, USBIP attachment, XInput enumeration, rumble, and target-game behaviour still need end-to-end validation on Windows hardware.
