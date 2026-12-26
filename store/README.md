# Microsoft Store packaging

Use PowerShell 7 on Windows x64 with the Windows SDK and .NET 10 SDK. Run `./store/Package.ps1` from the repository root and enter the package name, publisher distinguished name and publisher display name from the Partner Center **Product identity** page when prompted. Use a new four-part version ending in zero for each submission.

The script publishes a self-contained desktop app, generates the manifest and logos, then runs MakeAppx. The unsigned MSIX in `artifacts` is intended for Store submission. Do not distribute a test identity as a release.

## Certification notes

- **runFullTrust** is used for the WinUI desktop process, system tray, adapter counters and process metadata.
- **allowElevation** is requested for optional, user-initiated ETW tracking, firewall pauses and NetQos upload controls. The user can decline the Windows prompt and continue with device-wide monitoring.
- Packaged notifications use the package identity. The installer and scheduled sign-in configuration are not part of this MSIX.
- Before submission, test a signed package in a clean Windows profile. Check launch, notification delivery before and after elevation, tray reopening, expiry of temporary rules and uninstall. MakeAppx validation alone does not verify these behaviors.

Use [listing.md](listing.md) for the English description and search terms. Capture screenshots with sample traffic and no personal identifiers.
