# Proxy and Security

## Agent proxy
Proxy settings are applied only to the Desktop Commander child process through environment variables. The application does not change the global Windows proxy configuration.

Supported scheme values in the current UI are HTTP and HTTPS. Optional proxy authentication is supported. The password remains in memory while the application runs and is not written to `settings.json`.

## Browser proxy
The embedded WebView2 browser can run Direct or through the configured proxy. A proxy-enabled WebView2 environment is created with the `--proxy-server=` argument. Direct and Proxy browser profiles use separate local data folders.

## Important security boundary
Desktop Commander can expose powerful filesystem and command-execution capabilities. This manager does not create a security sandbox. Desktop Commander still runs as the current Windows user.

Recommended deployment practices:
- Use Desktop Commander's own `allowedDirectories` and blocked-command settings.
- Use a dedicated Windows account or VM when strong isolation is required.
- Keep the agent stopped when remote access is not needed.
- Do not commit `settings.json` if it contains internal proxy hosts or usernames.
- Do not commit access tokens, credentials, device IDs, or private logs.

## GitHub package sanitization
This package was created without the development machine's saved MCP identity, device ID, proxy password, or private proxy address. `examples/settings.example.json` contains only neutral defaults.
