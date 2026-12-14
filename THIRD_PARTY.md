# 第三方组件和许可

达达自有代码使用 [MIT 许可](LICENSE)。本项目独立开发，与下列上游项目没有官方隶属关系。

## 下载版包含的组件

[Rime 小狼毫 0.17.4](https://github.com/rime/weasel/releases/tag/0.17.4) 由佛振和 Weasel 贡献者开发，采用 [GNU GPL v3](licenses/Weasel-0.17.4.txt)。达达原样包含独立的官方安装程序 `weasel-0.17.4.0-installer.exe`，不改写其二进制文件。可免费下载[对应源码及构建脚本](https://github.com/rime/weasel/tree/9cc96e20dc71b80876b12f689bb5863c76c2a7ed)、[librime](https://github.com/rime/librime/tree/1c23358157934bd6e6d6981f0c0164f05393b497) 和 [plum](https://github.com/rime/plum/tree/cab9ed35289f2022b6888503750d2dfb1851dbe0)。完整获取仓库及固定版本的子模块可运行以下命令。

```sh
git clone --branch 0.17.4 --recurse-submodules https://github.com/rime/weasel.git
```

上游的依赖说明见[小狼毫 README](https://github.com/rime/weasel/blob/0.17.4/README.md)，安装目录中保留其许可证及 7-Zip、curl 的声明。

[万象拼音 Lite v18.4.0](https://github.com/amzxyz/rime-wanxiang/releases/tag/v18.4.0) 的[万象词库](https://github.com/amzxyz/rime-wanxiang-data)由 amzxyz 和贡献者提供，采用 [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)（[许可全文](licenses/Wanxiang-CC-BY-4.0.txt)）。达达从官方 Lite 包提取字表、基础、错音、多音、地名、名人和艺人七张无声调词表，将数据合并并更换词表头，保留词条、拼音和权重，压缩后随程序分发。达达不包含万象完整方案、脚本或语法模型。

英文候选使用同一 Lite 包的 `dicts/en.dict.yaml`。达达保留至少两个英文字母且拼写与编码一致的词，转为小写、去重，再用万象字表的音节判断候选位置。生成的 70,640 个拼写随达达 Lua 组件分发，沿用上述署名及许可。

[OpenCC 1.4.2](https://github.com/BYVoid/OpenCC/releases/tag/ver.1.4.2) 由 BYVoid 和 OpenCC 贡献者开发，采用 [Apache License 2.0](licenses/OpenCC.txt)。达达在构建时校验官方 Windows x64 便携版的 SHA-256，原样嵌入 opencc.exe、s2t 和 t2s 两份配置以及对应的公开转换数据。程序通过标准输入输出调用它。具体文件见 [build.ps1](build.ps1)。

随包提供的上游依赖声明包括 [Darts-clone](licenses/darts-clone-0.32h.txt)、[MARISA](licenses/marisa-0.3.1.txt)、[RapidJSON](licenses/RapidJSON.txt) 和 [TCLAP](licenses/TCLAP.txt)。用户可在「接入与设置」底部打开「开源许可」。未对上述组件重新授权。

## 由用户另行获取的组件

- [Ollama](https://ollama.com/download/windows) 和 [Qwen2.5 1.5B](https://ollama.com/library/qwen2.5:1.5b) 都是可选组件。程序通过本机 HTTP 服务调用用户选定的模型，用户按各自的使用条款另行获取服务和模型。达达不包含模型权重。
