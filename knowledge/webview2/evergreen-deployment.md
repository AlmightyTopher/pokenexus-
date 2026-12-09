# WebView2 — Evergreen deployment & local hosting

## Summary
Use Evergreen distribution mode (recommended by Microsoft; preinstalled on Windows 11; deployed to eligible Windows 10 devices). Fixed Version (250 MB+) is rejected for PokeNexus.

## Facts
- **Claim:** Evergreen runtime is preinstalled on Windows 11; most eligible Windows 10 devices received it via managed rollout.
  - Source: https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/evergreen-vs-fixed-version (official, updated 2025-10-15)
  - Caveat: still ship a bootstrapper fallback for edge cases where runtime is missing.
- **Claim:** Evergreen bootstrapper installs silently, per-machine when elevated, per-user otherwise.
  - Command: `MicrosoftEdgeWebview2Setup.exe /silent /install` (bootstrapper ~2 MB).
  - Standalone installer (`MicrosoftEdgeWebView2RuntimeInstallerX64.exe`) for offline scenarios.
  - Source: https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/distribution
- **Claim:** WebView2Loader.dll is shipped with the app; for managed apps it's handled automatically by the WebView2 NuGet SDK targets (Microsoft.Web.WebView2).
  - Single-file publish consideration: static linking option exists for native apps; managed WPF apps normally ship WebView2Loader.dll alongside — verify with `PublishSingleFile` in Phase 5.

## Integration approach for PokeNexus
- WPF `WebView2` control hosting local static frontend (`web/PokeNexus.UI` dist folder).
- Local hosting: load via `webView.CoreWebView2.SetVirtualHostNameToFolderMapping` or navigate to local file; message bridge via `CoreWebView2.WebMessageReceived` + `PostWebMessageAsJson` (research detail pending Phase 5 implementation).
- WebView2 user-data folder must be in persistent app-data location, NOT the install dir (install dir is disposable).
- Visual fallback UI is mandatory (spec §22): WebView failure → simple native list UI.

## Known risks
- Evergreen updates automatically — API availability can change; do not depend on newest APIs without capability checks.
- Corruption scenarios: WebView2 runtime registry/install corruption → safe-mode repair path must reset/repair user data folder (research `AreBrowserExtensionsEnabled`-style probes later).
- Fixed Version rejected: 250 MB+, manual updates, Win10 App Container ACL requirements.

## Status
- KNOWN GOOD (documented): distribution modes, bootstrapper usage, .NET integration points.
- UNKNOWN / REQUIRES TESTING: virtual-host mapping details for local static hosting; message bridge patterns in current SDK version; single-file publish compatibility.