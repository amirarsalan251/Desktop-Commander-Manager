# Installation

## Requirements
- Windows 10, Windows 11, or a compatible Windows Server desktop environment.
- x64 processor for the supplied release.
- Node.js installed in the standard path: `C:\Program Files\nodejs`.
- Internet/network access to the Desktop Commander remote MCP service.
- Microsoft Edge WebView2 Runtime for the embedded browser.
- For source builds only: .NET 10 SDK and optionally Visual Studio 2022 or newer.

## Using the prebuilt application
1. Open `release\win-x64`.
2. Run `DesktopCommanderManager.exe`.
3. If Windows displays a security warning, review the file source and publisher information before continuing.
4. Configure proxy settings only if your network requires a proxy.
5. Click **Start** on the Status page.

The application starts Desktop Commander using:
`npx --yes @wonderwhy-er/desktop-commander@latest remote`

## Building from source
From the repository root:

```powershell
.\scripts\build-release.ps1
```

The self-contained build is created under `release\win-x64`.

For development:

```powershell
.\scripts\run-source.ps1
```

## WebView2
The .NET application includes the WebView2 SDK dependency, but the WebView2 Runtime must exist on the target Windows computer. Modern Windows installations often already include it.

## Settings
At runtime, the application stores `settings.json` next to the executable. It saves proxy enable state, scheme, host, port, and username. The proxy password is not saved.
