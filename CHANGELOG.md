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
