# 第三方组件和许可

达达面板、安装逻辑和自有输入规则使用 [MIT 许可](LICENSE)。本项目独立维护，与上游项目没有官方隶属关系。

## 下载版包含的组件

### 原生输入组件

DaDa 2.5.2 在 2026-12-15 修改并重新编译了佛振和 Weasel 贡献者的 [Rime / Weasel 0.17.4](https://github.com/rime/weasel/releases/tag/0.17.4)。`DaDaTip32.dll`、`DaDaTip64.dll`、`DaDaInput.exe` 和 `DaDaTools.exe` 及其派生源码按 [GNU GPL v3](licenses/Weasel-0.17.4.txt) 提供。输入状态按钮左键切换中英文，右键通过输入服务唤起达达主面板。变更包括 DA 图标和名称、输入服务与工具入口、部署错误处理、键盘注册、服务恢复和旧窗口菜单兼容处理。去掉了服务和面板的独立托盘图标、原更新程序和额外方案下载入口。

对应源码可免费获取。使用发布页的 `DaDa-Native-Source-2.5.2.zip` 或从下列固定版本还原。

- [达达 v2.5.2 完整源码](https://github.com/yoyohfhf2020-png/dada-ime/archive/refs/tags/v2.5.2.zip) 包括 [native](native) 源码和修改脚本、[图标](assets/DA.ico)、[打包脚本](build.ps1)、[构建与测试步骤](docs/build.md)。
- [Weasel 对应提交](https://github.com/rime/weasel/tree/9cc96e20dc71b80876b12f689bb5863c76c2a7ed) 及其内含的 Windows Template Library 10.0（Microsoft Corporation、WTL Team，[MS-PL](licenses/WTL-MS-PL.txt)）。[Boost 1.84.0 源码](https://archives.boost.io/release/1.84.0/source/boost_1_84_0.7z)用于序列化、线程和头文件，[Boost Software License 1.0](licenses/Boost-1.84.0.txt)。
- [librime 1.13.1 对应源码](https://github.com/rime/librime/tree/1c23358157934bd6e6d6981f0c0164f05393b497) 及 [Windows x64 开发包](https://github.com/rime/librime/releases/tag/1.13.1)，版权归 RIME Developers 所有，见 [BSD 许可](licenses/librime-1.13.1.txt)。
- 从校验过的 Weasel 0.17.4 官方安装包原样提取 `rime.dll` 和 `data` 内的方案、词表、OpenCC 数据与主题预览。保留数据文件自带的署名和许可。对应数据的构建入口见 [Weasel build.bat](https://github.com/rime/weasel/blob/0.17.4/build.bat) 和 [plum](https://github.com/rime/plum/tree/cab9ed35289f2022b6888503750d2dfb1851dbe0)。达达安装时不会启动原安装程序。

### 词库和转换组件

[万象拼音 Lite v18.4.0](https://github.com/amzxyz/rime-wanxiang/releases/tag/v18.4.0) 的[万象词库](https://github.com/amzxyz/rime-wanxiang-data)由 amzxyz 和贡献者提供，采用 [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)（[许可全文](licenses/Wanxiang-CC-BY-4.0.txt)）。达达从官方 Lite 包提取字表、基础、错音、多音、地名、名人和艺人七张无声调词表，将数据合并并更换词表头，保留词条、拼音和权重，压缩后随程序分发。达达不包含万象完整方案、脚本或语法模型。

英文候选使用同一 Lite 包的 `dicts/en.dict.yaml`。达达保留至少两个英文字母且拼写与编码一致的词，转为小写、去重，再用万象字表的音节判断候选位置。生成的 70,640 个拼写随达达 Lua 组件分发，沿用上述署名及许可。

[OpenCC 1.4.2](https://github.com/BYVoid/OpenCC/releases/tag/ver.1.4.2) 由 BYVoid 和 OpenCC 贡献者开发，采用 [Apache License 2.0](licenses/OpenCC.txt)。达达在构建时校验官方 Windows x64 便携版的 SHA-256，原样嵌入 opencc.exe、s2t 和 t2s 两份配置以及对应的公开转换数据。程序通过标准输入输出调用它。具体文件见 [build.ps1](build.ps1)。

随包提供的上游依赖声明包括 [Darts-clone](licenses/darts-clone-0.32h.txt)、[MARISA](licenses/marisa-0.3.1.txt)、[RapidJSON](licenses/RapidJSON.txt) 和 [TCLAP](licenses/TCLAP.txt)。用户可在「翻译与快捷键」底部打开「开源许可」。未对上述组件重新授权。

## 由用户另行获取的组件

- [Ollama](https://ollama.com/download/windows) 和 [Qwen2.5 1.5B](https://ollama.com/library/qwen2.5:1.5b) 都是可选组件。程序通过本机 HTTP 服务调用用户选定的模型，用户按各自的使用条款另行获取服务和模型。达达不包含模型权重。
