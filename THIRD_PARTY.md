# 第三方组件和许可

达达自有代码使用 [MIT 许可](LICENSE)。本项目独立开发，与下列上游项目没有官方隶属关系。

## 下载版包含的组件

[OpenCC 1.4.2](https://github.com/BYVoid/OpenCC/releases/tag/ver.1.4.2) 由 BYVoid 和 OpenCC 贡献者开发，采用 [Apache License 2.0](licenses/OpenCC.txt)。达达在构建时校验官方 Windows x64 便携版的 SHA-256，原样嵌入 opencc.exe、s2t 和 t2s 两份配置以及对应的公开转换数据。程序通过标准输入输出调用它。具体文件见 [build.ps1](build.ps1)。

随包提供的上游依赖声明包括 [Darts-clone](licenses/darts-clone-0.32h.txt)、[MARISA](licenses/marisa-0.3.1.txt)、[RapidJSON](licenses/RapidJSON.txt) 和 [TCLAP](licenses/TCLAP.txt)。用户可在「接入与设置」底部打开「开源许可」。未对上述组件重新授权。

## 由用户另行获取的组件

- [Rime 小狼毫 / Weasel](https://github.com/rime/weasel/tree/0.17.4) 是独立的 Windows 输入法，按[上游许可](https://github.com/rime/weasel/blob/0.17.4/LICENSE.txt)提供。达达提供独立的 Rime 配置和 Lua 扩展。安装向导仅在用户确认后从小狼毫官方发布页下载安装程序，不在达达发行包中分发小狼毫、librime 或输入法词库。
- [Ollama](https://ollama.com/download/windows) 和 [Qwen2.5 1.5B](https://ollama.com/library/qwen2.5:1.5b) 都是可选组件。程序通过本机 HTTP 服务调用用户选定的模型，用户按各自的使用条款另行获取服务和模型。达达不包含模型权重。
