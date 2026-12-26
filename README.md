<p align="center"><img src="src/Monitor/Pulse.png" alt="" width="88"></p>

<h1 align="center">Pulse Monitor</h1>

<p align="center">A Windows network monitor for finding the apps behind sudden spikes in data usage.</p>

<p align="center">
  <a href="https://github.com/alies85/pulse-monitor/actions/workflows/windows.yml"><img alt="Windows build" src="https://github.com/alies85/pulse-monitor/actions/workflows/windows.yml/badge.svg"></a>
  <a href="LICENSE"><img alt="MIT license" src="https://img.shields.io/badge/license-MIT-6654da"></a>
</p>

## Install

**[Download Pulse Monitor for Windows x64](https://github.com/alies85/pulse-monitor/releases/latest/download/PulseSetup.exe)** · [Release notes and checksums](https://github.com/alies85/pulse-monitor/releases/latest)

On Windows 11 or Windows 10 (build 19041 or later), run **PulseSetup.exe**. The release installer includes the .NET desktop runtime and installs for your Windows account. If Pulse is running, select **Exit Pulse** from the tray before updating. GitHub builds are unsigned.

**Microsoft Store — planned.** Once the free listing is live, open **Pulse Monitor** in the Microsoft Store and select **Get** to install it in one step. Until then, use the GitHub download above.

## Track down a spike

1. Open **Overview** to compare upload and download speeds over the last two minutes.
2. Choose **Enable app tracking** and approve the Windows prompt to see per-process traffic. Without elevation, Pulse tracks device totals.
3. Open **Apps** and select a name to see available process details. **Manage** lets you pause outbound traffic or cap uploads for eligible executables.
4. Set thresholds in **Alerts**. Pulse checks a ten-second burst and a rolling minute, with a two-minute cooldown per app.
5. Compare daily totals in **History**. Close the window to keep monitoring in the tray. Choose **Exit Pulse** to end monitoring and release temporary rules.

## Build on Windows

Use an x64 Windows 10 (build 19041+) or Windows 11 PC, the .NET 10 SDK and PowerShell. Install the x64 .NET 10 Desktop Runtime on machines running the framework-dependent installer.

```powershell
git clone https://github.com/alies85/pulse-monitor.git
cd pulse-monitor
./build.ps1
```

Run `artifacts/setup/PulseSetup.exe` for a per-user installation with a Start menu shortcut and Windows notification registration. The local build is unsigned. It does not create an elevated sign-in task.

To reproduce the standalone GitHub download, run `./build.ps1 -ReleaseInstaller -SmokeTest`. The script verifies the embedded files without installing them and writes `SHA256SUMS.txt` beside the installer.

For development, open `PulseMonitor.slnx` and select the Monitor project. Run `dotnet run --project tests/Checks` for isolated usage and alert tests. Use `./build.ps1 -SmokeTest` in a normal interactive Windows session to exercise WinUI controls, tab navigation and the tray menu.

## How it works

| Component | Responsibility |
| --- | --- |
| [Engine](src/Monitor/Engine.cs) | Adapter counters, Windows ETW events, process attribution and rolling alerts |
| [MonitorWindow](src/Monitor/MonitorWindow.cs) | WinUI 3 dashboard, app details and history |
| [TrafficRules](src/Monitor/TrafficRules.cs) | Windows Firewall outbound rules and upload QoS policies |
| [App](src/Monitor/App.cs) | Single-instance startup and Windows notification relay |
| [Setup](src/Setup/Setup.cs) | Per-user installer and uninstaller |

Adapter counters may include local traffic. VPN relays can count traffic already attributed to another process. Detection covers a small set of relay names. Short-lived or protected processes may have no accessible executable path. Do not use these estimates for billing. Upload caps depend on Windows NetQos support.

## Privacy and support

History stays on this PC. See the [privacy notice](PRIVACY.md) for storage, retention and removal. When [reporting a bug](https://github.com/alies85/pulse-monitor/issues), include your Windows version and reproduction steps. Remove personal paths and usage data from screenshots.

Released under the [MIT license](LICENSE).
