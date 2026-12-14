# 构建与测试

## 构建

在 Windows x64 上运行 Windows PowerShell 5.1 或 PowerShell 7，需要 .NET Framework 4.8 的 C# 编译器和 WPF 组件。克隆仓库后从根目录执行以下命令。

```powershell
.\build.ps1
```

默认输出位于 `out\<时间>\DaDa-Windows-x64.exe`。运行时只需这个 EXE。编译器会嵌入原版小狼毫安装程序、万象拼音词库、界面、图标、短语表、配置模板、许可和简繁转换组件。构建不会安装小狼毫，也不会读取 Rime 用户目录或模型设置。发布时请在下载入口同时提供[第三方声明、源码及构建入口](../THIRD_PARTY.md)。

构建脚本获取 [OpenCC 1.4.2 x64 便携版](https://github.com/BYVoid/OpenCC/releases/tag/ver.1.4.2)、[小狼毫 0.17.4](https://github.com/rime/weasel/releases/tag/0.17.4) 和[万象拼音 Lite v18.4.0](https://github.com/amzxyz/rime-wanxiang/releases/tag/v18.4.0)。远程与本地文件均先校验 SHA-256。万象中文词库提取 `zi`、`jichu`、`cuoyin`、`duoyin`、`diming`、`mingren` 和 `yiren` 的无声调词条，合并后用 gzip 压缩。另从 `en.dict.yaml` 筛选 70,640 个小写英文拼写，结合 416 个拼音音节计算候选位置，构建时嵌入 Lua。离线构建时传入三个文件。

```powershell
.\build.ps1 -OpenCCArchive .\OpenCC-1.4.2-windows-x64-portable.zip -WeaselInstaller .\weasel-0.17.4.0-installer.exe -WanxiangArchive .\rime-wanxiang-lite.zip -OutDir .\out\local
```

每次指定新的输出目录，防止覆盖已有构建。Windows 下载版当前没有代码签名。核对发行包时请用同一个版本发布页中的 `SHA256SUMS.txt`，重新编译时编译器写入的元数据可能不同。

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath .\DaDa-Windows-x64.exe
```

## 测试

发行程序支持独立自检。它会在临时目录生成测试文件并保留，不打开主窗口，不安装小狼毫，不接管输入法或快捷键。退出码 0 表示查词、简繁转换、内置安装包校验、万象词库解压、接入与撤销、界面加载通过。

```powershell
$check = Start-Process -FilePath .\DaDa-Windows-x64.exe -ArgumentList '--self-test' -Wait -PassThru -WindowStyle Hidden
$check.ExitCode
```

完整测试额外需要 Python 3.10+ x64，仅使用标准库。测试会启动一个回环 HTTP 模拟服务，检查词典、OpenCC、Windows 转换、配置冲突保护、剪贴板时效、WPF 面板及模型接口。OpenCC 测试要求系统具备其所需的 Visual C++ x64 运行库。

`-Checks` 构建中的 API 客户端只连接测试进程的回环端口。测试使用随机生成的占位密钥和独立目录，覆盖八家预设及自定义网关、模型列表、固定短句测试、用户范围加密、错误与超时处理、切换时的密钥隔离、剪贴板授权和本机回退。正式包单独构建并运行 `--self-test`，不包含测试接口或测试凭证。无需在仓库或环境变量中填写任何 API Key。

```powershell
.\build.ps1 -Checks -OutDir .\out\checks
python.exe .\tests\integration.py .\out\checks\DaDa.Checks.exe
```

可选的原生候选测试需要小狼毫 0.17.4 安装在默认的 `%ProgramFiles%\Rime\weasel-0.17.4` 目录。测试只使用新生成的临时 Rime 配置，通过 librime 接口模拟输入，验证万象词库、简繁方案、图标配置、英文候选上屏、保留原文、取消候选和 AI 候选往返。测试不会向当前应用发送按键，也不会更改 Windows 键盘图标。

```powershell
python.exe .\tests\integration.py .\out\checks\DaDa.Checks.exe --rime
```

测试还会检查 2.1 和 2.2 配置升级、修改冲突与回退、面板和托盘的简繁按钮、三个方案的英文排序、32 个标点键以及 F4 简繁转换。测试数据和界面截图位于测试程序旁的 `check-<随机编号>` 目录。模拟响应只验证请求与候选处理流程，翻译质量需用实际模型评估。
