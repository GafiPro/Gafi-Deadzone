# Architecture and technical notes

## Current data path

`DualSense USB HID -> HidSharp reader -> 64-byte USB report parser -> GamepadState -> optional StickProcessor -> WPF live preview`

The current application is an **input-reading and preview milestone**. It does not create a virtual gamepad, inject into games, or change physical-device visibility.

## Project boundaries

- `GafiDeadzone.Core` contains normalized gamepad state, configuration/profile models, profile persistence, and pure stick-processing algorithms.
- `GafiDeadzone.App` contains the WPF interface and the USB HID adapter.
- `GafiDeadzone.Core.Tests` contains automated tests for algorithms, report parsing, and profile persistence.

The UI and HID reader are separated from the pure processing functions. The current WPF window still contains some presentation and application orchestration code-behind; a complete MVVM extraction is a future refactoring task, not a completed feature.

## First-launch installation

The published Windows build is a self-contained single-file executable. At startup, the application detects that it is running as a bundled executable, copies itself to %LocalAppData%\Programs\GafiDeadzone, creates or refreshes a per-user Desktop shortcut, and relaunches from the stable installation path. The operation does not request elevation and does not install a driver or change system-wide controller settings. Development runs launched through the .NET host skip the copy step.

## Preview processing switch

The header ON/OFF switch is a global application setting for the local preview. ON applies each stick's profile settings before drawing the processed marker. OFF draws the raw marker in both positions, making the bypass immediately visible. Per-stick enable flags remain part of the profile. This switch does not modify the physical HID reports or route input to games.

## DualSense USB report

The parser accepts USB report ID `0x01` and exactly 64 bytes, including the report ID. The four stick axes occupy bytes 1–4, the analog triggers bytes 5–6, the sequence byte is byte 7, and button/hat fields begin at bytes 8–10. Y axes are inverted so positive Y means up.

The field layout is cross-checked against the Linux kernel `hid-playstation` driver. The USB and Bluetooth reports are different; this parser does not accept Bluetooth reports. Physical validation against a real controller remains outstanding.

HidSharp's `GetMaxInputReportLength()` includes the report ID byte. The application filters candidate USB HID collections by Sony VID `054C`, supported DualSense product IDs, and a 64-byte input-report size.

When one matching device is found, the application may select it automatically. If multiple supported devices are found, the UI requires explicit selection rather than silently opening the first device. The device path is retained in memory only and is not included in logs or profile files.

## Processing conventions

Input axes are normalized to `[-1, +1]`. Values outside this range are clamped. Non-finite values are converted to neutral input. The deadzone parameter is clamped to `[0, 0.5]`.

### Circular deadzone

Let `v = (x, y)`, and clamp its magnitude to the unit circle. Let `r = |v|` and deadzone `d`.

- If `r <= d`, output `(0, 0)`.
- Otherwise compute `r' = (r - d) / (1 - d)` and scale the vector so its new magnitude is `r'`.

This preserves the input direction while remapping the circular magnitude range `[d, 1]` to `[0, 1]`.

### Square deadzone

Apply the following independently to each axis component `a`:

- If `|a| <= d`, output `0`.
- Otherwise output `sign(a) * (|a| - d) / (1 - d)`.

The zero-input region is the square `[-d, d] × [-d, d]`. X and Y are intentionally independent.

### Circle-to-square shaping

First apply the circular deadzone, obtaining vector `c`, radius `r = |c|`, and `m = max(|c.x|, |c.y|)`.

If `r` or `m` is effectively zero, output `(0, 0)`. Otherwise multiply the vector by `r / m`, then clamp its components to `[-1, +1]`.

This maps the circular response boundary to the square boundary along rays from the origin while preserving direction and the radial progression parameter. It is not the same operation as a per-axis square deadzone.

## Profile persistence

Profiles are stored under `%AppData%\GafiDeadzone\profiles.json`. The current document format has schema version 1. Loading remains compatible with the original unversioned JSON array. Single-profile imports accept the new versioned export envelope and the original plain-object format.

Files are size-limited, parsed with a bounded JSON depth, normalized before use, and written to a sibling temporary file before replacement. Profile names are cleaned and made unique case-insensitively.

## Virtual gamepad decision

The output boundary is represented by `IVirtualGamepadBackend` so a provider can be integrated without coupling driver-specific details into the HID reader or math core.

No production backend is currently selected or implemented. A provider must be evaluated for Windows 10/11 compatibility, driver signing, licensing, installation, maintenance, error recovery, and game compatibility.

The legacy ViGEmBus project is archived. The libvirtualhid Windows gamepad driver path has licensing requirements. Neither is silently installed or enabled by this project.

Do not hide the physical DualSense with HidHide until a working virtual output path has passed device discovery, game-controller testing, recovery, and target-game testing.

## Performance boundaries

The HID reader runs independently of the WPF UI. Dashboard visual updates are throttled to approximately 30 Hz; this is only a rendering limit and does not set the HID polling rate. Stick-processing functions are pure and allocation-free.

No end-to-end latency number is claimed. USB, driver, scheduler, virtual-device, and game latency have not been measured on physical hardware.
