# Risks and privacy

[简体中文](RISKS.md) · **English**

[Home](../README.en.md) · [Return to the official engine](USAGE.en.md#recovery-and-cleanup)

**This is AI-generated software.** AzzzWhy specified the requirements and decided what to publish. OpenAI Codex (AI) generated and organized the new code, patches, tests and guides. Upstream components have their own authors and licenses. This community build has no OpenAI endorsement or independent security audit. Mistakes in log interpretation, error handling and restart decisions are possible.

## Could my account be banned?

**Account restrictions, suspension or closure are possible. We cannot guarantee account safety or estimate the probability.** The linked official materials describe general rules and an API transport. They give no project-specific approval or enforcement decision for LinkWatch.

- OpenAI documents [WebSocket mode for the Responses API](https://developers.openai.com/api/docs/guides/websocket-mode). This project also changes how the local open-source engine retries and falls back. The API guide gives no approval for this modified build.
- Follow the [Terms of Use](https://openai.com/policies/terms-of-use/) applicable to your location. For organizational workspaces, business or API use, also check your [applicable agreement](https://openai.com/policies/services-agreement/) and administrator policy. Never bypass quotas, controls, geographic restrictions or safety mechanisms.
- OpenAI explains [account warnings, suspensions and closures](https://help.openai.com/en/articles/10562188-openai-account-warnings-safety-suspensions-and-closures). Attempts to bypass safeguards, misuse of accounts or keys, or disruption of the service can lead to enforcement. Switching transport grants no extra access or usage.
- A 426 response, timeout, TLS interruption, HTTP 400, oversized message or fallback alone cannot establish an account penalty. Stop repeated attempts after 401, 403, 429 or a warning. Review sign-in, access, quota and service notices. Retain any official notice and use its instructions or the [Help Center](https://help.openai.com/) for account questions. Changing transport cannot lift an account restriction.

To avoid uncertainty from client modifications, stay with the official client and skip this package. Even standalone monitoring involves local data access. The MIT license covers code and grants no right to an online service.

## Connections, work and cost

| Risk | Possible effect | What you can do |
| --- | --- | --- |
| WSS unavailable | A gateway, proxy or service rejects the upgrade or drops a persistent connection | Save work, check network support and use the official engine if needed |
| HTTP fallback blocked | The modified engine may fail after limited retries. HTTP-only model features may be unavailable | Avoid automatic retry loops. Check whether the previous action already ran |
| Context compaction | The custom engine disables HTTP-only asynchronous compaction. Long sessions can compact in the foreground or fail | Save milestones. Large attachments and reconnects can still use substantial data |
| Partial task completion | Tools may have edited files or sent requests before the connection broke | Inspect changes, remote results and task history before retrying |
| Multiple windows or stale logs | Quitting affects all windows of the same process. Events can be delayed, missing or changed | Save drafts, verify every window is idle and keep focus stable. Quit manually if the monitor is uncertain |
| Billing and data usage | Network counters, application data, retries, other apps and provider billing cover different things | Check provider usage and proxy bills. There is no guarantee of lower traffic, token use or fees |
| Updates | Paths, log fields, plugin commands and helpers may change | Re-run verification after an update. Use the official app if there is a mismatch |

## Local data

The default root is `%USERPROFILE%\.codex`. A configured `CODEX_HOME` overrides it. Paths starting with `link-watch` are relative to this root.

| Location or interface | Why it is accessed |
| --- | --- |
| `logs_*.sqlite` | Read-only lookup of connection events and request body sizes from selected sources. Raw logs can contain sensitive information |
| `state_*.sqlite` and files under `sessions` | Locate unarchived threads and check recent task status before restart. LinkWatch scans event prefixes near the end of a session file, looking back at most 256 MiB. It can resolve a full thread ID locally to reopen that thread |
| Processes, windows and adapters | Read executable paths, process and parent IDs, command lines, window state and local interface counters. Interface totals include other apps |
| `link-watch\current.json` and `summary.json` in a timestamped directory | Times, engine, modes, error categories, short IDs, ten-minute and cumulative usage. A summary lists at most 50 recent threads |
| `requests.csv`, `adapters.csv`, `actions.csv` | Request events, interface deltas and steps of a user-initiated restart. Action logs are created as needed |
| `link-watch\wire\*.csv` | Cumulative frame counts per metered process. File names contain a millisecond timestamp and process ID. The metered engine may keep writing after the panel closes |
| `link-watch\language.txt` | System, Simplified Chinese or English preference. Summaries include the effective language and stable mode codes |
| `link-watch\diagnostics.log`, `reconnect.txt`, `preferred-engine.txt` | Error categories and codes, a pending short thread ID and timestamp, and future launch preference |
| `link-watch\bin`, `engines`, `startup` and the Codex `config.toml` | Installed copies, supporting files, shortcut backup and local plugin registration maintained by the official CLI |

**Sensitivity.** The frame counter records timestamps and byte counts. The normal statistics outputs are designed to avoid storing prompts, response contents, images, passwords or tokens. A short thread ID preserves the first eight and last six characters. It may still link events. Times, errors, process IDs and usage may reveal work patterns. Files rely on local directory permissions. LinkWatch adds no encryption or automatic retention limit. Avoid shared, public or synced folders.

**Who can receive the data.** The panel needs no separate account. The optional engine runs with the local Codex login, handles normal task and account data and contacts services according to client settings. The registered `linkwatch_status` MCP tool can return `current.json` to the host over standard input/output. The host may log it or send it to a model. For panel-only use, skip plugin registration. Check organization policy on managed devices.

## Downloads and supply chain

- The panel and custom engine lack publisher signatures. Windows may warn or quarantine files. Stop if the origin is unclear, verification fails or security software raises an alert. Keep protections enabled.
- SHA-256 can detect a mismatch with a published digest. An attacker who controls both the file and the checksum can change both. Review the code, patches, source hashes and [test coverage](TESTING.en.md).
- Use a private directory writable only by trusted users. Run as a regular user. Never include account data in a redistributed package. Source builds download dependencies and execute build scripts. Use an isolated development environment.
- Verification checks the files at that moment. Installation is multi-step and can leave partial registration or files on failure. See [Recovery and cleanup](USAGE.en.md#recovery-and-cleanup).

## Reporting a problem publicly

Share Windows, Codex and monitor versions, minimal steps, an error category, whether a proxy is involved and redacted numbers. Keep `auth.json`, full `config.toml`, keys, cookies, proxy URLs, user names, project paths, thread IDs, conversations, raw databases and the `link-watch` directory private. Revoke or rotate an exposed secret promptly, even if you also remove the screenshot.
