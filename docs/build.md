# 构建与测试

## 构建

在 Windows x64 上运行 Windows PowerShell 5.1 或 PowerShell 7，需要 .NET Framework 4.8 的 C# 编译器和 WPF 组件。克隆仓库后从根目录执行以下命令。

```powershell
.\build.ps1
```

默认输出位于 `out\<时间>\DaDa-Windows-x64.exe`。只需分发这个 EXE。编译器会嵌入界面、图标、短语表、配置模板、许可和简繁转换组件。构建过程不会安装小狼毫，也不会读取 Rime 用户目录或模型设置。

首次构建会获取[官方 OpenCC 1.4.2 x64 便携版](https://github.com/BYVoid/OpenCC/releases/tag/ver.1.4.2)，校验 SHA-256 后提取所需组件。已有压缩包时可以指定本地文件。

```powershell
.\build.ps1 -OpenCCArchive .\OpenCC-1.4.2-windows-x64-portable.zip -OutDir .\out\local
```

每次指定新的输出目录，防止覆盖已有构建。Windows 下载版当前没有代码签名。核对发行包时请用同一个版本发布页中的 `SHA256SUMS.txt`，重新编译时编译器写入的元数据可能不同。

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath .\DaDa-Windows-x64.exe
```

## 测试

发行程序支持独立自检。它会在临时目录生成测试文件并保留，不打开主窗口，不接管输入法或快捷键。退出码 0 表示查词、简繁转换、接入与撤销、界面加载通过。

```powershell
$check = Start-Process -FilePath .\DaDa-Windows-x64.exe -ArgumentList '--self-test' -Wait -PassThru -WindowStyle Hidden
$check.ExitCode
```

完整测试额外需要 Python 3.10+ x64，仅使用标准库。测试会启动一个回环 HTTP 模拟服务，检查词典、OpenCC、Windows 转换、配置冲突保护、剪贴板时效、WPF 面板及模型接口。OpenCC 测试要求系统具备其所需的 Visual C++ x64 运行库。

```powershell
.\build.ps1 -Checks -OutDir .\out\checks
python.exe .\tests\integration.py .\out\checks\DaDa.Checks.exe
```

可选的原生候选测试需要小狼毫 0.17.4 安装在默认的 `%ProgramFiles%\Rime\weasel-0.17.4` 目录。测试只使用新生成的临时 Rime 配置，通过 librime 接口模拟输入，验证简繁方案、英文候选上屏、保留原文、取消候选和 AI 候选往返。测试不会向当前应用发送按键。

```powershell
python.exe .\tests\integration.py .\out\checks\DaDa.Checks.exe --rime
```

测试数据和界面截图位于测试程序旁的 `check-<随机编号>` 目录。模拟响应只验证请求与候选处理流程，翻译质量需用实际模型评估。
