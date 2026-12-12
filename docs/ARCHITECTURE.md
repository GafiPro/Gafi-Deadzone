# Architecture and technical notes

## Current data path

DualSense (USB HID) -> HidSharp reader -> 64-byte USB report parser -> normalized GamepadState -> StickProcessor -> WPF preview.

The current build is a **read-and-preview milestone**. It does not publish a virtual device or modify the physical controller's visibility.

## DualSense USB report

The initial parser accepts report ID 0x01 and 64 bytes. The four stick axes are bytes 1-4, triggers are bytes 5-6, button/hat fields begin at bytes 8-10. Values are normalized to [-1, +1]. Y is inverted so positive Y means up.

Bluetooth uses a different report layout and is not accepted by the USB parser. Keep transport-specific parsing separate when Bluetooth support is added.

## Processing modes

Let the normalized stick input be (x, y), and let d be the deadzone parameter clamped to [0, 0.5].

### Circular deadzone

Let r = min(1, sqrt(x*x + y*y)).
- If r <= d, output (0, 0).
- Otherwise remap the radius to r' = (r - d) / (1 - d), preserving direction.

### Square deadzone

Apply the following independently to each component a:
- If |a| <= d, output 0.
- Otherwise output sign(a) * (|a| - d) / (1 - d).

The zero-input region is a square, not a circle. X and Y are intentionally independent.

### Circle-to-square shaping

First apply the circular deadzone. Then map the circular response boundary to a square boundary while preserving angle. If m = max(|x|, |y|) and r is the post-deadzone radius, multiply both axes by r / m (when m is non-zero), then clamp each output axis to [-1, 1].

This is a distinct operation from a square deadzone. The user interface exposes both modes so their effect can be compared rather than conflated.

## Virtual gamepad decision

The output boundary is represented separately from the input reader and the processing core. This prevents a driver choice from leaking into the HID and math code.

Current findings:
- libvirtualhid is actively developed and offers Windows virtual gamepad profiles, but the Windows driver-backed gamepad path requires a paid licence. Its current Windows installer targets AMD64; Windows 10 compatibility is described as best-effort. The upstream documentation recommends the Xbox 360 profile as a Windows 10 workaround for a known Xbox Series/GameInputSvc issue.
- ViGEmBus remains a no-cost legacy compatibility path, but its repository was archived in November 2023 and it does not receive further updates.
- Microsoft Virtual HID Framework is a driver-development framework, not a drop-in user-mode gamepad API. A custom driver would need a proper signed and tested release path.

No backend has been chosen for production yet. Do not hide the physical DualSense or claim game integration until a real output backend passes device-manager, joy.cpl, and Rocket League testing.

## HidHide safety

HidHide is not configured by this milestone. Its documented API/CLI can manage per-device hiding and application allow-lists, but hiding is only safe after the input reader and virtual output path are verified together. A recovery path must be implemented before automatic configuration is considered.

## Performance

The input reader runs independently of the WPF UI. Visual updates are throttled to approximately 30 Hz; this is only the dashboard refresh rate and does not change or delay the HID read loop. The processing functions are pure and allocation-free.
