# Camera Monitor: testing record

Only results that were actually observed are recorded here.

## Environment
| | |
|---|---|
| OS | Windows 11 Home 26H2 (build 26300) |
| Date | 2026-12-28 |
| Rights | Standard (not elevated) process |

## Automated tests
`cd tests; dotnet run -c Release -- --live`: 10 passed, 0 failed (9 unit, 1 live).
- Unit: '#' path decoding, local-path check, FILETIME conversion, in-use and unclosed logic, sorting, new-use detection, package names, duration and summary text, sample data.
- Live: the real registry record was read (counts only): no webcam entries on this PC, which matches a direct registry count.

## Manual checks
- [x] The release exe stayed responsive and idle after start reading the real record (2026-12-28).
- [x] Sample data renders in light and dark mode.
- [x] Release exe: 82432 bytes, Microsoft Defender found no threats.

## Not tested
- [ ] A real app using the camera while the tool runs (the IN USE badge with live data).
- [ ] Ticking Notify, minimising to the tray, the balloons, the tray menu and restoring (not run on this build; the same code was exercised for hide-on-minimise in an earlier combined build).
- [ ] Store (packaged) app entries and machine-wide (HKLM) entries from a real PC.
- [ ] Open file location and the privacy settings button.
- [ ] Windows 10, 32-bit Windows, display scaling of 150 % and above, screen readers, keyboard-only use.
- [ ] SmartScreen behaviour of a downloaded copy, and VirusTotal.
