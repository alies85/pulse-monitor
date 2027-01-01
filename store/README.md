# Microsoft Store packaging

Use PowerShell 7 on Windows x64 with the Windows SDK and .NET 10 SDK. Run `./store/Package.ps1` from the repository root. Enter the package name, publisher distinguished name and publisher display name from **Product identity** and the reserved product name from **Manage app names**. The optional `-ApplicationDisplayName` changes the name in Windows. Use a new four-part version ending in zero for each submission.

The script publishes a self-contained desktop app, generates the manifest and logos, then runs MakeAppx. The unsigned MSIX in `artifacts` is intended for Store submission. Do not distribute a test identity as a release.

## Certification notes

- **runFullTrust** is used for the WinUI desktop process, system tray, adapter counters and process metadata.
- **allowElevation** is used after the user selects **Enable app tracking** and accepts Windows UAC. The packaged UI and notifications run with standard privileges. The elevated process runs the kernel TCP/IP trace and handles only requests to apply or release an outbound firewall pause or NetQos upload cap for a verified executable. The UI sends an opaque target identifier, a duration and an optional rate over a local pipe. Both ends verify the peer process.
- The helper maintains only Pulse-owned, temporary Windows policies. It ends and cleans up when the UI disconnects and checks for stale policies on the next elevated launch. Only the unelevated UI saves usage history and logs in the PulseNet app-data folder.
- Packaged notifications use the package identity. The installer and scheduled sign-in configuration are not part of this MSIX.
- Before submission, test a signed package in a clean Windows profile. Verify that Launch and canceling UAC leave device-wide totals working. After accepting UAC, verify that only the helper is elevated, per-app traffic is attributed, both rule types can be applied and removed, and the helper exits when tracking stops or the UI closes. Check notifications, tray reopening, rule expiry and uninstall. MakeAppx validates package structure.

Use [listing.md](listing.md) for the English description and search terms. Capture screenshots with sample traffic and no personal identifiers.

Use [allowElevation.md](allowElevation.md) for the capability reconsideration and certification instructions. Set the Store support contact to the direct publisher email in Properties.
