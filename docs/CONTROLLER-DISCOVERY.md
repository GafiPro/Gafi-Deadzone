# Controller discovery notes

HidSharp reports `GetMaxInputReportLength()` including the HID Report ID byte. The USB DualSense report is 64 bytes total, so the reader requires an exact 64-byte input report and the expected report ID `0x01`.

The service recognizes Sony VID `054C` with product IDs `0CE6` (DualSense) and `0DF2` (DualSense Edge). The Windows reader intentionally does not accept Bluetooth reports, which use a different report ID, size, and header layout.

When one matching HID collection is found, the service can select it automatically. When multiple matching collections are present, it requires an explicit selection rather than silently opening the first device. The device path is retained only in memory and is not written to logs or profile files.

A fixed read timeout bounds cancellation and device-disconnect detection. Discovery/status notifications are emitted only when the status changes, avoiding repeated UI-log entries during the waiting state.
