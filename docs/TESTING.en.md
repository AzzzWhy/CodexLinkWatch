# v1.3.0 release checks

[简体中文](TESTING.md) · **English**

[Home](../README.en.md) · [Risks](RISKS.en.md) · [Build](BUILD.en.md)

Tests ran on Windows x64 with temporary profiles, simulated processes and a local TLS server. The control was official engine 0.177.4 from Store build 26.1209.5187.0. No live model account was used for requests. The user’s running Codex desktop app was left alone.

## Interface and languages

- The [language test](../WSS/测试/test_language.py) opens a hidden WinForms panel with synthetic data. It switches languages through the panel and tray menus, checks preferences and menu checkmarks, and checks thread selection, chart, byte totals and stable mode codes. It measures label widths for WSS, HTTPS, missing counters, connection failure and incomplete restart. Both MCP tool descriptions were checked.
- Two simulated threads use HTTPS and WSS at the same time. Both snapshot files keep the selected HTTPS thread separate from the latest WSS thread in either language. A manual selection changes the summary without new traffic. Returning to automatic selection restores fallback priority. Invalid preference files, date formatting and decimal separators were also checked.
- Simulated Simplified Chinese, Traditional Chinese, English and French display cultures exercise default language selection and overrides. Both README previews are from this test. Coverage excludes some combinations of fonts, Windows language packs and display scaling.
- The v1.3.0 and v1.2.0 bundled WSS engines have matching SHA-256 digests.

## Transport policy

All 17 cases in the [local suite](../WSS/构建记录/suite.py) passed. The service listens on `127.0.0.1` and uses a temporary certificate scoped to test processes. Several cases deliberately trigger errors. Correct failure handling counts as a pass.

| Group | Cases | Observation |
| --- | ---: | --- |
| Official control | 3 | Model HTTP POST observed under simulated 426, oversized message or unavailable WebSocket support |
| Official same-thread control | 3 | Checked fallback in later requests on the same thread after a fault |
| WSS-only single request | 6 | Success, 426, midstream disconnect, TLS interruption, unsupported WebSocket and oversized message. Total model HTTP POSTs observed in this group were 0 |
| WSS-only same thread | 4 | After the initial failure, the next request completed with a new handshake. Model HTTP POSTs observed were 0 |
| Resume and compaction | 1 | Continued a temporary thread saved by the official engine, ran foreground compaction and received another response. Model HTTP POSTs in the custom phase were 0 |

In the [cleartext test](../WSS/测试/test_ws_scheme.py), the custom binary rejected an unencrypted local model WebSocket address before opening a TCP connection.

## Frame metering

The [wire test](../WSS/测试/verify_wire.py) compares observed frame lengths against the last complete cumulative CSV sample. Both directions matched byte for byte. The figures below are bytes from the client’s perspective, including test and control frames. Fixture sizes can vary across runs. These numbers do not predict ordinary traffic.

| Fixture | Received at client, server observation | Received, CSV | Sent by client, server observation | Sent, CSV |
| --- | ---: | ---: | ---: | ---: |
| No compression | 141,264 | 141,264 | 67,135 | 67,135 |
| Negotiated permessage-deflate | 1,067 | 1,067 | 19,840 | 19,840 |

- The rejected 426 upgrade produced no established-connection frame file. The test also covers negotiated compression, fragmentation, masking, ping responses and cumulative samples.
- The [two-process check](../WSS/测试/verify_app_wire.py) exercises temporary 426 and disconnect sessions. Both processes together received 2,086 bytes and sent 78,080 bytes. The monitor counted 80,166 bytes on first read, re-scan and reopen.
- The [monitor test](../WSS/测试/test_monitor.py) covers 10 restart scenarios, 5 thread checks, 6 accounting behaviors, simulated logs, summary deduplication and MCP initialization, listing, queries, ping and unknown methods. A hidden fixture also checked close versus quit and the order of old and replacement backend processes.

## Installation and release files

- The [plugin test](../WSS/测试/test_plugin.py) checks the official executable hash and uses the signed CLI to register a test source, add and remove the plugin, and remove that source in an isolated profile.
- The English installation, restore and uninstall entry points were tested with a temporary desktop. The shortcut was backed up and restored. A second install preserved the official preference. Engine copying and monitor exit were simulated in that test.
- The official engine and five helpers were checked separately by hash and signature. A valid synthetic manifest passed. Duplicate paths, traversal, drive paths, absolute paths, missing files and modified files were all rejected with bilingual errors.
- The [engine digest](../WSS/runtime.json) matches the [C# check](../源码/EngineFiles.cs). See [Releases](https://github.com/AzzzWhy/CodexLinkWatch/releases/tag/v1.3.0) for the ZIP’s SHA-256. From the extracted package, run `.\Verify.ps1 -OnlyFiles` to verify the manifest.

## Limits

The tests cover the local protocol paths, simulated faults and file checks above. They do not measure long-term reliability with a live account or the likelihood of enforcement. Other proxies, networks and desktop versions remain unverified. No real exit, reinstall or rollback was performed in an active working session. Passing these tests cannot establish service approval or guarantee against lost work.
