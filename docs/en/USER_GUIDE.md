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

## Version 2.0.0-rc.1
- Default Agent is pinned to 0.3.5. Change Agent version explicitly, or enter latest to opt into updates.
- Device ready indicates Agent-reported readiness, not verified remote execution.
- Auto recover on exit is optional: up to three retries after a nonzero exit (15, 30, 60 seconds). Manual Stop cancels retries. No forced restart on network warnings.
- Test network checks HTTPS reachability and latency, not MQTT, Broadcast or end-to-end MCP.
- The Usage dashboard opens the official account page. Enter from Usage saves a dated percentage; Refresh saved reloads usage.json locally. Values older than 15 minutes are marked stale. No live quota API is implemented.
- The manager checks for another remote Agent and prevents a second Manager instance. Stop an external Agent manually only after its work finishes.
- Diagnostic logs contain state changes, transport warnings and HTTPS results, not raw Agent output. Keep settings.json, usage.json and logs private.
- This is a release candidate. Interactive Agent start, proxy/MQTT and long-running stability tests are pending.

## Compact UI (RC2)
Start and Stop are fixed at the bottom left. Quick Info and Recovery & Network appear side by side; Device & Credit, Quick Info, Recovery & Network and Activity Log expand independently and start collapsed. Connection status and the dated credit summary remain visible. The DC icon identifies the Manager in Windows. Configuration remains in the expandable Status sections.

Device & Credit is collapsed by default; expand it to see device information and credit controls. The dated credit summary remains visible.

## Connection routes (v2.0.0-rc.13)
- Proxy: enable Use proxy for Agent, enter Primary settings, and optionally enable Backup / automatic failover and enter its settings. Test each individually and use Save settings. Passwords must be entered again after restarting Manager.
- Startup tries Primary then Backup, with no direct fallback if both HTTPS probes fail. While running, a switch requires three consecutive unsuccessful HTTPS checks and a healthy alternate, up to three live switches per manual Start. The footer shows the active route. A switch restarts only the managed Agent, so a remote session may briefly disconnect.
- L2TP Application Only: on the Proxy page choose Use L2TP — Application Only, Create profile (server and IPsec pre-shared key), then enter Username and Password on the Proxy page and click Connect. Verify the status before Start. The Manager creates a current-user VPNv2 profile with system-wide SplitTunnel and ForceTunnel filters only for the Manager executable and its private Agent Node path. Disconnect stops a running VPN-mode managed Agent. No full-tunnel or direct fallback is intentionally selected. Windows stores the PSK. Optional Remember credentials securely stores the VPN login in the current-user Windows Credential Manager, never in settings.json. Uncheck it and save settings to remove the saved login. Node.js/npm in Program Files is required; administrator rights may be necessary. Chrome/WebView2 and unrelated Node applications are not included. Moving the executable changes the profile identity; remove the old disconnected profile before moving. Real server connectivity and packet-level isolation still require acceptance testing; the periodic policy check is not a packet-level kill switch.
- **VPN Auto reconnect (3 s)** is enabled by default. Click Connect once with valid credentials to arm monitoring. After a detected drop, the Manager stops the managed Agent (if running), waits three seconds, then re-verifies policy and attempts the VPN connection. A failed transient attempt is retried after another three seconds. The previously running Agent resumes only after VPN route verification succeeds. Disconnect, disabling VPN recovery, changing route mode, closing the Manager, invalid credentials or unsafe policy cancel recovery; Stop cancels the Agent's pending restart. Windows negotiation can take longer than three seconds; no direct fallback is intentional, and this is not a packet-level kill switch.
- Agent status uses actual readiness/channel events and tool-call envelopes, never arbitrary command arguments or JSON results. The Activity Log summarizes tool names instead of exposing payloads. The green Connected state indicates Agent readiness or observed tool activity; HTTPS testing is not proof of end-to-end MCP response delivery.
- HTTPS tests do not verify MCP or all Agent transports. Chrome retains its separate Primary proxy behavior.
- **Usage:** open Usage dashboard once, sign in with the same Desktop Commander account and keep Auto refresh (60 s) enabled. The Manager reads only the rendered Tool calls card, displays used / limit, remaining percentage and reset date, and saves a local snapshot. Refresh usage reloads the official page; Manual entry remains available. If the session expires, sign in again; a previous-month snapshot is not current. No agent token/cookie is copied.
