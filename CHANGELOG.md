# Changelog

## v2.0.0-rc.13 — 2026-12-07
- Fixed orphaned agent processes after Stop, launcher exit, restart or Manager exit by using an owned Windows Job Object with kill-on-close and a gated launcher.
- Stop now verifies zero owned processes, blocks Start on cleanup failure, and cancels in-flight startup and automatic Agent recovery. No broad Node.js termination; VPN controls remain independent.
- Verification: published executable passed 42 dedicated Agent lifecycle/Stop checks; 142 offline connection checks and 68 UI checks passed. Live native VPN provider tests were blocked by Windows policy/access errors and explicitly excluded from the offline run. Live Stop/Start on the user's current Agent is pending acceptance.

## v2.0.0-rc.12 — 2026-12-07
- Added official Usage dashboard browser integration and minute-by-minute refresh after sign-in; no credential or token extraction.
- Read the rendered monthly Tool calls card only, store exact used/limit and reset label, compute remaining percentage, and preserve legacy percentage-only caches.
- Refresh usage now requests a live dashboard refresh; old snapshots are explicitly stale and previous-month values are not treated as current. Manual entry remains available.
- Release build: zero warnings/errors; 112 connection and 68 UI checks passed. Isolated WebView2 fixture confirmed rendered-card extraction and hidden-window reading; live authenticated Usage login remains pending.

## v2.0.0-rc.11 — 2026-12-07
- Fixed false Degraded health caused by matching connection-warning words inside remote tool arguments/results.
- Classify only actual agent readiness, channel and tool-call envelope events; recognize restored tool activity. Keep genuine channel warnings visible.
- Summarize tool requests and completion in Activity Log without raw command arguments, metadata or JSON results; show green Agent online badge on observed readiness/activity.
- HTTPS test remains separate from end-to-end MCP verification.
- Release build: zero errors/warnings; 95 connection and 68 UI checks passed, including actual WinForms state transitions with simulated Agent events. Live upgraded Agent acceptance pending.

## v2.0.0-rc.10 — 2026-12-07
- Added optional three-second L2TP auto reconnect, an exact-profile RAS status poll, countdown, credential/policy failure controls and manual cancellation. No unattended VPN dial before user Connect.
- Wait for Windows interface/route discovery after dial; distinguish an actual global VPN default route from a pending interface and block Agent until verified.
- Pause and resume only the managed Agent after verified recovery; manual Stop cancels pending Agent restart. Preserve existing installation profile identity and Credential Manager login.
- Release build and automated checks: 74 connection and 68 UI assertions; live VPN reconnection requires interactive acceptance.


## v2.0.0-rc.9 — 2026-12-07
- Added in-app VPN Username and Password fields and opt-in Windows Credential Manager storage; no plaintext credential in settings.json or shell arguments.
- Connect invokes native RAS with the verified application-only profile. Preserved existing filters and installation-path identity.
- Clicking Amir Ghadimi opens https://github.com/amirarsalan251.
- Release build: zero warnings and errors. Passed 56 connection and 68 UI checks, including dummy Vault round-trip/removal, RAS ABI read-only check, profile creation/read-back/removal and GitHub link.
- Actual VPN server authentication, live Agent connectivity and packet-level isolation remain pending interactive acceptance. No live VPN or Agent was started during automated tests.
## v2.0.0-rc.8 — 2026-12-07
- Replaced system-wide L2TP option with Application Only. The Manager provisions a native current-user Windows VPNv2 L2TP/IPsec profile with SplitTunnel globally and ForceTunnel traffic filters for its own exact executable and a dedicated private Node.js executable.
- Create, Refresh, Connect (native credentials dialog), Disconnect and Remove controls; no selection of arbitrary full-tunnel or all-user VPNs. The PSK is passed to Windows through stdin and is not stored by the Manager. Windows stores the profile.
- Verify exact profile filters, L2TP type, split policy, and absence of VPN default route before starting. Monitor while running and stop the managed Agent if verification fails; a periodic check is not a packet-level kill switch. Block switching to Proxy/Direct while this profile is connected.
- Keep Primary/Backup proxy behavior, settings migration, and separate Chrome configuration. Unrelated Node processes use their ordinary executable.
- 46 connection assertions and 68 UI assertions passed, including Windows native temporary dummy profile creation, read-back and removal; no actual VPN was dialed or Agent started. Real server connectivity, routing/packet isolation and live Agent transports remain pending interactive acceptance.
## v2.0.0-rc.7 — 2026-12-07
- Added independent Primary and Backup HTTP/HTTPS proxy profiles, tests, saved configuration and optional automatic failover.
- Startup tries the Primary then Backup when failover is enabled; never intentionally falls back to direct connection. Running Agent checks HTTPS about every 30 seconds and switches after three consecutive failures only if the alternate passes its probe (up to three live switches per manual start).
- Added Windows L2TP mode, read-only enumeration, explicit connect/disconnect using native VPN profiles and a Windows VPN settings shortcut. VPN changes OS routing; credentials remain in Windows; no automatic OS-wide VPN connection.
- Preserved legacy primary configuration, redacted proxy credentials from app logs, and retained separate Chrome primary proxy behavior.
- Release build and 98 automated assertions passed (68 previous UI checks, 30 connection checks, including simulated failover and native read-only VPN enumeration). No live VPN profile was available; real Agent failover, MQTT/Broadcast transport and VPN connectivity require interactive acceptance.

## v2.0.0-rc.6 — 2026-12-07
- Placed Quick Info and Recovery & Network side by side with equal widths; each expands and collapses independently.
- Added a multi-resolution DC application icon to the executable and main window.
- Passed 68 UI assertions across three window sizes, including independent accordion heights and embedded icon checks.

## v2.0.0-rc.5 — 2026-12-07
- Moved device information and credit details into a new Device & Credit accordion, collapsed by default.
- Kept connection status and a dated credit summary visible when collapsed.
- Passed 48 UI assertions across three window sizes.

## v2.0.0-rc.4 — 2026-12-07
- Centered equal-width Start and Stop buttons with symmetric sidebar margins.
- Removed the Settings navigation item; settings remain in expandable Status sections.
- Restored active navigation focus after closing About.
- Passed 42 UI assertions across three window sizes.

## v2.0.0-rc.3 — 2026-12-07
- Fixed accordion content overlapping its header: explicit header/body layout rows.
- Refined navigation icons, status card, dividers and Offline badge.
- Verified 33 UI assertions across three window sizes and inspected rendered expanded controls.
- Agent startup and network stability remain pending interactive testing.

## v2.0.0-rc.2 — 2026-12-07
- Redesigned compact Status dashboard with fixed Start and Stop at the bottom left.
- Quick Info, Recovery & Network and Activity Log are collapsed by default and independently expandable.
- Account credit remains visible, and device fields have full-value tooltips.
- Settings opens Quick Info and Recovery & Network; About shows application version.
- UI smoke tests passed at 1050x680, 1250x760 and 1500x900; existing Agent was not stopped.
- Interactive remote/proxy and long-duration tests remain pending.

## v2.0.0-rc.1 — 2026-12-07

### Added
- Explicit Agent version selection, default 0.3.5.
- Optional capped process-exit recovery, duplicate Agent check, single-instance Manager.
- HTTPS latency probe, diagnostic state and transport warning logs.
- Dated remaining-credit display, local refresh/manual entry, official Usage dashboard link.

### Fixed
- Readiness indicator no longer claims full end-to-end health.
- Stale process events cannot overwrite new Agent state.
- Improved proxy environment and authenticated proxy testing.
- Settings remain compatible; passwords are not persisted.

### Verification and limitations
- Release build and framework-dependent publish succeeded with zero errors and warnings.
- Windows form smoke test: main window opened and responded.
- Full Agent startup, proxy/MQTT routing, recovery behavior and long-duration stability are pending interactive acceptance.
- Credit is a dated local snapshot, not a live API; no account data is included in distribution.
- Agent is a third-party dependency; its service changes are not controlled by this project.