# Troubleshooting

## Start reports that npx is missing
Install Node.js and verify this file exists:
`C:\Program Files\nodejs\npx.cmd`

Then run:
```powershell
& 'C:\Program Files\nodejs\npx.cmd' --version
```

## Agent stays Connecting
Check the Activity log. Confirm DNS/network access to `mcp.desktopcommander.app`, verify proxy settings, and test the proxy from the Proxy page.

## MCP User or Device ID remains '-'
These fields are populated from the Desktop Commander agent log only after the relevant `User:` and `Device ID:` lines are received. Wait until the agent reports Device ready/online.

## Embedded browser is blank or fails to start
Install or repair Microsoft Edge WebView2 Runtime. Also check network/proxy settings.

## Proxy works for agent but not browser
The agent proxy and browser tab proxy are related but separate runtime contexts. Ensure the browser tab proxy toggle is ON; changing it recreates the active WebView2 tab.

## Application process exists but no window appears
Build and run from source to inspect errors. A normal running instance must have a non-zero main window handle and the title `Desktop Commander Manager`.

## Reset local browser data
Close the app and remove `%LOCALAPPDATA%\DesktopCommanderManager\BrowserData` if you intentionally want to clear the embedded browser profiles.
