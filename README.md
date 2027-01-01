<p align="center">
  <img src="src/Monitor/Pulse.png" width="80" alt="">
</p>

<h1 align="center">Pulse Monitor</h1>

<p align="center">
  A free Windows network monitor that helps you find which apps are using your bandwidth.
</p>

<p align="center">
  <a href="https://github.com/alies85/pulse-monitor/releases/latest/download/PulseSetup.exe"><strong>Download for Windows x64</strong></a>
  &nbsp; · &nbsp;
  <a href="https://apps.microsoft.com/detail/9N1KL4DSCNX4"><strong>Microsoft Store</strong></a>
  &nbsp; · &nbsp;
  <a href="https://github.com/alies85/pulse-monitor/releases/latest">Release notes &amp; checksums</a>
</p>

<p align="center">
  <a href="https://github.com/alies85/pulse-monitor/actions/workflows/windows.yml"><img alt="Windows build" src="https://github.com/alies85/pulse-monitor/actions/workflows/windows.yml/badge.svg"></a>
  <a href="https://github.com/alies85/pulse-monitor/releases/latest"><img alt="Latest release" src="https://img.shields.io/github/v/release/alies85/pulse-monitor?color=3656ca"></a>
  <a href="LICENSE"><img alt="MIT license" src="https://img.shields.io/badge/license-MIT-007c72"></a>
</p>

![Pulse Monitor overview with sample download and upload speeds, a two-minute chart and the five busiest apps](docs/overview.png)

## Install

Pulse runs on **Windows 11** and **Windows 10 build 19041 or later** on x64 PCs.

- **[Microsoft Store](https://apps.microsoft.com/detail/9N1KL4DSCNX4)** — Open the listing and select **Get** for a free installation.
- **[GitHub Releases](https://github.com/alies85/pulse-monitor/releases/latest)** — Download and run **PulseSetup.exe**. It installs for your Windows account and includes the .NET desktop runtime. GitHub builds are unsigned. To verify your download, compare `Get-FileHash .\PulseSetup.exe` with `SHA256SUMS.txt` from the same release.

Updating from GitHub? Right-click the tray icon and choose **Exit Pulse** before running the new installer. Closing the window keeps Pulse running.

## Why Pulse Monitor?

When you use a hotspot or a capped plan, a spike on a chart leaves two questions. Which app caused it, and how much data is left? Pulse connects live usage to app names and lets you pause outbound traffic from the same window. It's free, MIT-licensed and keeps your history on your PC. No account, subscription or extra network driver is required.

### What is new in 3.10.3

These features are in the 3.10.3 build. Check the version in your download channel before following the instructions below.

A native Windows alert shows the app name, data used and time window first. The next line shows average speed and learned context when available. Your speed threshold works immediately, even with learning off.

> **Browser · 32 MB in 10s**
>
> 3.20 MB/s · Speed alert · ↓ 30 MB · ↑ 2 MB

## Find out where your data went

| What you want to know | Where to look |
| --- | --- |
| Is my connection busy right now? | **Overview** charts the last two minutes of downloads and uploads alongside today's total. |
| Which app caused that spike? | **Apps** shows live traffic and daily usage. Select an app to inspect available process details and executable paths. |
| Can I stop a transfer? | In **Apps → Manage**, pause outbound traffic or set an upload limit for a supported executable. Use **Resume** to remove the rule. |
| Can Windows warn me next time? | **Alerts** checks a ten-second burst and a rolling one-minute total. Speed alerts have their own two-minute cooldown per app. |
| Is this app behaving unusually? | **Alerts** learns from ten-second intervals of at least 1 MB. After 16 qualifying samples, local Half-Space Trees look for two consecutive unusual transfers. Speed and volume alerts work independently. |
| How do I find a past spike? | Search **Recent alerts** by app, PID or message and filter by date and alert type. Combine words or exclude a term with a minus sign, such as `firefox -budget`. Apps and History also offer size, VPN and sorting controls. |
| How much data do I have left? | **Budgets** tracks daily and calendar-month allowances in decimal GB. When a budget is active, the Today card shows the remaining amount. The forecast uses up to five minutes of recent traffic after 30 seconds of monitoring. |
| Which apps used the VPN? | **Apps → Filters → VPN traffic only** shows traffic attributed to local tunnel addresses while app tracking was on. History also shows this subset. Local proxy traffic and short-lived processes may be missing. |
| Was yesterday different? | **History** keeps up to 90 recorded days. Expand a date to compare apps side by side. |

**Administrator access is optional.** Device totals and alerts work immediately. In 3.10.2, choose **Enable app tracking** and approve the Windows prompt to start a separate helper for per-app monitoring and traffic controls. The window and notifications stay at standard privileges. **Stop app tracking** closes the helper and releases its temporary rules while device monitoring continues. Upload limits require Windows NetQos. Some VPN adapters bypass Windows upload limits. The cap worked on a local connection with Arman VPN active and did not apply to traffic sent through that tunnel. Exiting normally releases temporary rules.

## Privacy and accuracy

Pulse keeps usage history on your PC. No account or subscription is required. The [privacy notice](PRIVACY.md) explains what is stored and how to remove it.

Adapter totals can include local network traffic. A VPN may report bytes already counted for another app, so avoid adding relay traffic to app totals. Pulse recognizes only some relays. Short-lived or protected processes may have no accessible path. Treat the numbers as estimates, especially when comparing them with an ISP bill.

## Build and test

Use PowerShell on Windows x64 with the .NET 10 SDK installed.

```powershell
git clone https://github.com/alies85/pulse-monitor.git
cd pulse-monitor
./build.ps1
```

The default build produces `artifacts/setup/PulseSetup.exe` and requires the x64 .NET 10 Desktop Runtime on the target PC. It creates a Start menu shortcut and registers Windows notifications. The installer does not create an elevated sign-in task.

| Command | Purpose |
| --- | --- |
| `dotnet run --project tests/Checks` | Run isolated tests for usage totals, alerts and retention. |
| `./build.ps1 -SmokeTest` | Exercise WinUI controls, tab navigation and the tray menu in an interactive Windows session. |
| `./build.ps1 -ReleaseInstaller -SmokeTest` | Build the standalone installer, verify the embedded files and write `SHA256SUMS.txt`. |

<details>
<summary><strong>Explore the source</strong></summary>

Open [PulseMonitor.slnx](PulseMonitor.slnx) and select the Monitor project.

| Component | Responsibility |
| --- | --- |
| [Engine](src/Monitor/Engine.cs) | Adapter counters, Windows ETW events, process attribution and rolling alerts |
| [MonitorWindow](src/Monitor/MonitorWindow.cs) | WinUI 3 dashboard, app details and history |
| [TrackingWorker](src/Monitor/TrackingWorker.cs) | Elevated ETW trace and verified requests to manage temporary Windows Firewall and QoS policies |
| [App](src/Monitor/App.cs) | Single-instance startup and native Windows notifications |
| [Setup](src/Setup/Setup.cs) | Per-user installer and uninstaller |

</details>

## Support

Visit the [support site](https://alies85.github.io/pulse-monitor/support/) for troubleshooting and direct email support. [Report a bug](https://github.com/alies85/pulse-monitor/issues) with your Windows version and steps to reproduce it. Remove personal paths and usage data from screenshots before posting.

Released under the [MIT license](LICENSE).
