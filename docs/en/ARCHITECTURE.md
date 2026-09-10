# Architecture

## Technology
- C# / Windows Forms
- .NET 10 Windows target
- Microsoft.Web.WebView2
- Node.js / npx for launching Desktop Commander

## Main files
`Program.cs` initializes WinForms and opens `MainForm`.

`MainForm.cs` contains the UI and application logic: navigation, agent process management, log parsing, proxy configuration/testing, local settings, and the WebView2 multi-tab browser.

## Agent lifecycle
`StartAgentAsync` builds a `ProcessStartInfo` for `cmd.exe`, launches `npx.cmd`, redirects stdout/stderr, and optionally injects proxy environment variables. `HandleLine` parses output and updates connection state and identity fields. `StopAgent` kills the complete child process tree started by the manager.

## Proxy model
When Desktop Commander proxy is enabled, the agent process receives `HTTP_PROXY`, `HTTPS_PROXY`, `NO_PROXY`, `NODE_USE_ENV_PROXY`, and `NODE_USE_SYSTEM_CA`. When disabled, the launched process is configured for direct access.

## Browser model
Each browser tab is represented by a `BrowserTab` object with a header, page panel, WebView2 instance, URL, title, and proxy state. WebView2 user data is stored under `%LOCALAPPDATA%\DesktopCommanderManager\BrowserData\Direct` or `Proxy`.

## Settings model
The application serializes a small `Settings` record to `settings.json`. Password is excluded by design.

## Scope
The manager controls only processes it launches. It does not replace Desktop Commander's own authorization, filesystem restrictions, terminal restrictions, or remote MCP security model.
