# Pulse Monitor privacy notice

Pulse Monitor processes network usage locally on Windows. No Pulse account is required. The app does not send your usage history to the developer, run analytics, sell data or include advertising.

## What stays on the PC

Pulse reads adapter counters. With administrator approval, it uses Windows network events to attribute byte counts to processes. It may record dates, upload and download totals, process names and IDs, executable paths, parent process names, file descriptions, alert messages and preferences. Paths can include your Windows username. Pulse does not record packet contents.

Usage history and settings are stored under `%LOCALAPPDATA%\PulseNet`. The app keeps up to 90 recorded days and 200 recent alerts. Diagnostic files and recovery backups can remain longer. Windows may retain notifications in Notification Center. Alerts can display app names and traffic amounts.

## Budgets and usage patterns

Budgets use local adapter totals, including local network traffic while monitoring. Adaptive alerts keep up to 63 active 10-second samples (total bytes, uploaded bytes and hour when available) per app for up to 256 app names. Use Reset learning in Alerts to clear those samples. Pulse compares local interface addresses in memory to estimate per-app VPN usage. It saves byte totals without saving the addresses. VPN totals are a subset of app usage.

## Your controls

Exit Pulse from the tray to stop monitoring. Uninstalling the desktop edition preserves history. To erase local history, settings, backups and app logs, exit Pulse and delete the PulseNet folder listed above. Clear Windows notification history separately. Windows manages temporary firewall and QoS rules. Use Resume or exit normally to release active rules.

For questions, use [project issues](https://github.com/alies85/pulse-monitor/issues). Reports are public. Do not attach raw usage files, private paths or credentials.
