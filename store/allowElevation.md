# Store reconsideration request

Pulse Monitor starts as a standard-user WinUI app. Live device totals, tray, notifications, budgets and local history run at that privilege level. Only selecting Enable app tracking and accepting Windows UAC starts a separate, windowless elevated helper. Canceling UAC leaves device monitoring available. There is no automatic elevation or elevated sign-in task in the Store package.

Why elevation is necessary. Adapter counters at standard privilege give device totals but cannot identify which process caused a burst. The helper uses the Windows kernel TCP/IP ETW provider to attribute sent and received bytes to processes. The two optional traffic controls require Windows to create or remove an outbound Windows Firewall rule or an ActiveStore Windows QoS upload policy for a specific executable. Standard-user adapter monitoring was retained as the fallback. A local proxy would cover only traffic that apps send through it and cannot provide the same device-wide attribution or per-executable Windows policy controls. We replaced whole-app elevation with the helper to keep privileges scoped to this work.

Safeguards. The local named pipe has a restricted ACL. Each side verifies its peer PID, and the helper verifies that its peer runs the same executable in the same Windows session. The protocol accepts only Poll, Pause, Limit and Resume. The helper verifies observed executable paths against Windows process image information and maps them to opaque target IDs. It validates the app target, duration and rate, rejects protected or unsupported paths, and acts only on Pulse-owned rules. It stops on disconnect or inactivity and attempts to remove its rules on disconnect, normal exit or expiry. The next helper session can clean up stale Pulse-owned rules. Users can also choose Resume or Stop app tracking. Upload caps are subject to Windows QoS support and can be bypassed by some VPNs.

Use and storage assurance. We will use allowElevation only for process-level network byte counts and the user-requested controls described above. The helper writes no app history, settings or diagnostic files. Its policy changes are limited to Pulse-owned rules in Windows Defender Firewall and Windows QoS ActiveStore. The standard-user app writes local history, settings and diagnostics under %LOCALAPPDATA%\PulseNet, or its Windows-redirected package location. No usage history is transmitted.

Support contact entered under Properties > Support info > Use different details for this app > Support contact info is alimesmatparast@gmail.com.

## Notes for certification

Launch Pulse Monitor. Device totals will appear with standard privileges. Select Enable app tracking and approve the Windows prompt. Generate traffic in a desktop app and open Apps. The status changes to Live and the app shows its traffic. For an eligible executable, open Manage and try Pause outbound traffic or Limit upload speed, then select Resume. Test upload speed on a connection supported by Windows QoS. Use Stop app tracking to close the helper while device totals continue. In Alerts, choose Send test notification to check the Windows notification. Right-click the tray icon and choose Exit Pulse for full exit. No account is required.

Support email: alimesmatparast@gmail.com
