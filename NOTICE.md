# 发行内容与许可

**简体中文** · [English](NOTICE.en.md)

CodexLinkWatch 1.3.0 是 AzzzWhy 发布的独立社区工具。本项目新增部分由 AI（OpenAI Codex）根据需求生成、测试和整理。名称中的 Codex 仅说明适配对象，OpenAI 未签发此独立构建，也未为项目背书。

## 新增代码

本项目新增的卫士、插件配置、脚本、测试、文档和新增补丁代码，在发布者有权授权的范围内按 [MIT License](LICENSE) 提供。允许使用、修改、商用、分发和再许可。再发布本软件或其中实质性部分时请附上版权声明和 MIT 许可全文。软件按现状提供，不提供担保。

## 随包分发的上游内容

| 内容 | 许可与出处 |
| --- | --- |
| 独立构建的 `WSS/codex.exe` 中的 Codex 源码，构建参考文件和差异中的上游片段 | [OpenAI Codex rust-v0.177.4](https://github.com/openai/codex/tree/rust-v0.177.4)，提交 [14cc20e](https://github.com/openai/codex/commit/14cc20e95e9a22439fdd9a5ae1a52a6b3269263e)。保留 [Apache License 2.0](WSS/LICENSE) 和 [NOTICE](WSS/NOTICE)，含 Ratatui 版权信息 |
| tokio-tungstenite | [固定提交](https://github.com/openai-oss-forks/tokio-tungstenite/tree/7a920470d62138955446b64220c7609e46ad770e) 和 [MIT 许可](WSS/tokio-tungstenite-LICENSE.txt) |
| tungstenite | [固定提交](https://github.com/openai-oss-forks/tungstenite-rs/tree/e19950ef7828cb311e6d51a6bedcebf0192e055c) 和 [MIT](WSS/tungstenite-LICENSE.txt)、[Apache 2.0](WSS/tungstenite-LICENSE-APACHE.txt) 许可 |
| 其他 Rust 组件及相关归属信息 | [依赖与许可文本索引](third-party/NOTICES.txt)，[补充的上游声明来源](third-party/licenses/sources.json)，[MPL 2.0 组件与对应源码](third-party/MPL-SOURCES.md) |

根目录的 MIT 许可只适用于本项目可授权的新增部分。再分发组合程序时，应同时保留适用的上游许可、归属、变更说明和对应源码获取方式。依赖索引来自目标平台的正常依赖树，含部分编译期过程宏。实际链接内容会受编译选项影响。本文只说明本次打包情况，不替代各项许可原文。

## 本发行版做了哪些改动

- v1.3.0 为卫士、托盘菜单和插件说明增加中英文支持，提供英文脚本入口和固定状态码。独立引擎与 v1.2.0 的文件相同。
- [连接策略补丁](WSS/codex-0.177.4-wss-only.patch) 修改 Responses 传输选择、失败重试和回退处理，要求模型 WebSocket 使用 `wss://`。停止在专用版启用只支持 HTTP 的异步压缩。
- [帧计量补丁](WSS/linkwatch-wire.patch) 在 WebSocket 帧读写层加入可选长度回调，在模型连接中启用，按进程把累计收发字节写入本地 CSV。
- [构建脚本](WSS/构建记录/从源码重建.ps1) 使用固定归档、对应版本号和本地依赖路径，调整清单与锁文件。构建时会在改动过的上游文件注明修改。
- 运行包附带自编译的面板与引擎。官方商店应用、原版 `codex.exe`、本机登录信息和配套的 5 个官方辅助程序均不随包提供。安装器在用户本机核验匹配的已安装组件后再复制到独立目录。

代码许可和服务使用规则分别适用。请一并阅读[风险说明](docs/RISKS.md)。
