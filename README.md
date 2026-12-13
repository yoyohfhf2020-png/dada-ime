<p align="center"><img src="assets/DA.png" alt="达达DaDa 蓝白 DA 图标" width="84"></p>
<h1 align="center">达达DaDa</h1>
<p align="center">基于小狼毫（Rime / Weasel）的 Windows AI 输入法</p>
<p align="center">
  <a href="https://github.com/yoyohfhf2020-png/dada-ime/releases/latest/download/DaDa-Windows-x64.exe"><strong>⬇ 下载达达DaDa · Windows x64</strong></a>
  &nbsp; · &nbsp; <a href="https://github.com/yoyohfhf2020-png/dada-ime/releases/latest">版本说明</a>
  &nbsp; · &nbsp; <a href="https://github.com/yoyohfhf2020-png/dada-ime/releases/latest/download/SHA256SUMS.txt">SHA-256 校验值</a>
</p>

在拼音候选里直接选英文。比如输入 `nihao`，在「你好」上按 **Ctrl + Y**，首位就会出现 **Hello**。按空格确认英文，或选第二项保留中文。

<p align="center"><img src="docs/panel.png" width="500" alt="达达DaDa 离线翻译面板，示例为这件毛衣可以手洗吗？"></p>

## 下载后怎么用

适用于 Windows 10 / 11 x64，需要 .NET Framework 4.8。只有一个 EXE，无需另装 Python。建议把文件放在固定位置后双击打开。当前版本未做代码签名，Windows 可能提示未知发布者，请核对来源和校验值。

| 想做什么 | 操作 |
| --- | --- |
| 先试一下 | 打开达达，输入「你好」或「这件毛衣可以手洗吗？」并按 **Ctrl + Enter**。内置 80 条常用词句，支持反向查词。 |
| 简繁转换 | 点「简体转繁体」或「繁体转简体」。离线运行，优先用 OpenCC，不可用时自动改用 Windows 转换。 |
| 边打拼音边选英文 | 在「接入与设置」中接入小狼毫，按下文说明启用拼音候选。 |
| 翻译词典以外的内容 | 在「接入与设置」中连接本机 AI。词典和简繁转换无需模型。 |

### 接入小狼毫

1. 点窗口上方「接入小狼毫」，在设置页点同名按钮。未安装时，达达会征求确认，再下载并校验[小狼毫官方安装包 0.17.4](https://github.com/rime/weasel/releases/tag/0.17.4)。按安装向导操作，保留朙月拼音方案。也可以自行安装后再接入。
2. 确认添加配置，等待重新部署。按 **Win + 空格** 切换到小狼毫，必要时按 <kbd>Ctrl</kbd> + <kbd>&#96;</kbd> 或 **F4** 选择「达达DaDa · 简体」或「达达DaDa · 繁體」。达达只定制候选框和方案图标，Windows 键盘列表仍可显示「小狼毫」。
3. 输入 `nihao`，候选出现后按 **Ctrl + Y**。再按一次可取消英文候选。若需 AI 翻译，先选完整短语并按 **Ctrl + Y**，看到就绪提示后再按一次取回译文。按空格才会上屏。

达达保留已有的非空主题和方案列表。若列表中没有朙月拼音，请通过小狼毫的「输入法设定」启用它并重新部署。已有个人补丁时请先看[配置兼容说明](docs/guide.md#已有-rime-配置)。

### 启用本机 AI

**首次使用**，在「接入与设置」点「安装 Ollama」，从 [Ollama 官网](https://ollama.com/download/windows)安装并启动。回到达达点「下载 Qwen 1.5B」，确认通过 Ollama 获取 [qwen2.5:1.5b](https://ollama.com/library/qwen2.5:1.5b)（约 1 GB）。下载完成后选中模型，点「连接」。首次翻译可能需要等待模型加载。

**已有本机服务**，填端口，点「查找模型」，选择模型后点「连接」。支持无需密钥的 [OpenAI 兼容接口](https://docs.ollama.com/api/openai-compatibility)，请求地址固定在 `127.0.0.1`。只连接可信的服务，服务可能自行记录或转发请求。需要时可点「关闭 AI」。

### 快捷翻译

- 复制一段文字，10 秒内按 **Alt + /**。处理成功后，译文会替换剪贴板里的文字，按 **Ctrl + V** 粘贴。期间若又复制了其他内容，达达会保留新剪贴板，译文可从托盘打开面板查看。
- 设置页可以更换或关闭这个快捷键。面板每次最多处理 2,000 个字符。
- 关闭窗口会收起到系统托盘。点击蓝白 DA 图标重新打开，右键可以退出。

## 透明度和开发

达达不保存翻译历史。AI 默认关闭。输入法仅在明确按下候选快捷键时提交所选短语，日常拼音和用户词库由小狼毫管理。发行包不含个人输入记录、用户词库、小狼毫安装包或模型权重。

- [查看数据流、配置位置、撤销接入和常见问题](docs/guide.md)
- [从源码构建和测试](docs/build.md)
- [报告问题](https://github.com/yoyohfhf2020-png/dada-ime/issues)时请用虚构的示例文字，不要上传真实剪贴板内容或个人配置。

达达自有代码使用 [MIT 许可](LICENSE)。小狼毫、OpenCC 和其他第三方组件各自遵循[上游许可](THIRD_PARTY.md)。感谢 [Rime](https://rime.im/) 和 [OpenCC](https://github.com/BYVoid/OpenCC) 社区。
