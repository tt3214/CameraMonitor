# Camera Monitor

See which app is using your webcam right now, and which apps used your camera recently.
Part of Windows Utility Hub. One small `.exe`, no installer, no administrator rights.

## Features
- Shows Store apps and desktop programs that use or recently used your camera.
- Red IN USE badge, last started and stopped times, and duration.
- Refreshes every 2 seconds while open.
- Optional tray icon and notification when an app starts using the camera. Off by default.
- Open the folder of a desktop app, or jump to the Windows camera privacy settings.
- Read-only, portable, no administrator rights.

## How it works
- Windows records when each app last started and stopped using the camera under CapabilityAccessManager\ConsentStore in the registry. This tool reads those entries (for your account and, where present, for the whole PC) and never writes to them.
- A start time with no stop time means the app is using the camera now. If that start is from before the last time Windows booted, the list says the stop was not recorded instead.

## Privacy and security
- No network requests, no telemetry, nothing saved to disk.
- The registry is opened read-only. The camera is never opened by this tool.

## Limitations
- It only shows what Windows records. Software that bypasses the Windows privacy system, such as some drivers or malware with high rights, may not appear.
- Windows keeps only the most recent use of each app, not a full history.
- It does not block or stop any app.
- Folder names that contain a # character may show wrongly, because Windows uses # in place of backslashes.
- Notifications work only while the program is running. There is no auto-start.
- Not code-signed yet, so SmartScreen may warn the first time it runs on a PC.

## Build and test
```powershell
cd source; dotnet build -c Release            # bin\Release\net48\CameraMonitor.exe
cd ..\tests; dotnet run -c Release            # unit tests
dotnet run -c Release -- --live               # also reads this PC's usage record and prints counts only
```

## Screenshots
`WUH_SAMPLE=1` shows made-up apps and paths.

## Download and verify
- Download `CameraMonitor.exe` and `SHA256.txt` from the [latest release](https://github.com/tt3214/CameraMonitor/releases/latest).
- Check the file before running it: `(Get-FileHash .\CameraMonitor.exe -Algorithm SHA256).Hash` must equal the value in `SHA256.txt`.
- Or build it yourself from this source with the .NET SDK: `dotnet build source -c Release`, and run the tests with `dotnet run -c Release --project tests`.
- The exe is not code-signed yet, so Windows SmartScreen may warn on first run.

## Repository layout
- `source/`: the app. `tests/`: dependency-free test runner. `docs/`: testing notes. `assets/`: icon and screenshots.
- `shared/`: the window, theme and button code that every NeatExe tool compiles into its exe (an identical copy is in each tool's repository).

## More free Windows tools
Part of **[NeatExe](https://neatexe.com)**, a collection of free, portable Windows tools. See the [full list of tools](https://github.com/tt3214/windows-utility-hub), each open source with checksummed releases.

Tool page with download and checksum: https://neatexe.com/tools/camera-monitor

## Licence
[MIT](LICENSE).
