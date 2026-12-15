<p align="center"><img src="assets/DA.png" alt="达达DaDa 蓝白 DA 图标" width="84"></p>
<h1 align="center">达达DaDa</h1>
<p align="center">Windows 中文输入法 · 万象拼音 · 离线词典与可选 AI 翻译</p>
<p align="center">
  <a href="https://github.com/yoyohfhf2020-png/dada-ime/releases/latest/download/DaDa-Windows-x64.exe"><strong>⬇ 下载达达DaDa 2.5.2 · Windows x64 单图标版</strong></a>
  &nbsp; · &nbsp; <a href="https://github.com/yoyohfhf2020-png/dada-ime/releases/latest">版本说明</a>
  &nbsp; · &nbsp; <a href="https://github.com/yoyohfhf2020-png/dada-ime/releases/latest/download/SHA256SUMS.txt">SHA-256 校验值</a>
</p>

**安装后按 Win + 空格选择「达达DaDa」。** 在任务栏的蓝白 **DA** 输入状态图标上，**左键切换中英文，右键直接打开主面板**。关闭窗口后仍可打字、使用 AI 翻译和快捷键，达达不会再添加第二个托盘图标。

<p align="center">
  <img src="docs/panel-2.5.1.png" width="47%" alt="达达主面板，顶部可进入输入法设置，底部可切换简繁和配置翻译与快捷键">
  <img src="docs/tools-2.5.2.png" width="47%" alt="输入法设置提供简繁切换、用户词典、重新部署和输入服务管理">
</p>

## 2.5.2 · 修复旧窗口里的 DA 右键菜单

升级前已经打开的浏览器、聊天软件等应用，有时会继续显示旧输入法菜单。新版能识别原版菜单并自动收起，右键 DA 直接回到达达主面板。管理词典、切换方案和重新部署请点「输入法设置」。

- **新装**时点「安装达达」。程序会添加 Windows 键盘、开始菜单入口和登录启动项。输入法和翻译面板共用一个安装目录和卸载入口。
- **从 [2.5.1](https://github.com/yoyohfhf2020-png/dada-ime/releases/tag/v2.5.1) 或 [2.5.0](https://github.com/yoyohfhf2020-png/dada-ime/releases/tag/v2.5.0) 升级**时，先保存未完成的文字。双击新 EXE，点「升级达达」，原有词库、简繁偏好和翻译设置会保留。更早版本请先退出旧面板，详见[升级说明](docs/guide.md#安装或升级)。
- **输入法设置**在主面板顶部。在这里选择方案和外观、管理词典、同步资料、重新部署或重启输入服务。切到其他键盘时，可从 Windows 开始菜单打开「达达DaDa」。

达达的键盘组件从 [Rime / Weasel](https://github.com/rime/weasel/tree/0.17.4) 源码编译，内置 [万象拼音 Lite v18.4.0](https://github.com/amzxyz/rime-wanxiang/releases/tag/v18.4.0) 的七张中文词表和英文词表（amzxyz 等贡献者，[CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)）。安装、打字、离线查词和简繁转换无需联网。[第三方许可与对应源码](THIRD_PARTY.md)

## 翻译 API

**用自己的 API 翻译长句或拼音候选。** 右键 **DA** 打开主面板，点 **翻译与快捷键 → 配置 API**。支持 [DeepSeek](https://api-docs.deepseek.com/zh-cn/)、[通义千问](https://help.aliyun.com/zh/model-studio/get-api-key)、智谱 GLM、豆包、硅基流动、OpenAI、Google Gemini、OpenRouter 和自定义 OpenAI 兼容服务。

1. 已启用服务时，入口显示为「管理 API」。选择服务商，在密钥框粘贴该服务的 API Key。使用预设模型，或点「获取模型」选择可用的文字模型。支持自然准确、商务简洁和日常口语三种风格。
2. 点 **测试连接**，成功后点 **保存并启用**。先用「下周三可以安排发货吗？」试试。测试和翻译可能产生费用。
3. 面板和勾选的功能会先查离线词典，未命中时才提交待译文字。默认勾选 **Ctrl + Y 候选**。剪贴板快捷翻译和 API 失败时改用本机 AI 需要单独开启。

API 默认关闭。各服务商的密钥和配置由当前 Windows 账户加密保存。普通打字、选英文、输入标点和简繁转换均可离线使用。详见[模型配置、数据范围与常见问题](docs/guide.md#翻译-api)。

## 中文输入

中文模式可直接选择 70,640 个英文拼写。常用中文标点会随选中的词一起上屏。简繁输入可随时切换，从下一个词起生效。

| 中文模式下的操作 | 结果 |
| --- | --- |
| 输入 `gmail` 或 `hello` | 英文排第一，空格确认，中文候选仍可选。`you`、`women` 等与拼音重合的词保留中文首选。 |
| 输入 `nihao.` 或 `hello!` | 直接上屏「你好。」或「hello！」，无需另外选择标点。按 **Ctrl + .** 可以改用半角标点。 |
| 选词与翻页 | 默认每行最多 7 个候选，数字选词、空格确认。候选框打开时，按 `-` 上一页、`=` 下一页。Page Up 和 Page Down 仍可用。 |
| 输入符号 | 默认中文模式下，单独按 `/ = * # @ ~` 会显示标点候选，半角排第一。按 `+`、`-` 直接输入半角。要在词后输入 `-` 或 `=`，先确认选词。 |
| 切换打字简繁 | 点面板右下角的简繁按钮，或在「输入法设置」或 **F4** 菜单中切换。下一次输入 `wangluo` 即可选「网络」或「網絡」。 |

## 下载后怎么用

支持 Windows 10 / 11 x64 和 .NET Framework 4.8。程序尚未签名，请核对下载来源和 SHA-256。用普通方式启动，只在 Windows 提示时授权安装。

1. 安装时核对文件名 `DaDa-Windows-x64.exe`。首次编译万象词库可能需要几分钟。出现「输入法已就绪」后，可从开始菜单打开达达。
2. 在记事本或聊天框按 **Win + 空格** 选择「达达DaDa」。按 **F4** 可以选择「达达DaDa · 万象拼音」「达达DaDa · 简体」或「达达DaDa · 繁體」。
3. 试打 `kuajingdianshang` 选择「跨境电商」。输入 `nihao`，在「你好」还在候选框时按 **Ctrl + Y**，首位会出现 **Hello**。按空格确认英文，选第二项保留中文，再按一次 **Ctrl + Y** 取消英文候选。

如果个别应用仍显示旧菜单，先保存工作，再完全退出并重新打开该应用即可加载新版。详见[右键菜单排查](docs/guide.md#右键-da-还出现旧菜单)。已有个人方案或主题会保留。遇到不兼容安装、个人补丁冲突或 F4 看不到万象拼音，请参阅[安装与升级说明](docs/guide.md#安装或升级)。

## 翻译面板

点「先用翻译面板」可以跳过安装，之后仍可从窗口上方安装或升级。安装完成后，离线拼音和词典候选可在退出面板程序后继续使用。

| 想做什么 | 操作 |
| --- | --- |
| 先试一下 | 打开达达，输入「你好」或「这件毛衣可以手洗吗？」并按 **Ctrl + Enter**。内置 80 条常用词句，支持反向查词。 |
| 简繁转换 | 点「简体转繁体」或「繁体转简体」。离线运行，优先用 OpenCC，不可用时自动改用 Windows 转换。 |
| 把中文候选译成英文 | 在候选框中选中完整短语，按 **Ctrl + Y**。需要模型时保持达达运行，收到就绪提示再按一次取回译文。 |
| 翻译词典以外的内容 | 在「翻译与快捷键」配置翻译 API 或连接本机 AI。 |

### 启用本机 AI

**首次使用**，在「翻译与快捷键」点「安装 Ollama」，从 [Ollama 官网](https://ollama.com/download/windows)安装并启动。回到达达点「下载 Qwen 1.5B」，确认通过 Ollama 获取 [qwen2.5:1.5b](https://ollama.com/library/qwen2.5:1.5b)（约 1 GB）。下载完成后选中模型，点「连接」。首次翻译可能需要等待模型加载。

**已有本机服务**，填端口，点「查找模型」，选择模型后点「连接」。本机 AI 支持无需密钥的 [OpenAI 兼容接口](https://docs.ollama.com/api/openai-compatibility)，请求地址固定在 `127.0.0.1`。只连接可信的服务，服务可能自行记录或转发请求。需要时可点「关闭本机 AI」。翻译 API 有独立的关闭按钮。

### 快捷翻译

- 复制一段文字，10 秒内按 **Alt + /**。处理成功后，译文会替换剪贴板里的文字，按 **Ctrl + V** 粘贴。期间若又复制了其他内容，达达会保留新剪贴板，右键 DA 打开主面板即可查看译文。
- 设置页可以更换或关闭这个快捷键。面板每次最多处理 2,000 个字符。
- 关闭窗口只会隐藏面板。要停止 AI 翻译和快捷键，点「翻译与快捷键」底部的「退出后台」并确认。拼音输入仍可用，右键 DA 可重新启动面板。

## 透明度和开发

达达不保存翻译历史。AI 默认关闭。输入法仅在明确按下候选快捷键时提交所选短语，日常拼音和用户词库由本机 Rime 引擎管理。发行包不含个人输入记录、用户词库、API 密钥或模型权重。多服务商配置和自定义接口的交互参考了 [FluentRead](https://github.com/FluentRead/FluentRead#installation)，在达达中独立实现。

- [查看数据流、配置位置、撤销接入和常见问题](docs/guide.md)
- [从源码构建和测试](docs/build.md)
- [报告问题](https://github.com/yoyohfhf2020-png/dada-ime/issues)时请用虚构的示例文字，不要上传真实剪贴板内容或个人配置。

达达面板使用 [MIT 许可](LICENSE)。从 Weasel 派生的输入组件使用 [GPL v3](licenses/Weasel-0.17.4.txt)，其余组件各自遵循[上游许可](THIRD_PARTY.md)。感谢 [Rime](https://rime.im/)、[万象拼音](https://github.com/amzxyz/rime-wanxiang) 和 [OpenCC](https://github.com/BYVoid/OpenCC) 社区。
