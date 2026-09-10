# User Guide

## Status page
**Start** launches the Desktop Commander remote MCP agent. **Stop** terminates the agent process tree. **Restart** performs Stop, waits briefly, and starts it again. **Clear log** clears the visible activity log.

The status card shows connection state, computer name, Windows user, MCP user, MCP server, device ID, and uptime. Values such as MCP User and Device ID are extracted from the Desktop Commander agent output after the remote session becomes ready.

## Activity log
The manager captures both standard output and standard error as UTF-8. Lines are cleaned of ANSI terminal sequences and displayed with INFO, SUCCESS, WARN, or ERROR coloring. Use **Copy** to copy the full visible log.

## Proxy page
Enable **Use proxy for Desktop Commander**, then configure protocol, host, port, and optional username/password. Use **Test proxy** to verify that an HTTP request can reach the MCP information endpoint through the configured proxy.

The Windows system proxy is not modified.

## Chrome page
The embedded browser uses Microsoft WebView2. Use the `+` button for a new tab. Tabs have independent WebView2 instances. The address bar accepts a URL or search phrase. Popup/new-window requests are redirected into a new internal tab.

The browser proxy toggle controls whether the active tab is recreated using the configured proxy or Direct mode. Changing proxy mode recreates that WebView2 tab while keeping its current URL.

## Closing the application
Closing the manager saves non-secret proxy settings and stops the agent process started by this application.
