# Distribution and licenses

[简体中文](NOTICE.md) · **English**

CodexLinkWatch 1.3.0 is an independent community release by AzzzWhy. OpenAI Codex (AI) generated, tested and organized the additions at the publisher’s request. The name Codex identifies compatibility. OpenAI has neither signed this independent build nor endorsed the project.

## New work

The added monitor, plugin configuration, scripts, tests, documentation and original patch code are available under the [MIT License](LICENSE) to the extent the publisher has rights to license them. You may use, modify, distribute, sublicense and sell the new work. Include the copyright and permission notices when redistributing the software or substantial portions. The software comes without warranty.

## Bundled upstream work

| Component | Origin and terms |
| --- | --- |
| Codex code in the independently built `WSS/codex.exe`, build references and upstream excerpts in patches | [OpenAI Codex rust-v0.177.4](https://github.com/openai/codex/tree/rust-v0.177.4), commit [14cc20e](https://github.com/openai/codex/commit/14cc20e95e9a22439fdd9a5ae1a52a6b3269263e). Retains [Apache License 2.0](WSS/LICENSE) and [NOTICE](WSS/NOTICE), including Ratatui attribution |
| tokio-tungstenite | [Pinned source](https://github.com/openai-oss-forks/tokio-tungstenite/tree/7a920470d62138955446b64220c7609e46ad770e) and [MIT](WSS/tokio-tungstenite-LICENSE.txt) |
| tungstenite | [Pinned source](https://github.com/openai-oss-forks/tungstenite-rs/tree/e19950ef7828cb311e6d51a6bedcebf0192e055c), [MIT](WSS/tungstenite-LICENSE.txt) and [Apache 2.0](WSS/tungstenite-LICENSE-APACHE.txt) |
| Other Rust components and attributions | [Dependency and license index](third-party/NOTICES.txt), [additional notices and sources](third-party/licenses/sources.json), [MPL 2.0 components and corresponding source](third-party/MPL-SOURCES.md) |

The root MIT license applies only to eligible additions. Preserve applicable upstream licenses, attribution, change notices and source access when redistributing the combined software. The dependency index covers the target platform’s normal dependency tree, including some compile-time procedural macros. Linked content may vary by build. Refer to each license for its exact terms.

## Changes in this distribution

- v1.3.0 adds a Chinese and English monitor, localized tray and plugin descriptions, English script entry points and stable mode codes. The custom engine is byte-for-byte identical to the one in v1.2.0.
- The [transport patch](WSS/codex-0.177.4-wss-only.patch) changes Responses transport selection, retries and fallback. It requires `wss://` for the model WebSocket and disables HTTP-only asynchronous compaction in the custom engine.
- The [metering patch](WSS/linkwatch-wire.patch) adds optional frame-length callbacks at the WebSocket read/write layer, enables them for model connections and writes cumulative counts per process to local CSV files.
- The [build script](WSS/构建记录/从源码重建.ps1) uses pinned archives, versions and local dependency paths. It adjusts manifests and the lockfile and marks modified upstream files.
- The runnable ZIP includes independently built panel and engine executables. It excludes the official Store app, stock `codex.exe`, account data and five official helper programs. The installer checks the local installation before copying those helpers into a separate directory.

Service rules apply separately from code licenses. Read the [risk guide](docs/RISKS.en.md).
