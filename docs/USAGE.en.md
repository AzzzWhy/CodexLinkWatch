# User guide

[简体中文](USAGE.md) · **English**

[Home](../README.en.md) · [Risks and privacy](RISKS.en.md) · [Test coverage](TESTING.en.md)

## First run

1. Verify the [full Windows release](../README.en.md#verify-and-run). To see the protocol, start the official Codex desktop app and run `CodexLinkWatch.exe` in the extracted folder.
2. Click **Threads** and match the shortened ID. Successful reuse in another thread tells you nothing about the one you selected.
3. Check **Active** near the bottom for the engine detected from the backend process path. The top card shows the latest connection evidence for the selected thread. An idle thread can retain its previous status.
4. Use Codex normally. The panel polls about every 1.5 seconds. Logs can lag by several seconds or longer. LinkWatch does not send a model request to test the connection.

## Switch languages

Choose **中 / EN** at the top right or **语言 / Language** in the tray. Changing the language keeps the selected thread, chart, restart target and counters. Wait for any pending restart checks to finish first. Operating-system dialog buttons and external programs may follow their own display languages.

The preference lives in `link-watch\language.txt` under the Codex home directory. `auto` selects Simplified Chinese for Chinese Windows display languages and English otherwise. `zh-CN` and `en` select a fixed language. Missing or invalid preferences use the system setting. If the preference cannot be saved, the change lasts for this run. The tool name stays `linkwatch_status`. A host may cache its description until it loads the tool again.

## Understand the indicators

| Indicator | Meaning |
| --- | --- |
| Official | The monitored backend runs from the official installation. It controls its own transport policy |
| WSS only | The separate engine is active. An older version may lack metering |
| Metered WSS | The detected path matches the metered engine. Frame samples confirm actual traffic |
| Checking or unknown | The backend may be starting, versions may be mixed, or logs may be unreadable |
| Verifying WSS | The thread attempted a WebSocket connection or authenticated. Reuse has yet to be confirmed |
| WSS reused | The thread logged reuse of a Responses WebSocket. It may disconnect later |
| HTTPS POST | The monitor saw a model fallback or a matching model request event. Sign-in and update traffic alone do not establish a fallback |
| WSS failed | Check TLS, timeouts, the protocol upgrade or message size. The metered engine blocks model HTTP fallback and tries WSS on the next request |
| Unmetered | The engine may lack a counter, the handshake may have failed, or the first usable sample may still be missing |

### Compare equal time windows

**Switch chart** alternates between WSS traffic and HTTPS uploads. The chart covers up to ten minutes in ten-second bars. For a fair comparison, match duration, task, attachments, concurrent threads and network path. A new monitor may have less than ten minutes of data.

- Frame counters sit between WebSocket framing and TLS. They include the negotiated compressed payload, headers, masks, fragments and control frames. A process tries to flush changed totals about every 0.75 seconds and again on connection release. An abrupt exit may lose the last increment.
- Each CSV in `wire` belongs to one metered backend process. Its name contains a Unix millisecond timestamp and process ID. Columns are `unix_ms`, `rx_frame_bytes_total` and `tx_frame_bytes_total`. For the total, add the last complete row’s byte columns. For an interval, subtract starting counters from ending counters. Never sum cumulative rows.
- If received and sent bytes go from 1,000 and 400 to 1,500 and 700, the interval total is 800 bytes. Compute each process separately and check for new files, restarts or missing samples. The UI uses 1 MB = 1,000,000 bytes.
- `websocketStatus` is `measured`, `partial` or `unavailable`. `websocketRecent600sBytes` covers both WSS directions. `recent600sBytes` covers only compressed HTTPS request bodies.
- To estimate proxy usage, compare deltas on your proxy dashboard over equal periods and isolate other apps. WSS excludes lower-layer network costs and HTTPS excludes downloads. A ratio between the two counters cannot tell you the percentage saved.

### Read a summary from a script

In v1.3.0, use `displayModeCode` for the selected thread, `modeCode` for the latest thread and `perThread[].modeCode` for each listed thread. Values are `IDLE`, `VERIFYING`, `WSS`, `HTTPS`, `FAILED` and `UNKNOWN`. `uiLanguage` identifies the effective language. Text fields such as `displayMode`, `mode` and reasons may change with the language. Older records lack the new fields.

If A is selected and B sends a later request, `displayThread` and `displayModeCode` still describe A. `latestThread` and `modeCode` describe B. Auto-select gives priority to recent fallbacks. When a restart is being verified, the original thread takes priority.

Check `observed` first. A summary can be stale or incomplete.

```powershell
$root = if ($env:CODEX_HOME) { $env:CODEX_HOME } else { Join-Path $env:USERPROFILE '.codex' }
Get-Content -LiteralPath (Join-Path $root 'link-watch\current.json') -Raw -Encoding UTF8 |
    ConvertFrom-Json |
    Select-Object observed,engine,uiLanguage,displayModeCode,readOk,websocketStatus,
        websocketRxBytes,websocketTxBytes,websocketRecent600sBytes,recent600sBytes
```

## Startup and engine changes

- Running `CodexLinkWatch.exe` shows the panel. If Codex is closed, the monitor asks whether to launch it. `--watch` monitors an existing process, `--launch` launches or activates Codex with the saved preference, and `--mcp` is the plugin’s standard input/output entry point.
- The installer uses the official CLI to register `linkwatch-local` and `codex-link-watch@linkwatch-local`. When the host initializes the plugin, it attempts to start the tray monitor. If the plugin is unavailable or restricted by policy, open the monitor manually. There is no new system service or scheduled startup task.
- Only a desktop `Codex.lnk` that exactly matches the expected AppsFolder command is backed up to `link-watch\startup\Codex.original.lnk` and redirected. Start menu, taskbar, notification and other shortcuts may start the official app directly.
- Save work across all windows and wait for tasks to finish. Choose **WSS only** or **Official** under **On restart**, then click the matching switch or restart button. Changing the selection by itself leaves open connections intact.
- LinkWatch checks recent tasks, windows, backend processes and focus. It can refuse a restart for about 12 seconds after a request ends. Keep one target main window open. Avoid switching windows or typing during the restart. The monitor requests a normal exit using Ctrl+Q. Handle any confirmation dialog yourself. The monitor does not force-kill Codex.
- Once the old app and backend exit, LinkWatch attempts to reopen Codex. If it identifies the original thread, it requests that thread and waits for its reuse event. A new window alone cannot confirm recovery.
- The modified launch uses `CODEX_CLI_PATH`, `CODEX_APP_SERVER_FORCE_CLI` and `CODEX_LINKWATCH_WIRE_DIR` for child processes. System environment variables, proxy settings, root certificates and WindowsApps are left intact. A custom `CODEX_APP_SERVER_WS_URL` conflicts with this local launch path.

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| Missing file, signature or hash mismatch | Use the official entry. Check the download, extraction, installed version and system time. Do not download replacement executables from third parties |
| Execution alias missing | Check Windows app execution aliases for the official desktop entry. Skip the custom engine if the alias is unavailable |
| Active engine did not change | Look for an old backend, multiple instances or a notification opening the official app. Save work, quit all instances normally and verify the next launch |
| HTTPS appears with the custom engine | Check **Active**, thread ID, timestamps, old records and other instances. Sign-in, tools and updates may still use HTTPS |
| Unexpectedly heavy traffic | Look for reconnects, attachments, context size and other apps. Stop retries and check completed actions and usage before continuing |
| 426, interrupted TLS or oversized message | Check that the network supports WebSocket upgrades and reduce request size. Return to the official engine if needed |
| Logs unreadable or incomplete | Check the Windows user, `CODEX_HOME` and app version. This release reads `logs_*.sqlite` and `state_*.sqlite` in the Codex home. Paths and schemas may change |
| Source conflict or interrupted install | Keep the extracted files. Remove the old registration from its original folder first. Preserve other plugins, backups and custom configuration |

## Upgrading a plugin

Follow the [upgrade steps](../README.en.md#language-and-upgrades) before changing folders. After installation, check the version in the title bar and the **Active** engine. For panel-only use, exit the old tray monitor and open the new executable.

## Recovery and cleanup

1. Run `.\Restore-Official.ps1` in the complete extracted package, or switch to the official engine in the panel. The script writes `official` to `link-watch\preferred-engine.txt` for future launches.
2. Save work, exit every Codex process normally and open the official entry from the Windows Start menu. This also works when the monitor or scripts are unavailable.
3. To remove integration, run `.\Uninstall.ps1` from the original extracted folder. It requests monitor exit, removes this plugin and source, and attempts shortcut restoration after checking the target and backup. If files are busy, close Codex normally and retry. Check plugin settings if the CLI or configuration has changed.
4. Check that the desktop shortcut no longer targets `link-watch\bin`. With a missing backup, unexpected target or custom shortcut, the script may preserve it. Use Start until you verify the shortcut.
5. History, preferences, backups, the engine and extracted folder remain. Only remove your own `link-watch` and extracted package directories after uninstalling, closing related processes and confirming you no longer need backups. **Keep the rest of `.codex` or `CODEX_HOME` intact.** It includes your login, other settings and sessions.
