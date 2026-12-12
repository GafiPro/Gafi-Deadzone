## 0.4.0-preview — 2026-12-12

- Added DualSense-to-XInput mapping for face, shoulder, stick-click, menu, guide, D-pad, trigger, and stick inputs.
- Added automated regression tests for button, D-pad, trigger, stick-range, deadzone-profile, and global bypass mapping.
- Integrated the MIT-licensed Viiper.Client 0.9.0 package.
- Added the VIIPER TCP virtual Xbox 360/XInput backend with a dedicated 125 Hz sender loop, neutral-state shutdown, bus/device cleanup, and local server lifecycle management.
- Added Controller-page controls to locate VIIPER, start/stop virtual output, and open the official installation guide.
- Connected active profiles and the global Deadzone ON/OFF switch to both the live preview and virtual output.
- Kept the physical DualSense visible; no HidHide, driver, certificate, or test-signing changes are performed by the app.
- Updated documentation with the exact Windows USBIP prerequisite and outstanding physical/game validation.

## 0.3.0-preview — 2026-12-12

- Added the dedicated Gafi Deadzone vector logo to the window and taskbar, and generated a matching Desktop shortcut icon at first launch.
- Added first-launch per-user installation to %LocalAppData%\Programs\GafiDeadzone.
- Added automatic Desktop shortcut creation and relaunch from the installed location.
- Added a global Deadzone ON/OFF control that updates the two live stick previews immediately.
- Preserved the raw input position when settings or the global preview switch change.
- Kept the build explicitly preview-only: virtual gamepad output and game-level validation were not yet available.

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
