# Desktop Commander Manager

| English

A Windows Forms desktop manager for launching, monitoring, and stopping the Desktop Commander remote MCP agent, with built-in proxy configuration and a multi-tab WebView2 browser.

## Main features
- Start, stop, and restart the Desktop Commander remote agent from a GUI.
- Live connection state, uptime, MCP user, computer name, server, session, and device ID.
- Color-coded activity log with copy/clear actions.
- Built-in HTTP/HTTPS proxy settings for the Desktop Commander agent without changing the Windows system proxy.
- Proxy test against the Desktop Commander MCP endpoint.
- Embedded multi-tab browser powered by Microsoft WebView2, with per-tab Direct/Proxy mode.
- Local settings file; proxy password is intentionally not persisted.

## Quick start
1. Install Node.js so `npx.cmd` exists under `C:\Program Files\nodejs`.
2. Install Microsoft Edge WebView2 Runtime if it is not already present.
3. Download the Windows package from the repository **Releases** page, extract it, and run `DesktopCommanderManager.exe`.
4. Configure Proxy if required.
5. Open **Status** and click **Start**.
6. Wait for **Connected** and verify MCP User / Device ID.

For source builds, install the .NET 10 SDK and run `scripts\build-release.cmd`.

## Repository layout
- `src/  C# WinForms source code.
- `release/win-x64/ prebuilt self-contained Windows x64 release.
- `docs/en/ English documentation.
- `docs/fa/ Persian documentation.
- `examples/ sanitized settings example.
- `scripts/ build/run helper scripts.
- `.github/workflows/` â€” CI build check.

## Documentation
See `docs/en/INSTALLATION.md`, `USER_GUIDE.md`, `ARCHITECTURE.md`, `PROXY_SECURITY.md`, and `TROUBLESHOOTING.md`.

## Privacy and security
Desktop Commander runs with the permissions of the Windows user that launches it. This manager is not a sandbox. Configure Desktop Commander's own access restrictions appropriately. The GitHub package contains no saved MCP identity, device ID, proxy password, or private proxy IP from the development machine.

## Third-party components
This project launches the npm package `@wonderwhy-er/desktop-commander` and uses Microsoft WebView2. See `NOTICE.md`.

## License


Author credit shown in the application: **Amir Ghadimi**.

