<p align="center"><img src="assets/DA.png" alt="达达DaDa 蓝白 DA 图标" width="84"></p>
<h1 align="center">达达DaDa</h1>
<p align="center">基于小狼毫（Rime / Weasel）的 Windows AI 输入法</p>
<p align="center">
  <a href="https://github.com/yoyohfhf2020-png/dada-ime/releases/latest/download/DaDa-Windows-x64.exe"><strong>⬇ 下载达达DaDa 2.4.2 · Windows x64 离线安装包</strong></a>
  &nbsp; · &nbsp; <a href="https://github.com/yoyohfhf2020-png/dada-ime/releases/latest">版本说明</a>
  &nbsp; · &nbsp; <a href="https://github.com/yoyohfhf2020-png/dada-ime/releases/latest/download/SHA256SUMS.txt">SHA-256 校验值</a>
</p>

**一个 EXE 就能安装 Windows 输入法。** 内置[小狼毫 0.17.4](https://github.com/rime/weasel/tree/0.17.4)（[源码与构建说明](THIRD_PARTY.md)）和 [amzxyz 等贡献者的万象拼音 Lite v18.4.0 词库](https://github.com/amzxyz/rime-wanxiang/releases/tag/v18.4.0)（七张中文词表和英文词表，[CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)）。安装、打字、离线查词和简繁转换无需联网。

## 2.4.2 · 每行 7 个候选，恢复小狼毫标点候选

输入 `ni`，用数字 **1 到 7** 选词，按 `-` 上一页、`=` 下一页。按 `/` 后用空格选半角斜杠，连按两次 `/` 再按空格选顿号。

从 2.2.0 至 2.4.1 升级时，先从托盘退出旧版。运行 2.4.2 后点 **更新输入规则**，等待小狼毫重新部署。用户词库、简繁偏好和翻译 API 配置会保留。按键示例见[中文输入](#中文输入)。

## 翻译 API

**用自己的 API 翻译长句或拼音候选。** 右键托盘的 **DA** 图标，选择 **配置翻译 API**。支持 [DeepSeek](https://api-docs.deepseek.com/zh-cn/)、[通义千问](https://help.aliyun.com/zh/model-studio/get-api-key)、智谱 GLM、豆包、硅基流动、OpenAI、Google Gemini、OpenRouter 和自定义 OpenAI 兼容服务。

1. 选择服务商，在密钥框粘贴该服务的 API Key。使用预设模型，或点「获取模型」选择可用的文字模型。支持自然准确、商务简洁和日常口语三种风格。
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
| 切换打字简繁 | 点面板右下角的简繁按钮，或在「接入与设置」、DA 托盘右键菜单、**F4** 菜单中切换。下一次输入 `wangluo` 即可选「网络」或「網絡」。 |

<p align="center">
  <img src="docs/setup-2.4.2.png" width="47%" alt="首次启动显示离线安装入口、七个横排候选和翻页按键">
  <img src="docs/panel-2.3.0.png" width="47%" alt="达达面板右下角的简繁输入切换按钮">
</p>

## 下载后怎么用

适用于 Windows 10 / 11 x64，需要 .NET Framework 4.8。程序未签名，请核对下载来源和 SHA-256。建议将 EXE 放在固定位置。**升级时先右键托盘 DA 图标退出旧版**，再双击新版。

1. 首次打开点 **安装输入法**。核对提示，在 Windows 授权窗口允许运行内置的 `weasel-0.17.4.0-installer.exe`。已有小狼毫请点「启用达达方案」。从 2.1.0 升级点「添加万象拼音」。提示「更新输入规则」时，点该按钮完成升级。首次编译词库可能需要几分钟。
2. 显示「输入法已就绪」后，在记事本或聊天框中按 **Win + 空格** 选择 **小狼毫** 或已改名的 **达达DaDa**。按 **F4** 可以选择「达达DaDa · 万象拼音」「达达DaDa · 简体」或「达达DaDa · 繁體」。
3. 试打 `kuajingdianshang` 选择「跨境电商」。输入 `nihao`，在「你好」还在候选框时按 **Ctrl + Y**，首位会出现 **Hello**。按空格确认英文，选第二项保留中文，再按一次 **Ctrl + Y** 取消英文候选。

程序、托盘和达达方案使用蓝白 DA 图标。需要更改 **Win + 空格** 列表的图标时，请到「接入与设置」选择「在 Win + 空格中使用 DA 图标」。这项可选设置需要管理员授权，影响本机所有账户的简体中文小狼毫，可以恢复。安装包会保留现有的 Windows 键盘名称。

已有配置会保留非空的主题和方案列表。如果 F4 看不到万象拼音，请到小狼毫「输入法设定」勾选该方案，重新部署。个人拼音补丁冲突时会停止操作，详见[配置兼容说明](docs/guide.md#已有-rime-配置)。

## 翻译面板

点「先用翻译面板」可以跳过安装，之后仍可点窗口上方的「安装输入法」。安装完成后，离线拼音和词典候选可在退出面板程序后继续使用。

| 想做什么 | 操作 |
| --- | --- |
| 先试一下 | 打开达达，输入「你好」或「这件毛衣可以手洗吗？」并按 **Ctrl + Enter**。内置 80 条常用词句，支持反向查词。 |
| 简繁转换 | 点「简体转繁体」或「繁体转简体」。离线运行，优先用 OpenCC，不可用时自动改用 Windows 转换。 |
| 把中文候选译成英文 | 在候选框中选中完整短语，按 **Ctrl + Y**。需要模型时保持达达运行，收到就绪提示再按一次取回译文。 |
| 翻译词典以外的内容 | 在「接入与设置」配置翻译 API 或连接本机 AI。 |

### 启用本机 AI

**首次使用**，在「接入与设置」点「安装 Ollama」，从 [Ollama 官网](https://ollama.com/download/windows)安装并启动。回到达达点「下载 Qwen 1.5B」，确认通过 Ollama 获取 [qwen2.5:1.5b](https://ollama.com/library/qwen2.5:1.5b)（约 1 GB）。下载完成后选中模型，点「连接」。首次翻译可能需要等待模型加载。

**已有本机服务**，填端口，点「查找模型」，选择模型后点「连接」。本机 AI 支持无需密钥的 [OpenAI 兼容接口](https://docs.ollama.com/api/openai-compatibility)，请求地址固定在 `127.0.0.1`。只连接可信的服务，服务可能自行记录或转发请求。需要时可点「关闭本机 AI」。翻译 API 有独立的关闭按钮。

### 快捷翻译

- 复制一段文字，10 秒内按 **Alt + /**。处理成功后，译文会替换剪贴板里的文字，按 **Ctrl + V** 粘贴。期间若又复制了其他内容，达达会保留新剪贴板，译文可从托盘打开面板查看。
- 设置页可以更换或关闭这个快捷键。面板每次最多处理 2,000 个字符。
- 关闭窗口会收起到系统托盘。点击蓝白 DA 图标重新打开，右键可以退出。

## 透明度和开发

达达不保存翻译历史。AI 默认关闭。输入法仅在明确按下候选快捷键时提交所选短语，日常拼音和用户词库由小狼毫管理。发行包不含个人输入记录、用户词库、API 密钥或模型权重。多服务商配置和自定义接口的交互参考了 [FluentRead](https://github.com/FluentRead/FluentRead#installation)，在达达中独立实现。

- [查看数据流、配置位置、撤销接入和常见问题](docs/guide.md)
- [从源码构建和测试](docs/build.md)
- [报告问题](https://github.com/yoyohfhf2020-png/dada-ime/issues)时请用虚构的示例文字，不要上传真实剪贴板内容或个人配置。

达达自有代码使用 [MIT 许可](LICENSE)。小狼毫、万象词库、OpenCC 等第三方组件各自遵循[上游许可](THIRD_PARTY.md)。感谢 [Rime](https://rime.im/)、[万象拼音](https://github.com/amzxyz/rime-wanxiang) 和 [OpenCC](https://github.com/BYVoid/OpenCC) 社区。
