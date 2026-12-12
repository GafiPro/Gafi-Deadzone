## 0.3.0-preview — 2026-12-12

- Added the dedicated Gafi Deadzone vector logo to the window and taskbar, and generated a matching Desktop shortcut icon at first launch.
- Added first-launch per-user installation to %LocalAppData%\\Programs\\GafiDeadzone.
- Added automatic Desktop shortcut creation and relaunch from the installed location.
- Added a global Deadzone ON/OFF control that updates the two live stick previews immediately.
- Preserved the raw input position when settings or the global preview switch change.
- Kept the build explicitly preview-only: virtual gamepad output and game-level validation are not yet available.

# Changelog

## 0.2.0-preview — quality audit

- Harden stick-processing entry points and configuration validation.
- Extend DualSense USB parsing with sequence and Edge auxiliary button data.
- Add explicit controller enumeration and selection for multiple connected devices.
- Improve HID waiting, disconnect, reconnect, cancellation, and neutral-state handling.
- Use immutable profile snapshots during background input processing.
- Add schema-versioned local profile persistence with legacy compatibility.
- Expand processing, parser, and profile-store regression tests.
- Update Windows CI and clarify preview-only product status.
- Document audit findings and remaining hardware/virtual-controller work.

## 0.1.0-preview — initial implementation

- Initial WPF desktop application.
- Initial DualSense USB HID reader and stick-processing core.
- Circular, square, and circle-to-square preview modes.
- Basic local profiles, diagnostics, and Windows x64 build workflow.
