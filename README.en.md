# Codex LinkWatch

[简体中文](README.md) · **English** · [Windows x64 ↓](https://github.com/AzzzWhy/CodexLinkWatch/releases/tag/v1.3.0)

An unofficial Windows monitor for Codex Desktop. See whether a selected thread recently reused a secure WebSocket (WSS) connection or fell back to HTTPS. The optional bundled engine also counts incoming and outgoing WebSocket frame bytes.

> [!WARNING]
> **AI-generated software. Using a modified client carries account risks, including restrictions, suspension or closure.**
>
> OpenAI Codex (AI) generated the new code, patches, tests and documentation at AzzzWhy’s request. AzzzWhy publishes this project independently. The panel and custom engine are unsigned. OpenAI has not endorsed this build. There has been no independent security audit.
>
> There is no reliable estimate of the chance of an account ban. A failed handshake, a 426 response or an HTTPS fallback alone tells you little about account standing. Read the [risk and privacy guide](docs/RISKS.en.md) and [OpenAI’s account guidance](https://help.openai.com/en/articles/10562188-openai-account-warnings-safety-suspensions-and-closures). If you cannot accept the uncertainty, stay with the official client and skip installation.

**[Download v1.3.0 and checksums](https://github.com/AzzzWhy/CodexLinkWatch/releases/tag/v1.3.0)** · [User guide](docs/USAGE.en.md) · [Tests](docs/TESTING.en.md) · [Build from source](docs/BUILD.en.md)

## Choose a mode

| Goal | First step | What to expect |
| --- | --- | --- |
| Check the protocol with minimal setup | Open the official Codex desktop app, then run `CodexLinkWatch.exe` | Read local connection events and compressed HTTPS upload totals. Plugin registration is optional |
| Start LinkWatch with Codex and keep the official engine | Run `Restore-Official.ps1` before `Install.ps1` | Register the local plugin and keep the official fallback policy. The installer still copies the separate engine |
| Stop model requests if WSS is unavailable | Install and confirm the **Active** engine says **Metered WSS** | Measure WSS frames across threads. The local modified engine blocks HTTP fallback for Responses model requests |

**Start with the first row if you only want to see the protocol.** The panel also writes statistics locally. The official engine lacks the frame counter. Missing WSS measurements do not imply zero traffic.

<p align="center">
  <img src="docs/panel-example.en.png" width="440" alt="English LinkWatch window with thread status, a ten-minute WSS chart, HTTPS uploads and adapter counters">
  <br><sub>Synthetic test data. The thread identifier and traffic figures are fictitious.</sub>
</p>

## Language and upgrades

Choose **中 / EN** at the top right of the panel or **语言 / Language** in the tray menu. **System** uses Simplified Chinese on systems with a Chinese display language and English elsewhere. Select **简体中文** or **English** to override it. Your thread selection, chart and counters stay in place. Changing the language does not restart Codex.

- **Panel only.** Exit the old monitor from the tray (退出本次监测 in v1.2.0). Start `CodexLinkWatch.exe` in a freshly extracted folder.
- **Existing plugin.** Verify the new ZIP first. Save your work, let all tasks finish and fully exit Codex. Run the old `.\卸载.ps1` in the old folder to remove its registration. Install from the new folder as described below. History and preferences are preserved. Keep the two folders separate.
- PowerShell messages show both languages. The English entry points call the same scripts as their Chinese counterparts. Keep the original file names and directory structure.

## Verify and run

1. Download **`CodexLinkWatch-v1.3.0-windows-x64.zip`** and `SHA256SUMS.txt` from the release. GitHub’s automatic source archives omit the executables. The full ZIP includes the panel, plugin, compiled WSS engine, scripts, source, tests and notices. You still need a matching official installation.
2. Check the publisher. Compare the local SHA-256, the release notes and the checksum file. Stop on a mismatch or a security warning. Keep protection and signature checks enabled.

```powershell
Get-FileHash -LiteralPath .\CodexLinkWatch-v1.3.0-windows-x64.zip -Algorithm SHA256
Get-Content -LiteralPath .\SHA256SUMS.txt
```

3. Extract the entire ZIP into a permanent, private, user-writable directory. Open 64-bit PowerShell 7 in the folder containing `CodexLinkWatch.exe`.
4. Run `.\Verify.ps1` to check the manifest, official engine and helpers, signatures and execution alias. `.\Verify.ps1 -OnlyFiles` checks just the package. Neither command installs software or restarts Codex.

This release targets **Windows x64 and official engine 0.177.4**. The tested Store build was `26.1209.5187.0`. [runtime.json](WSS/runtime.json) pins file hashes. Other builds are unverified. Repeat verification after a Store update. If verification fails, use the official app. Avoid downgrading Codex to install LinkWatch.

## Optional installation

> [!IMPORTANT]
> On first install with no saved engine preference, the LinkWatch launcher selects **Metered WSS**. A network without WSS support may cause requests to fail. To observe only, open the standalone panel.

Save work in every window and wait for all tasks to finish. Run one of the following options without administrator privileges. PowerShell 7 was tested. If your organization restricts scripts, contact the administrator and keep the machine policy in place.

**Keep the official engine and register the plugin**

```powershell
.\Restore-Official.ps1
.\Install.ps1
```

**Install with the default metered engine on a fresh profile**

```powershell
.\Install.ps1
```

The installer registers a local plugin source in the current user’s Codex configuration, copies the custom engine and verified local helpers, and backs up and redirects the desktop shortcut only if its target matches the expected official entry. It leaves WindowsApps intact. Keep the extracted folder in place because the local plugin source depends on its path.

Launch via that desktop shortcut or run `.\CodexLinkWatch.exe --launch`. A running desktop instance may keep its previous engine. Check **Active**, choose the desired engine under **On restart** and click the restart or switch button when ready. Restarting affects every window in that desktop process. LinkWatch does not schedule automatic restarts.

## Read the counters separately

| Counter | Scope | Limits |
| --- | --- | --- |
| WSS | Received and sent frame bytes across local metered Responses sessions since desktop launch | Excludes upgrade, TLS, TCP/IP, proxy overhead and retransmissions |
| HTTPS | Logged `post_compression_bytes` | Counts compressed upload bodies, possibly including failed attempts and retries. Downloads are excluded |
| Adapters | Physical and tunnel interface changes since monitoring began | Includes other apps. The same traffic may cross multiple interfaces |

The top status refers to the selected thread, while the counters can cover multiple threads. **Never add the three rows or convert them directly into proxy bills, token counts or cost.** WSS still transfers context, images and replies. Retries may increase traffic. Sign-in, tools and updates may continue to use HTTPS.

## Restore or uninstall

1. `.\Restore-Official.ps1` changes the preference for future launches without interrupting your current task.
2. Once all work is saved, exit Codex completely and reopen it from the Windows Start menu. Alternatively choose **Official** in the panel and request a restart. Check **Active**.
3. Run `.\Uninstall.ps1` in the original extracted directory to remove integration and attempt shortcut restoration. Logs, preferences, the separate engine and backups remain. See [Recovery and cleanup](docs/USAGE.en.md#recovery-and-cleanup).

## Data, feedback and licensing

- Data lives in `%USERPROFILE%\.codex\link-watch` or under `CODEX_HOME` if set. The optional `linkwatch_status` MCP tool returns a summary to its host. The host may send it to a model. See [Local data](docs/RISKS.en.md#local-data).
- [Report an issue](https://github.com/AzzzWhy/CodexLinkWatch/issues) with versions, reproduction steps and a redacted error. Keep tokens, account details, conversation files and logs private.
- New independent code is available under the [MIT License](LICENSE). Retain the copyright and license text when redistributing it. Upstream code, dependencies and upstream portions of patches retain their licenses. See [Notices](NOTICE.en.md), [third-party licenses](third-party/NOTICES.txt) and [MPL sources](third-party/MPL-SOURCES.md).
